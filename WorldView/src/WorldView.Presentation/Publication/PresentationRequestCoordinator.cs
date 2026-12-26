using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using WorldView.Presentation.Assembly;
using WorldView.Presentation.Identity;
using WorldView.Presentation.Results;
using WorldView.Presentation.Scene;

namespace WorldView.Presentation.Publication;

/// <summary>一次准备的输出：空白场景结果 + 显式可选图层结果（可为 null = 显式缺省）。</summary>
public sealed record ScenePreparationOutput(
    PresentationResult<BlankSceneContent> BlankScene,
    IReadOnlyList<PresentationResult<SceneLayerDescriptor>>? ExplicitlyOptionalLayers);

/// <summary>
/// 场景准备函数（每请求一次；可注入替身做确定性交错测试）。
/// 只接收不可变请求身份与协作取消令牌；绝不直接发布——发布决定权只在协调器/发布器。
/// </summary>
public delegate Task<ScenePreparationOutput> ScenePreparation(PresentationRequest request, CancellationToken cancellationToken);

/// <summary>
/// 每-视口的轻量级 latest-request-wins 请求协调器（PRA-01 契约 §7 / M1 Profile §6.2）。
///
/// 正确性由三重身份共同保证，取消只用于节省工作、绝不作为正确性保障：
///   1. 请求身份——新请求立即取代旧的未发布请求（旧请求晚完成一律 Superseded）；
///   2. 上下文指纹——发布前校验候选指纹等于期望指纹（语义切换不冒充）；
///   3. 生命周期状态——视口关闭/停机后一切结果不得发布。
///
/// 本类串行化同一视口的请求身份与发布决定；独立视口使用独立实例
/// （互不取代、互不覆盖）。不引入通用调度器、任务队列、worker pool、
/// 事件总线或跨视口协调服务（M1 Profile §6.2 明令禁止）。
/// </summary>
public sealed class PresentationRequestCoordinator : IAsyncDisposable
{
    /// <summary>诊断环形缓冲容量（有界，不随请求量增长）。</summary>
    public const int RecentOutcomeCapacity = 64;

    private readonly SceneSnapshotPublisher _publisher;
    private readonly ISceneAssembler _assembler;
    private readonly ScenePreparation? _preparationOverride;
    private readonly ContentScenePreparationFactory? _contentPreparationFactory;
    private readonly object _gate = new();
    private readonly CancellationTokenSource _closeCts = new();

    private PresentationRequest? _activeRequest;
    private long _lastSequence;
    private bool _closed;
    private bool _sourceMutationInProgress;

    private long _requested;
    private long _rejectedClosed;
    private long _prepared;
    private long _published;
    private long _superseded;
    private long _cancelled;
    private long _preparationFailures;
    private long _assemblyRejections;
    private long _publicationRejections;

    private readonly PresentationRequestOutcome?[] _recentOutcomes = new PresentationRequestOutcome?[RecentOutcomeCapacity];
    private int _recentIndex;

    /// <summary>生产构造路径（签名与 WP-30A 完全一致；委托内部构造器）。</summary>
    public PresentationRequestCoordinator(
        SceneSnapshotPublisher publisher,
        SceneAssembler assembler,
        ScenePreparation? preparationOverride = null,
        ContentScenePreparationFactory? contentPreparationFactory = null)
        : this(publisher, (ISceneAssembler?)assembler, preparationOverride, contentPreparationFactory)
    {
    }

    /// <summary>
    /// 内部构造路径（WP-30B Phase 1 F-1 修订）：接受程序集内部装配抽象，
    /// 供确定性交错测试注入门控装配替身。不构成公共扩展点。
    /// </summary>
    internal PresentationRequestCoordinator(
        SceneSnapshotPublisher publisher,
        ISceneAssembler? assembler,
        ScenePreparation? preparationOverride = null,
        ContentScenePreparationFactory? contentPreparationFactory = null)
    {
        _publisher = publisher ?? throw new ArgumentNullException(nameof(publisher));
        _assembler = assembler ?? throw new ArgumentNullException(nameof(assembler));
        _preparationOverride = preparationOverride;
        _contentPreparationFactory = contentPreparationFactory;
    }

    /// <summary>所属发布器（每视口私有）。</summary>
    public SceneSnapshotPublisher Publisher => _publisher;

    /// <summary>Whether this coordinator has an authoritative content source-capture pipeline configured.</summary>
    public bool SupportsContentProjection => _contentPreparationFactory is not null;

    /// <summary>协调器是否已关闭（关闭后拒绝新请求，未完成请求一律不得发布）。</summary>
    public bool IsClosed
    {
        get { lock (_gate) { return _closed; } }
    }

    /// <summary>诊断计数快照。</summary>
    public PresentationCoordinatorCounters Counters
    {
        get
        {
            lock (_gate)
            {
                return new PresentationCoordinatorCounters
                {
                    Requested = _requested,
                    RejectedClosed = _rejectedClosed,
                    Prepared = _prepared,
                    Published = _published,
                    Superseded = _superseded,
                    Cancelled = _cancelled,
                    PreparationFailures = _preparationFailures,
                    AssemblyRejections = _assemblyRejections,
                    PublicationRejections = _publicationRejections,
                };
            }
        }
    }

    /// <summary>最近请求结果（旧→新；有界环形缓冲副本）。</summary>
    public IReadOnlyList<PresentationRequestOutcome> RecentOutcomes
    {
        get
        {
            lock (_gate)
            {
                var ordered = new List<PresentationRequestOutcome>(RecentOutcomeCapacity);
                for (var i = 0; i < RecentOutcomeCapacity; i++)
                {
                    var index = (_recentIndex + i) % RecentOutcomeCapacity;
                    if (_recentOutcomes[index] is { } outcome)
                    {
                        ordered.Add(outcome);
                    }
                }

                return ordered;
            }
        }
    }

    /// <summary>
    /// 发起一次场景请求（latest-request-wins 的入口）：激活请求（取代旧的、
    /// 必要时清空语义切换前的旧快照）→ 运行准备 → 装配 → 发布校验 → 原子发布。
    /// 返回该请求的最终结果记录。
    /// </summary>
    public async Task<PresentationRequestOutcome> RequestSceneAsync(
        PresentationContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);

        PresentationRequest? request = null;
        try
        {
            lock (_gate)
            {
                if (_closed || _publisher.IsDisposed)
                {
                    return Record(outcome: RejectedClosedOutcome(sequence: 0, context, "协调器已关闭或发布器已释放：拒绝新请求。"));
                }

                if (_sourceMutationInProgress)
                {
                    return Record(new PresentationRequestOutcome
                    {
                        Sequence = 0,
                        FingerprintHex = context.Fingerprint.ToHex(),
                        MapId = context.MapId,
                        BranchId = context.BranchId,
                        HistoricalTimeCanonical = context.HistoricalTime.Canonical(),
                        State = PresentationRequestState.Superseded,
                        Diagnostic = "Map source mutation is in progress; content refresh is deferred until the mutation completes.",
                        CompletedAtUtc = DateTimeOffset.UtcNow,
                    });
                }

                if (cancellationToken.IsCancellationRequested)
                {
                    // 调用方在发起前已取消：不激活、不取代旧请求、不触碰快照状态。
                    return Record(new PresentationRequestOutcome
                    {
                        Sequence = 0,
                        FingerprintHex = context.Fingerprint.ToHex(),
                        MapId = context.MapId,
                        BranchId = context.BranchId,
                        HistoricalTimeCanonical = context.HistoricalTime.Canonical(),
                        State = PresentationRequestState.Cancelled,
                        Diagnostic = "请求发起时取消令牌已触发。",
                        CompletedAtUtc = DateTimeOffset.UtcNow,
                    });
                }

                _lastSequence += 1;
                request = new PresentationRequest(
                    _lastSequence,
                    context,
                    CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _closeCts.Token));

                if (_activeRequest is { } previous)
                {
                    previous.MarkSuperseded();
                }

                _activeRequest = request;
                _publisher.ActivateRequest(request.Sequence, context.Fingerprint, context.SemanticIdentity);
                _requested += 1;
            }

            var outcome = await PrepareAndPublishAsync(request).ConfigureAwait(false);
            Record(outcome);
            return outcome;
        }
        finally
        {
            if (request is not null)
            {
                request.DisposeCancellationSource();
                lock (_gate)
                {
                    if (ReferenceEquals(_activeRequest, request))
                    {
                        _activeRequest = null;
                    }
                }
            }
        }
    }

    /// <summary>
    /// Invalidates an in-flight candidate before a Map Initial State or Spatial Reference
    /// mutation starts. It preserves the last-known-good snapshot and advances the existing
    /// per-viewport request sequence; no new scheduler or queue is introduced.
    /// </summary>
    public bool InvalidateForSourceMutation()
    {
        lock (_gate)
        {
            if (_closed || _publisher.IsDisposed || _sourceMutationInProgress)
                return false;

            _sourceMutationInProgress = true;
            _lastSequence += 1;
            _activeRequest?.MarkSuperseded();
            _activeRequest = null;
            _publisher.InvalidateForSourceMutation(_lastSequence);
            return true;
        }
    }

    /// <summary>Releases the source-mutation barrier so the caller can issue the authoritative refresh.</summary>
    public void CompleteSourceMutation()
    {
        lock (_gate)
        {
            _sourceMutationInProgress = false;
        }
    }

    private async Task<PresentationRequestOutcome> PrepareAndPublishAsync(PresentationRequest request)
    {
        var outcomeBase = new PresentationRequestOutcome
        {
            Sequence = request.Sequence,
            FingerprintHex = request.Context.Fingerprint.ToHex(),
            MapId = request.Context.MapId,
            BranchId = request.Context.BranchId,
            HistoricalTimeCanonical = request.Context.HistoricalTime.Canonical(),
        };

        if (request.Context.SceneAssemblerVersion == PresentationAssemblerVersions.ContentProjection)
            return await PrepareAndPublishContentAsync(request, outcomeBase).ConfigureAwait(false);

        // 1. 准备（可注入；source-free blank-only path）。
        request.TransitionTo(PresentationRequestState.Preparing);
        ScenePreparationOutput? output;
        try
        {
            var preparation = _preparationOverride ?? DefaultBlankScenePreparationAsync;
            output = await preparation(request, request.CancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (request.IsSuperseded)
        {
            return outcomeBase with
            {
                State = PresentationRequestState.Superseded,
                Diagnostic = "准备期间被更新请求取代（协作取消生效）。",
                CompletedAtUtc = DateTimeOffset.UtcNow,
            };
        }
        catch (OperationCanceledException) when (request.CancellationToken.IsCancellationRequested)
        {
            return outcomeBase with
            {
                State = PresentationRequestState.Cancelled,
                Diagnostic = "准备期间协作取消令牌触发。",
                CompletedAtUtc = DateTimeOffset.UtcNow,
            };
        }
        catch (OperationCanceledException)
        {
            // 取消异常但没有任何活动取消源——按失败处理，不吞掉异常。
            return outcomeBase with
            {
                State = PresentationRequestState.Failed,
                Diagnostic = "准备函数在无活动取消源的情况下抛出 OperationCanceledException。",
                CompletedAtUtc = DateTimeOffset.UtcNow,
            };
        }
        catch (Exception ex)
        {
            return outcomeBase with
            {
                State = PresentationRequestState.Failed,
                Diagnostic = $"准备阶段失败：{ex.Message}",
                CompletedAtUtc = DateTimeOffset.UtcNow,
            };
        }

        if (output is null)
        {
            return outcomeBase with
            {
                State = PresentationRequestState.Failed,
                Diagnostic = "准备函数返回 null 输出。",
                CompletedAtUtc = DateTimeOffset.UtcNow,
            };
        }

        // 2. 完成门：关闭/停机后一切迟到结果不得发布（正确性检查，不依赖取消生效）。
        bool closed;
        lock (_gate)
        {
            closed = _closed;
        }

        if (closed || _publisher.IsDisposed)
        {
            return RejectedClosedOutcome(request.Sequence, request.Context, "协调器已关闭或发布器已释放：迟到结果不得发布。");
        }

        if (request.IsSuperseded)
        {
            return outcomeBase with
            {
                State = PresentationRequestState.Superseded,
                Diagnostic = "准备完成前已被更新请求取代。",
                CompletedAtUtc = DateTimeOffset.UtcNow,
            };
        }

        // 3. 装配（版本由发布器预分配；发布器关闭屏障/释放拒绝分配 → RejectedClosed）。
        request.TransitionTo(PresentationRequestState.Assembling);
        long candidateVersion;
        try
        {
            candidateVersion = _publisher.AllocateCandidateVersion();
        }
        catch (InvalidOperationException ex)
        {
            return RejectedClosedOutcome(request.Sequence, request.Context, $"候选版本分配被拒绝：{ex.Message}");
        }

        var assembly = _assembler.Assemble(
            request.Context, output.BlankScene, output.ExplicitlyOptionalLayers, candidateVersion);
        if (!assembly.Success || assembly.Snapshot is null)
        {
            return outcomeBase with
            {
                State = PresentationRequestState.Failed,
                Diagnostic = $"装配被拒绝（{assembly.RejectionStage}）：{assembly.Diagnostic}",
                RejectionStage = assembly.RejectionStage,
                CompletedAtUtc = DateTimeOffset.UtcNow,
            };
        }

        // 4. 发布校验 + 原子交换（发布器是唯一发布权威）。
        //    生命周期类拒绝（协调器关闭屏障/发布器已释放）按契约落定 RejectedClosed；
        //    身份类拒绝（指纹/序号/版本）落定 RejectedStale。
        request.TransitionTo(PresentationRequestState.Ready);
        if (!_publisher.TryPublish(assembly.Snapshot, request.Sequence, out var published, out var rejectionReason))
        {
            if (rejectionReason is SceneSnapshotPublisher.RejectCoordinatorClosed
                or SceneSnapshotPublisher.RejectPublisherDisposed)
            {
                return RejectedClosedOutcome(
                    request.Sequence, request.Context,
                    $"发布被拒绝（{rejectionReason}）：关闭/停机生效后的最终发布决策一律不得发布。");
            }

            return outcomeBase with
            {
                State = PresentationRequestState.RejectedStale,
                Diagnostic = $"发布被拒绝（{rejectionReason}）。",
                CompletedAtUtc = DateTimeOffset.UtcNow,
            };
        }

        request.TransitionTo(PresentationRequestState.Published);
        return outcomeBase with
        {
            State = PresentationRequestState.Published,
            PublishedSnapshotVersion = published!.SnapshotVersion,
            CompletedAtUtc = DateTimeOffset.UtcNow,
        };
    }

    private async Task<PresentationRequestOutcome> PrepareAndPublishContentAsync(
        PresentationRequest request,
        PresentationRequestOutcome outcomeBase)
    {
        if (request.IsSuperseded)
            return outcomeBase with
            {
                State = PresentationRequestState.Superseded,
                Diagnostic = "Content request was superseded before synchronous source capture.",
                CompletedAtUtc = DateTimeOffset.UtcNow,
            };
        if (request.CancellationToken.IsCancellationRequested)
            return outcomeBase with
            {
                State = PresentationRequestState.Cancelled,
                Diagnostic = "Content request was cancelled before synchronous source capture.",
                CompletedAtUtc = DateTimeOffset.UtcNow,
            };

        request.TransitionTo(PresentationRequestState.Preparing);
        ContentScenePreparationPlan plan;
        try
        {
            var factory = _contentPreparationFactory
                ?? throw new InvalidOperationException("Content projection request has no synchronous source-capture factory.");
            plan = factory(request)
                ?? throw new InvalidOperationException("Content source-capture factory returned null.");
        }
        catch (Exception ex)
        {
            return outcomeBase with
            {
                State = PresentationRequestState.Failed,
                Diagnostic = $"权威内容来源同步读取失败：{ex.Message}",
                CompletedAtUtc = DateTimeOffset.UtcNow,
            };
        }

        // Source capture and desired SCID/2 activation are separated by no asynchronous yield.
        // A mutation invalidation that wins while the source read is running makes this request
        // stale here, so it cannot proceed to Asset I/O.
        lock (_gate)
        {
            if (_closed || _publisher.IsDisposed)
                return RejectedClosedOutcome(request.Sequence, request.Context, "内容来源捕获完成时视口已关闭。");
            if (request.IsSuperseded || !ReferenceEquals(_activeRequest, request))
                return outcomeBase with
                {
                    State = PresentationRequestState.Superseded,
                    Diagnostic = "同步来源读取期间请求已被来源变更或更新请求取代；未启动 Asset I/O。",
                    CompletedAtUtc = DateTimeOffset.UtcNow,
                };
            if (request.CancellationToken.IsCancellationRequested)
                return outcomeBase with
                {
                    State = PresentationRequestState.Cancelled,
                    Diagnostic = "权威内容来源读取期间请求已取消；未启动 Asset I/O。",
                    CompletedAtUtc = DateTimeOffset.UtcNow,
                };

            _publisher.ActivateContentRequest(
                request.Sequence,
                request.Fingerprint,
                plan.ContentIdentity,
                plan.MapInitialStateIdentity,
                plan.SpatialReferenceIdentity,
                plan.LabelSourceFingerprint);
        }

        Task<ContentScenePreparationOutput> preparationTask;
        lock (_gate)
        {
            if (_closed || _publisher.IsDisposed)
                return RejectedClosedOutcome(request.Sequence, request.Context, "视口在内容 Asset 准备开始前已关闭。");
            if (request.IsSuperseded || !ReferenceEquals(_activeRequest, request))
                return outcomeBase with
                {
                    State = PresentationRequestState.Superseded,
                    Diagnostic = "内容 Asset 准备开始前请求已被来源变更或更新请求取代。",
                    CompletedAtUtc = DateTimeOffset.UtcNow,
                };
            if (request.CancellationToken.IsCancellationRequested)
                return outcomeBase with
                {
                    State = PresentationRequestState.Cancelled,
                    Diagnostic = "内容 Asset 准备开始前请求已取消。",
                    CompletedAtUtc = DateTimeOffset.UtcNow,
                };
            if (!_publisher.IsDesiredContentRequest(
                    request.Sequence,
                    request.Fingerprint,
                    plan.ContentIdentity,
                    plan.MapInitialStateIdentity,
                    plan.SpatialReferenceIdentity,
                    plan.LabelSourceFingerprint))
                return outcomeBase with
                {
                    State = PresentationRequestState.RejectedStale,
                    Diagnostic = "内容 Asset 准备开始前 SCID/2 已不再是当前期望身份。",
                    CompletedAtUtc = DateTimeOffset.UtcNow,
                };

            try
            {
                // Invoke the async preparation while holding the coordinator gate only until its
                // synchronous prefix returns. A source mutation cannot win the barrier and then
                // allow a not-yet-started Asset read to begin behind it.
                preparationTask = plan.PrepareAsync(request.CancellationToken);
            }
            catch (Exception ex)
            {
                return outcomeBase with
                {
                    State = PresentationRequestState.Failed,
                    Diagnostic = $"内容准备函数同步启动失败：{ex.Message}",
                    CompletedAtUtc = DateTimeOffset.UtcNow,
                };
            }
        }

        ContentScenePreparationOutput? output;
        try
        {
            output = await preparationTask.ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (request.IsSuperseded)
        {
            return outcomeBase with
            {
                State = PresentationRequestState.Superseded,
                Diagnostic = "内容准备期间被来源变更或更新请求取代。",
                CompletedAtUtc = DateTimeOffset.UtcNow,
            };
        }
        catch (OperationCanceledException) when (request.CancellationToken.IsCancellationRequested)
        {
            return outcomeBase with
            {
                State = PresentationRequestState.Cancelled,
                Diagnostic = "内容准备期间协作取消令牌触发。",
                CompletedAtUtc = DateTimeOffset.UtcNow,
            };
        }
        catch (Exception ex)
        {
            return outcomeBase with
            {
                State = PresentationRequestState.Failed,
                Diagnostic = $"内容准备阶段失败：{ex.Message}",
                CompletedAtUtc = DateTimeOffset.UtcNow,
            };
        }

        if (output is null)
        {
            return outcomeBase with
            {
                State = PresentationRequestState.Failed,
                Diagnostic = "内容准备函数返回 null 输出。",
                CompletedAtUtc = DateTimeOffset.UtcNow,
            };
        }

        if (output.Background is null || output.Content is null)
            return outcomeBase with
            {
                State = PresentationRequestState.Failed,
                Diagnostic = "Content preparation omitted the required background or content result envelope.",
                CompletedAtUtc = DateTimeOffset.UtcNow,
            };

        if (output.Background.Fingerprint != request.Fingerprint
            || output.Content.Fingerprint != request.Fingerprint)
            return outcomeBase with
            {
                State = PresentationRequestState.RejectedStale,
                Diagnostic = "Background/content result ContextFingerprint does not match the exact producing request.",
                CompletedAtUtc = DateTimeOffset.UtcNow,
            };

        if (output.Background.Status != PresentationResultStatus.Completed
            || output.Background.Payload is null
            || output.Background.SchemaVersion != PresentationResultSchemas.BlankScene
            || !string.Equals(output.Background.SubsystemName, PresentationSubsystems.BlankScene, StringComparison.Ordinal))
            return outcomeBase with
            {
                State = PresentationRequestState.Failed,
                Diagnostic = "Content assembly background result is incomplete or has an unsupported schema/subsystem.",
                CompletedAtUtc = DateTimeOffset.UtcNow,
            };

        if (output.Content.Status != PresentationResultStatus.Completed
            || output.Content.Payload is null
            || output.Content.SchemaVersion != PresentationResultSchemas.ContentScene
            || !string.Equals(output.Content.SubsystemName, PresentationSubsystems.ContentScene, StringComparison.Ordinal))
            return outcomeBase with
            {
                State = PresentationRequestState.Failed,
                Diagnostic = "Content projection result is incomplete or has an unsupported schema/subsystem.",
                CompletedAtUtc = DateTimeOffset.UtcNow,
            };

        if (output.Content is { Status: PresentationResultStatus.Completed, Payload: not null } completedContent
            && (completedContent.Payload.ContentIdentity != plan.ContentIdentity
                || !completedContent.Payload.MapInitialStateIdentity.Equals(plan.MapInitialStateIdentity)
                || !completedContent.Payload.SpatialReferenceIdentity.Equals(plan.SpatialReferenceIdentity)))
        {
            return outcomeBase with
            {
                State = PresentationRequestState.RejectedStale,
                Diagnostic = "Completed content payload does not match the synchronously activated SCID/2 source identity.",
                CompletedAtUtc = DateTimeOffset.UtcNow,
            };
        }

        // PRA-04: the separate label-content identity must match the synchronously captured value;
        // a current-Definition rename must never publish a stale label or a mismatched projection.
        if (output.Content is { Status: PresentationResultStatus.Completed, Payload: not null } labelledContent
            && !string.Equals(labelledContent.Payload.LabelSourceFingerprint, plan.LabelSourceFingerprint, StringComparison.Ordinal))
        {
            return outcomeBase with
            {
                State = PresentationRequestState.RejectedStale,
                Diagnostic = "Completed content payload LabelSourceFingerprint does not match the synchronously activated label source identity.",
                CompletedAtUtc = DateTimeOffset.UtcNow,
            };
        }

        // The latest desired SCID/2 check, assembly and final publisher call share the coordinator
        // gate. Source mutation invalidation therefore cannot slip between freshness validation
        // and the atomic publication attempt; TryPublish independently repeats the source checks.
        lock (_gate)
        {
            if (_closed || _publisher.IsDisposed)
                return RejectedClosedOutcome(request.Sequence, request.Context, "内容准备完成时视口已关闭。");
            if (request.IsSuperseded || !ReferenceEquals(_activeRequest, request))
                return outcomeBase with
                {
                    State = PresentationRequestState.Superseded,
                    Diagnostic = "内容准备完成前已被来源变更或更新请求取代。",
                    CompletedAtUtc = DateTimeOffset.UtcNow,
                };

            if (!_publisher.IsDesiredContentRequest(
                    request.Sequence,
                    request.Fingerprint,
                    plan.ContentIdentity,
                    plan.MapInitialStateIdentity,
                    plan.SpatialReferenceIdentity,
                    plan.LabelSourceFingerprint))
                return outcomeBase with
                {
                    State = PresentationRequestState.RejectedStale,
                    Diagnostic = "内容候选的 SCID/2 或来源身份已不再是当前期望身份。",
                    CompletedAtUtc = DateTimeOffset.UtcNow,
                };

            request.TransitionTo(PresentationRequestState.Assembling);
            long candidateVersion;
            try
            {
                candidateVersion = _publisher.AllocateCandidateVersion();
            }
            catch (InvalidOperationException ex)
            {
                return RejectedClosedOutcome(request.Sequence, request.Context, $"候选版本分配被拒绝：{ex.Message}");
            }

            SceneAssemblyResult assembly;
            try
            {
                assembly = _assembler.AssembleContent(
                    request.Context,
                    output.Background,
                    output.Content,
                    plan.MapInitialStateIdentity,
                    plan.SpatialReferenceIdentity,
                    candidateVersion,
                    output.ExplicitlyOptionalLayers);
            }
            catch (Exception ex)
            {
                return outcomeBase with
                {
                    State = PresentationRequestState.Failed,
                    Diagnostic = $"内容装配异常：{ex.Message}",
                    CompletedAtUtc = DateTimeOffset.UtcNow,
                };
            }

            if (!assembly.Success || assembly.Snapshot is null)
            {
                return outcomeBase with
                {
                    State = PresentationRequestState.Failed,
                    Diagnostic = $"内容装配被拒绝（{assembly.RejectionStage}）：{assembly.Diagnostic}",
                    RejectionStage = assembly.RejectionStage,
                    CompletedAtUtc = DateTimeOffset.UtcNow,
                };
            }

            request.TransitionTo(PresentationRequestState.Ready);
            if (!_publisher.TryPublish(assembly.Snapshot, request.Sequence, out var published, out var rejectionReason))
            {
                if (rejectionReason is SceneSnapshotPublisher.RejectCoordinatorClosed
                    or SceneSnapshotPublisher.RejectPublisherDisposed)
                    return RejectedClosedOutcome(request.Sequence, request.Context, $"内容发布被拒绝（{rejectionReason}）。");

                return outcomeBase with
                {
                    State = PresentationRequestState.RejectedStale,
                    Diagnostic = $"内容发布被拒绝（{rejectionReason}）。",
                    CompletedAtUtc = DateTimeOffset.UtcNow,
                };
            }

            request.TransitionTo(PresentationRequestState.Published);
            return outcomeBase with
            {
                State = PresentationRequestState.Published,
                PublishedSnapshotVersion = published!.SnapshotVersion,
                CompletedAtUtc = DateTimeOffset.UtcNow,
            };
        }
    }

    private static PresentationRequestOutcome RejectedClosedOutcome(long sequence, PresentationContext context, string diagnostic)
        => new()
        {
            Sequence = sequence,
            FingerprintHex = context.Fingerprint.ToHex(),
            MapId = context.MapId,
            BranchId = context.BranchId,
            HistoricalTimeCanonical = context.HistoricalTime.Canonical(),
            State = PresentationRequestState.RejectedClosed,
            Diagnostic = diagnostic,
            CompletedAtUtc = DateTimeOffset.UtcNow,
        };

    /// <summary>
    /// M1 默认准备：为上下文组合中性空白场景结果（上下文印记在组合时盖上，
    /// 绝不事后改贴）。无任何 IO/Domain 查询。
    /// </summary>
    private static Task<ScenePreparationOutput> DefaultBlankScenePreparationAsync(
        PresentationRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var content = new BlankSceneContent(new BlankBackgroundItem(
            SceneItemIds.BlankBackground, NeutralBackgroundTokens.BuiltinNeutralV1));
        var result = PresentationResult<BlankSceneContent>.Completed(
            request.Fingerprint, PresentationSubsystems.BlankScene, PresentationResultSchemas.BlankScene, content);
        return Task.FromResult(new ScenePreparationOutput(result, ExplicitlyOptionalLayers: null));
    }

    /// <summary>
    /// 关闭：停止接受新请求、协作取消未完成请求、在发布器锁内置位关闭屏障
    /// （<see cref="SceneSnapshotPublisher.MarkCoordinatorClosed"/>——此后一切
    /// 最终发布决策一律拒绝，关闭与发布决策之间由发布器锁保证全序，F-1 修复）。
    /// 其后的迟到完成一律 RejectedClosed。幂等。
    /// 发布器释放归视口运行时（<see cref="ViewportPresentationRuntime"/>）所有。
    /// </summary>
    public Task CloseAsync()
    {
        lock (_gate)
        {
            if (_closed)
            {
                return Task.CompletedTask;
            }

            _closed = true;
            _activeRequest?.TryCancel();
            // 线性化点：与 ActivateRequest 同向持锁（协调器 gate → 发布器 gate）。
            // 本调用返回后，任何尚未完成最终发布决策的请求都必然得到 RejectedClosed。
            _publisher.MarkCoordinatorClosed();
        }

        _closeCts.Cancel();
        return Task.CompletedTask;
    }

    /// <summary>IAsyncDisposable 等价于 CloseAsync 并释放内部取消源。</summary>
    public async ValueTask DisposeAsync()
    {
        await CloseAsync().ConfigureAwait(false);
        _closeCts.Dispose();
    }

    private PresentationRequestOutcome Record(PresentationRequestOutcome outcome)
    {
        lock (_gate)
        {
            _recentOutcomes[_recentIndex] = outcome;
            _recentIndex = (_recentIndex + 1) % RecentOutcomeCapacity;

            switch (outcome.State)
            {
                case PresentationRequestState.Published:
                    _prepared += 1;
                    _published += 1;
                    break;
                case PresentationRequestState.RejectedStale:
                    // 已完成准备与装配、在发布校验处被拒。
                    _prepared += 1;
                    _publicationRejections += 1;
                    break;
                case PresentationRequestState.Superseded:
                    _superseded += 1;
                    break;
                case PresentationRequestState.Cancelled:
                    _cancelled += 1;
                    break;
                case PresentationRequestState.Failed:
                    if (outcome.RejectionStage is not null)
                    {
                        _prepared += 1;
                        _assemblyRejections += 1;
                    }
                    else
                    {
                        _preparationFailures += 1;
                    }

                    break;
                case PresentationRequestState.RejectedClosed:
                    _rejectedClosed += 1;
                    break;
            }

            return outcome;
        }
    }
}

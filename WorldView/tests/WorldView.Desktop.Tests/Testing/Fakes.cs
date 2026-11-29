using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using WorldView.Application.Abstractions;
using WorldView.Application.Bootstrap;
using WorldView.Application.Packaging;
using WorldView.Application.Sessions;
using WorldView.Application.UseCases;
using WorldView.Domain.Time;

namespace WorldView.Desktop.Tests.Testing;

/// <summary>
/// Desktop ViewModel 测试用的最小替身（本工程不引用 Application.Tests 的替身，
/// 按端口契约自备；仅覆盖 ViewModel 路径所需的成员）。
/// </summary>
public static class TestSessions
{
    /// <summary>构造 Ready 会话（公开 API：TryCompleteOpen 使 Opening→Ready）。</summary>
    public static ProjectSession CreateReadySession(
        Guid? projectId = null,
        IPackageDatabase? database = null,
        IAssetStore? assetStore = null)
    {
        var session = new ProjectSession(
            Guid.NewGuid(),
            "C:\\pkg\\demo.wvproject",
            PackageManifest.CreateV1(DateTimeOffset.UtcNow),
            database ?? new StubPackageDatabase(),
            assetStore ?? new StubAssetStore(),
            projectId ?? Guid.NewGuid());
        Assert.True(session.TryCompleteOpen());
        return session;
    }
}

public sealed class StubPackageDatabase : IPackageDatabase
{
    public string DatabasePath => "project.sqlite";

    public bool IsDisposed { get; private set; }

    /// <summary>DisposeAsync 调用计数（生命周期测试：断言不提前释放 / 只释放一次）。</summary>
    public int DisposeCount { get; private set; }

    /// <summary>失败注入：DisposeAsync 抛出该异常（C2 失败路径测试用）。</summary>
    public Exception? DisposeFailure { get; set; }

    public Task OpenAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task<bool> IntegrityCheckAsync(CancellationToken cancellationToken = default) => Task.FromResult(true);

    public Task<BootstrapMetadata?> ReadMetadataAsync(CancellationToken cancellationToken = default)
        => Task.FromResult<BootstrapMetadata?>(null);

    public Task WriteMetadataAsync(BootstrapMetadata metadata, CancellationToken cancellationToken = default)
        => Task.CompletedTask;

    public ValueTask DisposeAsync()
    {
        IsDisposed = true;
        DisposeCount++;
        if (DisposeFailure is { } failure)
        {
            return ValueTask.FromException(failure);
        }

        return ValueTask.CompletedTask;
    }
}

public sealed class StubAssetStore : IAssetStore
{
    /// <summary>失败注入：指定操作抛出异常（用于关闭重试测试）。</summary>
    public Func<string, Exception?>? FailureHook { get; set; }

    public int DisposeAttempts { get; private set; }

    public int DisposeSuccesses { get; private set; }

    public string RootPath => "/stub-assets";

    /// <summary>DisposeAsync 调用计数（生命周期测试：断言不提前释放）。</summary>
    public int DisposeCount { get; private set; }

    public Task<AssetPutResult> PutAsync(Stream content, CancellationToken cancellationToken = default)
        => Task.FromResult(AssetPutResult.Ok(Guid.NewGuid().ToString("N")));

    public Task<Stream?> OpenReadAsync(string contentHash, CancellationToken cancellationToken = default)
        => Task.FromResult<Stream?>(null);

    public bool Exists(string contentHash) => false;

    public ValueTask DisposeAsync()
    {
        DisposeCount++;
        DisposeAttempts++;
        if (FailureHook?.Invoke("AssetStore:Dispose") is { } failure)
        {
            throw failure;
        }

        DisposeSuccesses++;
        return ValueTask.CompletedTask;
    }
}

/// <summary>可编排结果的地图创建替身；成功时把创建的地图写入可选的查询替身（模拟正式持久化）。</summary>
public sealed class FakeMapCreationService : IMapCreationService
{
    private readonly FakeMapQueryService? _linkedQuery;

    public FakeMapCreationService(FakeMapQueryService? linkedQuery = null)
    {
        _linkedQuery = linkedQuery;
    }

    public List<MapCreationRequest> Requests { get; } = new();

    public MapCreationResult? NextResult { get; set; }

    /// <summary>设置后 CreateAsync 挂起直到释放（重复提交守卫测试用）。</summary>
    public TaskCompletionSource? Gate { get; set; }

    public int InFlight { get; private set; }

    public async Task<MapCreationResult> CreateAsync(MapCreationRequest request, CancellationToken cancellationToken = default)
    {
        Requests.Add(request);
        InFlight++;
        try
        {
            if (Gate is { } gate)
            {
                await gate.Task.WaitAsync(cancellationToken);
            }

            cancellationToken.ThrowIfCancellationRequested();
            if (NextResult is { } injected)
            {
                return injected;
            }

            var map = new MapSummary { MapId = Guid.NewGuid(), DisplayName = request.MapName.Trim() };
            _linkedQuery?.Maps.Add(map);
            return MapCreationResult.Ok(map);
        }
        finally
        {
            InFlight--;
        }
    }
}

public sealed class FakeMapQueryService : IMapQueryService
{
    public List<MapSummary> Maps { get; } = new();

    public Task<IReadOnlyList<MapSummary>> ListMapsAsync(Guid projectId, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<MapSummary>>(Maps.ToArray());

    public Task<MapSummary?> GetMapAsync(Guid projectId, Guid mapId, CancellationToken cancellationToken = default)
        => Task.FromResult<MapSummary?>(Maps.FirstOrDefault(m => m.MapId == mapId));
}

/// <summary>固定成功的上下文解析替身（WP-UI-04B：VM 打开工作区路径测试用）。
/// WP-30C-UI-TABS-01：ResolveCount 记录解析调用次数（快速激活路径不得触发会话往返）。</summary>
public sealed class StubContextResolver : IWorkspaceContextResolver
{
    /// <summary>ResolveAsync 调用计数（测试断言"快速激活不重复解析"）。</summary>
    public int ResolveCount { get; private set; }

    public Task<WorkspaceContextResolution> ResolveAsync(
        Guid projectId, Guid mapId, Guid? branchId, string? historicalTimeInput, CancellationToken cancellationToken = default)
    {
        ResolveCount++;
        return Task.FromResult(WorkspaceContextResolution.Ok(new ValidatedWorkspaceContext
        {
            MapId = mapId,
            BranchId = branchId,
            RootHistoryId = Guid.NewGuid(),
            HistoricalTime = HistoricalTime.Epoch,
        }));
    }
}

/// <summary>
/// 门控成功的上下文解析替身（WP-30C-UI-TABS-01）：ResolveAsync 挂起直到 <see
/// cref="Release"/>，用于在测试中把"打开地图"固定在途状态——确定性验证 Loading
/// 状态机与防重复入口守卫（连续点击只产生一次解析、一个会话），无轮询、无延迟。
/// </summary>
public sealed class GatedWorkspaceContextResolver : IWorkspaceContextResolver
{
    private readonly TaskCompletionSource _gate = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>ResolveAsync 实际进入的次数（守卫拒绝的请求不会到达解析层）。</summary>
    public int ResolveCount { get; private set; }

    /// <summary>释放门控：所有挂起的解析以成功结果继续。</summary>
    public void Release() => _gate.TrySetResult();

    public async Task<WorkspaceContextResolution> ResolveAsync(
        Guid projectId, Guid mapId, Guid? branchId, string? historicalTimeInput, CancellationToken cancellationToken = default)
    {
        ResolveCount++;
        await _gate.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
        return WorkspaceContextResolution.Ok(new ValidatedWorkspaceContext
        {
            MapId = mapId,
            BranchId = branchId,
            RootHistoryId = Guid.NewGuid(),
            HistoricalTime = HistoricalTime.Epoch,
        });
    }
}

/// <summary>
/// 工作区上下文解析替身：默认成功（默认/主历史 + 纪元时间）；可注入失败诊断。
/// 与 Application.Tests 的 FakeResolver 同契约、自备实现（Desktop.Tests 不引用其替身）。
/// </summary>
public sealed class FakeWorkspaceContextResolver : IWorkspaceContextResolver
{
    public bool Succeed { get; set; } = true;

    public string? FailureDiagnostic { get; set; } = "Branch/历史时间解析未通过（测试注入）。";

    public Task<WorkspaceContextResolution> ResolveAsync(
        Guid projectId,
        Guid mapId,
        Guid? branchId,
        string? historicalTimeInput,
        CancellationToken cancellationToken = default)
    {
        if (!Succeed)
        {
            return Task.FromResult(WorkspaceContextResolution.Failed(FailureDiagnostic!));
        }

        return Task.FromResult(WorkspaceContextResolution.Ok(new ValidatedWorkspaceContext
        {
            MapId = mapId,
            BranchId = branchId,
            RootHistoryId = Guid.NewGuid(),
            HistoricalTime = HistoricalTime.Epoch,
        }));
    }
}

/// <summary>
/// 可注入故障的日志替身（DEF-03）：Warn 可被配置为主动抛异常，
/// 用于验证 C2 编排路径的日志异常不参与生命周期收尾的控制流。
/// </summary>
public sealed class FakeAppLog : IAppLog
{
    public int WarnCount { get; private set; }

    /// <summary>Info 调用计数（R3：过期请求结果丢弃留痕的确定性完成信号）。</summary>
    public int InfoCount { get; private set; }

    /// <summary>Info 消息记录（R3：丢弃留痕断言用）。</summary>
    public List<string> InfoMessages { get; } = new();

    /// <summary>Warn 实际抛出异常的次数（与 WarnCount 分离：调用过 ≠ 抛出过）。</summary>
    public int WarnThrowCount { get; private set; }

    public List<string> WarnMessages { get; } = new();

    /// <summary>非 null 时 Warn 调用抛出该异常（模拟日志实现自身故障）。</summary>
    public Exception? WarnFailure { get; set; }

    private readonly object _infoGate = new();

    /// <summary>Info 等待器注册表（R3-R1-02：TCS 信号替代轮询）。</summary>
    private readonly List<(Func<string, bool> Match, TaskCompletionSource Signal)> _infoWaiters = new();

    /// <summary>
    /// 确定性等待一条匹配的 Info 留痕（R3-R1-02）：先在锁内检查已有消息（消除
    /// "留痕先于注册发生"的丢失窗口），再注册 TCS 等待器，由 Info 调用触发首个
    /// 匹配等待器。无轮询、无固定延迟；<paramref name="timeout"/> 仅作挂死保护。
    /// </summary>
    public Task WaitForInfoAsync(Func<string, bool> match, TimeSpan timeout)
    {
        lock (_infoGate)
        {
            if (InfoMessages.Any(match))
            {
                return Task.CompletedTask;
            }

            var signal = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _infoWaiters.Add((match, signal));
            return signal.Task.WaitAsync(timeout);
        }
    }

    public void Info(string category, string message)
    {
        TaskCompletionSource? toSignal = null;
        lock (_infoGate)
        {
            InfoCount++;
            InfoMessages.Add(message);

            var index = _infoWaiters.FindIndex(w => w.Match(message));
            if (index >= 0)
            {
                toSignal = _infoWaiters[index].Signal;
                _infoWaiters.RemoveAt(index);
            }
        }

        toSignal?.TrySetResult();
    }

    public void Warn(string category, string message, Exception? exception = null)
    {
        WarnCount++;
        WarnMessages.Add(message);
        if (WarnFailure is { } failure)
        {
            WarnThrowCount++;
            throw failure;
        }
    }

    public void Error(string category, string message, Exception? exception = null)
    {
    }
}

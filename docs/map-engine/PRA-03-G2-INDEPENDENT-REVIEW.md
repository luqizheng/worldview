# PRA-03 G2 整体独立技术审查报告（Fresh-Clone）

- 日期：2026-12-09
- 审查对象：PRA-03 G2 空间索引能力整体（PR #119 主体 + 已验收 PR #120 follow-up 的最终候选代码树）
- **Base SHA：`57736812060fffbeddf49f5c953bbe3f9ab43df0`（master）**
- PR #119：`feat/pra-03-g2-spatial-index`，HEAD `85ec62407964815db4dd2e403a5a03628a2e64e7`
- PR #120：`fix/pra-03-g2-review-followups`，HEAD `66f5e1919d63798e9ae6f80b15f31711c61c4beb`（base = PR #119 HEAD）
- **最终审查 HEAD：`66f5e1919d63798e9ae6f80b15f31711c61c4beb`**
- 仓库：https://github.com/luqizheng/worldview
- **专家/后续审阅者请从 GitHub 读取本文档**（分支 `review/pra-03-g2-independent-review`），GitHub 副本为权威版本。

**证据分级约定**：本报告区分【已执行】（本审查环境实际执行且通过）、【源码审查】（仅通过逐行源码阅读核实）、【未执行】、【环境无法验证】。不把推断写成执行证据。

---

## 1. 审查对象与 SHA 验证【已执行】

审查前在开发工作区（只读）与 fresh-clone（执行）两处独立验证：

| 检查 | 命令依据 | 结果 |
|---|---|---|
| Base SHA 存在且 = origin/master | `git rev-parse` | ✅ `57736812…` = `origin/master` |
| PR #119 远程 HEAD | `git rev-parse origin/feat/pra-03-g2-spatial-index` | ✅ `85ec6240…` 与任务书一致 |
| PR #120 远程 HEAD | `git rev-parse origin/fix/pra-03-g2-review-followups` | ✅ `66f5e191…` 与任务书一致 |
| Base → #119 祖先 | `git merge-base --is-ancestor` | ✅ 成立 |
| #119 → #120 祖先 | `git merge-base --is-ancestor` | ✅ 成立（85ec6240 为 66f5e191 的直系祖先，实际是祖父：66f5e191 → 51993ced → 85ec6240） |
| base..final 提交数 | `git rev-list --count` | 9 个 commit |
| 工作树最终 SHA | `git rev-parse HEAD`（fresh-clone 内） | ✅ `66f5e191…` 逐字一致，detached HEAD，`git status --porcelain` 零跟踪文件改动 |
| 审查结束时 HEAD 未变 | 审查收尾复核 | ✅ 仍为 `66f5e191…` |

远程 HEAD 与任务书固定值完全一致，未发生需要停止的审查对象漂移。

## 2. Fresh-Clone 过程与工作目录【已执行】

- 全新 clone 自 GitHub（SSH over 443；本机直连 HTTPS 被阻断），路径 **`C:\review-tmp\pra03-g2-review-01\worldview`** ——全新空目录，**非实现者工作目录**（`C:\projects\world-view`），未复用其 `bin/`、`obj/`、测试结果或任何构建产物。
- `git checkout --detach 66f5e1919d63798e9ae6f80b15f31711c61c4beb`；`git rev-parse HEAD` 与 `git log -1` 确认 HEAD 即审查 SHA。
- 全程未修改任何实现/测试文件；审查结束时 `git status --short` 仅含 gitignore 的 `bin/obj` 与审查外部产物（在 clone 目录之外）。
- **透明披露**：`dotnet restore` 使用机器级全局 NuGet 包缓存（~/.nuget/packages）。这是依赖包缓存而非构建产物；restore 在 fresh clone 内全新执行，构建从零编译。未使用任何实现者工作区的构建输出。
- 辅助对照材料：前置审查报告（G2-FIX-01 审查、PR #120 follow-up 审查）**不在被审 HEAD 的 docs 树内**，按任务书 §4 第 8 项从分支 `review/pra-03-g2-fix01-independent-review` 与 `review/pra-03-g2-fix01-followup-independent-review` 读取，仅作背景与数字核对；其结论未替代本审查的任何独立检查。

## 3. 环境、SDK、工具版本【已执行】

| 项 | 值 |
|---|---|
| OS | Windows 10.0.26300 x64（win32 / Git Bash） |
| 架构 | AMD64（AMD Ryzen 9 9950X，31.1 GB RAM） |
| .NET SDK | 11.0.100（`dotnet --list-sdks` 仅此一个） |
| `global.json` | `WorldView/global.json`：`{"test":{"runner":"Microsoft.Testing.Platform"}}`（无 SDK 版本固定） |
| Git | 2.56.1.windows.1 |
| 测试执行方式 | solution 级 `dotnet test WorldView.sln`（MTP）在本 fresh-clone 环境正常工作，无需降级到直调 DLL；10 测试显式核验另用 `dotnet exec` 直调 DLL + `-list tests` / `-class` / `-xml` |

Windows 是本次唯一验收平台；macOS 按产品决定在 CI 中临时停用（workflow 注释明示），本次未验证 macOS，符合任务书范围。

## 4. PR #119 / #120 祖先关系与提交范围【已执行】

`git log --oneline 57736812..66f5e191`（9 commits，逐 commit `git show --stat` 核对）：

| Commit | 内容 | 性质 |
|---|---|---|
| `6ac52f8` | plan.md +13（G2 授权记录 §10.72） | docs |
| `e8bdfcb` | Taskbook +13/−1（G2 授权条款） | docs |
| `65bc073` | 设计准备文档 +11/−1（授权状态更新 §9） | docs |
| `bdc8773` | **G2 主体实现**：ViewportQueryRegion.cs +132、SnapshotSpatialIndex.cs +144、SceneContentModel.cs +16、4 个测试文件 +1100、Taskbook +19、plan.md +11（9 文件 +1421） | 实现 |
| `6a607e3` | **G2-FIX-01**：ViewportQueryRegion.cs +33、SnapshotSpatialIndex.cs +30、ViewportQueryRegionTests.cs +168（3 文件） | 实现 |
| `41900a8` | Taskbook 记录 G2-FIX-01 修正 | docs |
| `85ec624` | Taskbook 记录 G2-FIX-01 行为与门禁 | docs |
| `51993ced` | **F-1**：SnapshotSpatialIndexEligibleEntriesTests.cs +350（新文件）；**F-2**：Taskbook +5/−1 | 测试+docs |
| `66f5e191` | plan.md +14（§10.75 follow-up 交付记录） | docs |

合计 11 个文件，+2032/−2。生产文件仅 3 个：`SnapshotSpatialIndex.cs`（新）、`ViewportQueryRegion.cs`（新）、`SceneContentModel.cs`（+16，仅新增 `SceneBounds.Overlaps`）。

## 5. 必读文档及其约束

全部在精确 HEAD 树内读取，约束提取如下【源码审查】：

1. **plan.md**（最高优先级）：§10.70–§10.75 为 G2 全链路权威记录。关键约束：严格按已审查收敛的最小设计执行（§10.72 授权原话）；诊断数据不得作为 CI timing 阈值（§10.73）；G2 未 APPROVED、G3–G5 BLOCKED / NOT AUTHORIZED（§10.74/§10.75）。
2. **PRA-03-IMPLEMENTATION-TASKBOOK-v0.5.md** §G2/§G2 实现记录/§G2-FIX-01：索引资格规则单一权威（MapGeometry 正式内容、非空 RenderBounds、ItemId ordinal）；单一 fail-open 行为；FIX-01 修正后的三路选择契约。
3. **PRA-03-G2-DESIGN-REVIEW-AND-IMPLEMENTATION-PREP-v0.1.md** §4–§6（实现契约基准）：精确快照绑定、inclusive 查询、四角逆变换、单一 device-pixel AA guard、数值 fail-open、线性扫描即正式实现、显式 non-goals（§7）与必需测试矩阵（§6）。
4. **world-view-renderer-contract-and-scene-model-v0.1.md**：空间索引是 presentation 派生物（§ownership）；相机 pan/zoom 不使 map-space 索引失效；§16.2 broad-phase 不得有 false negative；§17 第 6 步（culling+index）与第 7 步（hit testing）分离。
5. **world-view-spatial-presentation-and-geometry-interaction-contract-v0.1.md** §6：索引 derived/disposable、false positive 可接受 / false negative 不可接受、§6.5 查询绑定单一不可变 generation、不得混代返回。
6. **world-view-spatial-presentation-and-editing-interaction-contract-v0.1.md** §6：索引不回答拓扑/合法性/选择；§6.5 大几何缓解与不得静默截断候选。
7. **WP-40-B1-STYLE-01-INDEPENDENT-REVIEW-01.md**：RenderBounds 的既有语义——marker radius 与 stroke width 均为 Map-space 单位（Point 1.25、Line 0.55、Polygon 0.35），即 RenderBounds 已含 marker/stroke footprint。此语义被 `SceneContentItem` 构造（`RenderBounds = geometryBounds.Expand(markerRadius + strokeWidth/2)`）与测试精确锚定。
8. **G2-FIX-01 独立审查报告**（APPROVED_WITH_FOLLOW_UP @ 6a607e3，F-1/F-2/F-3 三项 P3）与 **PR #120 follow-up 独立审查报告**（APPROVED @ 66f5e191，O-1/O-2 两条信息性观察）——从 review 分支读取，仅作背景；本审查对 F-1 十项测试的判断由本次独立重读得出（§11）。

文档陈述与精确 HEAD 实际情况的差异：发现 1 处测试计数偏差（Taskbook 称 `SnapshotSpatialIndexTests (13)`，实际 15 个，bdc8773 即如此），已记为 P3-2（§15）。其余状态、数字、路径、门禁表述与实际一致。

## 6. 逐项设计契约审查结果（任务书 §5.A）

**结论：全部 PASS。** 证据均为【源码审查】+ 对应测试【已执行】。

| # | 契约项 | 结论 | 证据 |
|---|---|---|---|
| A1 | 索引位于现有 Presentation 项目，不加新 Assembly | ✅ | `WorldView/src/WorldView.Presentation/Scene/SnapshotSpatialIndex.cs`；diff 无 csproj/sln 改动 |
| A2 | 只索引 `SceneLayerIds.MapGeometry` 正式 `SceneContentItem` | ✅ | SnapshotSpatialIndex.cs:94/98（ordinal 比较 + `is not SceneContentItem`）；测试 `GetEligibleEntries_ExcludesItemsOutsideMapGeometryLayer`、`ExcludesPresentationOnlyItems` |
| A3 | 只用 RenderBounds，不用 GeometryBounds | ✅ | 索引/条目/查询全部仅触 `RenderBounds`（grep 全文核实）；测试 `IndexEntries_PreserveItemReferenceFingerprintAndRenderBounds` |
| A4 | 不含背景层 / presentation-only / Empty RenderBounds | ✅ | SnapshotSpatialIndex.cs:94–102；测试 `BackgroundItems_AreNeverIndexed`、`FailOpen_ExcludesIneligibleContent`（BlankBackgroundItem 置于 MapGeometry 层内真实触发类型分支） |
| A5 | 索引不可变；条目保留原始 Item 引用、ItemId、ContentFingerprint、RenderBounds | ✅ | `sealed` + 只读属性 + `ImmutableArray`；条目四字段构造期拷贝（SnapshotSpatialIndex.cs:15–34）；测试 `Assert.Same` |
| A6 | inclusive AABB overlap，边界相接命中 | ✅ | `SceneBounds.Overlaps` 闭区间比较（SceneContentModel.cs:91–99）；测试 `Query_EdgeTouchingBounds_AreInclusive`、`EdgeTouchingRectangles_AreInclusive` |
| A7 | 结果稳定、无重复、ItemId ordinal 排序 | ✅ | 构建期 `builder.Sort(CompareOrdinal(ItemId))`（:108）+ 线性扫描天然有序（:132–140）；测试 `Query_ResultOrder_IsStableAcrossRebuildsAndInsertionOrders`、`Query_NeverReturnsDuplicates`、oracle 等价测试（顺序敏感 `Assert.Equal`） |
| A8 | 精确 Snapshot 对象引用 + ContentIdentity 双重校验 | ✅ | `ValidateBinding`（:153–163）：`ReferenceEquals` 先行，Identity 次之；测试 `Query_RejectsDifferentSnapshotReference_EvenWhenContentIdentityIsEqual` |
| A9 | SnapshotVersion / ViewportGeneration 不作内容身份 | ✅ | 两文件中仅出现于注释；`SnapshotVersion_IsNeverPartOfIndexIdentityOrQueryResults` 反射断言公开面无 SnapshotVersion 成员；ViewportQueryRegion 不读 ViewportGeneration |
| A10 | 不引入第二套 camera transform | ✅ | 复用既有 `ViewportTransform`/`ViewportCamera`，无新 transform 类型 |
| A11 | 不增加 synthetic rotation | ✅ | 四角推导不引 rotation 参数/assertion（ViewportQueryRegion.cs:66–102） |
| A12 | 视口查询只用捕获 `ViewportFrameInput`，不读 ViewModel | ✅ | helper 签名 `in ViewportFrameInput`（readonly record struct，ViewportFrameInput.cs:22–31），全部字段取自 frame；无任何 ViewModel 引用 |
| A13 | 四角逆变换形成保守 AABB | ✅ | :66–102 四角 `ScreenToWorld` + Min/Max 聚合；测试 `TryCompute_CoversExactlyTheFourInverseTransformedCorners`（精确手算值） |
| A14 | AA guard 只有一套，按 device pixel 换算 map-space | ✅ | ε = 1/(Zoom × RenderScaling)（:50–57），唯一 guard；RenderBounds 已含 footprint（见 §5 文档 7 与 `SceneContentItem` 构造） |
| A15 | 数值异常 fail-open，无 false negative | ✅ | §9 逐链路核实；测试 `FailsOpen_OnNonFiniteOrInvalidInputs`（NaN/±Inf/0/负值 × 5 参数）、`FailsOpen_OnCornerTransformOverflow` |
| A16 | 不接入生产 Renderer、不改 draw order | ✅ | 全仓 grep：`SnapshotSpatialIndex` 生产消费者仅 `ViewportQueryRegion`；`MapSceneRenderer`/`MapViewportBinding`/Publisher/Coordinator 零改动（diff 文件清单） |
| A17 | 不引入 async build/cancellation/install-race、替代树、额外基础设施 | ✅ | 两新文件 grep 无 Task/CancellationToken/async/Thread；同步构造；无 Sorted-X/BVH/R-tree；无新项目/包（§16） |

## 7. SnapshotSpatialIndex 源码审查（任务书 §5.B）

全部结论基于全文逐行阅读 + 调用路径/边界条件推演【源码审查】。

- **`BuildEligibleEntries` 资格判断（:89–110）**：严格且完整——层过滤（`StringComparison.Ordinal`）、类型过滤（`is not SceneContentItem`）、空 RenderBounds 过滤三规则齐全；索引构造（:68）与 `GetEligibleEntries`（:85）调用**同一个**私有实现，单一规则权威，无漂移可能。
- **重复收录**：线性单遍扫描，每个 item 至多产生一个条目。唯一理论路径是同一 Snapshot 存在两个 MapGeometry 层——经源码核实不可达：`SceneAssembler` 只构造一个 MapGeometry 层（SceneAssembler.cs:277）且拒绝重复图层 ID（:300–302）、拒绝重复 ItemId（:261 `seenIds.Add`）。测试 `Query_NeverReturnsDuplicates` 直接断言。
- **排序确定性**：`ImmutableArray.Builder.Sort(IComparer)` 底层是不稳定排序，但排序键为 ItemId；装配器保证 SceneSnapshot 内 ItemId 唯一（上述 :261），全序无并列，不稳定排序不影响结果；同一输入序列在 .NET 内省排序下结果确定。跨插入顺序确定性由测试 `Query_ResultOrder_IsStable…`（forward/shuffled/重建三方一致 + 自身 ordinal 有序）实证。测试用 `BuildSnapshot` 直构（绕过装配器排序校验）依然稳定，因为直构夹具也无重复 ItemId。
- **`Query`（:126–141）**：先 `ValidateBinding` 再查询——身份校验无法被查询结果绕过；Empty 查询矩形 / 0 条目 → 空结果（契约明确）；线性 inclusive 扫描；无错误遗漏候选的路径（扫描穷尽全部条目，`Overlaps` 为唯一判定且保守闭区间）。返回 `List` 以 `IReadOnlyList` 暴露——API 面无可变写回（除非调用方强制转型，非索引契约问题）。
- **`QueryAll`（:147–151）**：同样先 `ValidateBinding`，返回构建期有序全集——严格身份校验保持。
- **同 SCID 不同 Snapshot 对象**：`ValidateBinding` 的 `ReferenceEquals` 检查在任何条目访问之前抛 `InvalidOperationException`；同 SCID 不同实例的拒绝由测试实证（snapshotA/snapshotB 同 Compute 身份、candidateSnapshotVersion 1 vs 7）。
- **`GetEligibleEntries`（:82–86）**：静态、无身份校验（by design——FIX-01 的 fallback 语义就是"从传入 Snapshot 提取"），只按传入参数包装该 Snapshot 自己 `Layers` 中的对象，不存在回读旧索引/旧 Snapshot 的路径（它根本不持有任何索引状态）；null 参数 `ThrowIfNull`。全仓生产消费者仅 `SelectVisibleCandidates`（Desktop）与测试。
- **`SnapshotSpatialIndexEntry` 公开 API（:13–34）**：条目本身无内部不变量（纯不可变值持有者）；索引只消费自建条目，外部构造条目不会进入任何索引。但公开构造函数允许构造出 `RenderBounds` ≠ `item.RenderBounds`、或 `ContentFingerprint` 与 item 不一致的字面不一致条目——不会破坏索引行为，但长期看该类型是为索引服务的内部载体，public 构造面属于超出当前需要的能力面。→ 记 **P3-1**（§15），G2 范围内无需行动，建议 G5 设计索引所有权/安装点时一并收紧可见性。
- **ContentFingerprint / RenderBounds 同源**：构造路径唯一（`BuildEligibleEntries` 从同一 `contentItem` 一次读取 `RenderBounds` 并传引用）；`SceneContentItem.RenderBounds` 是构造期一次计算并存储的 get-only 自动属性（SceneItems.cs:41/69），无二次计算、无不一致窗口。测试 `IndexEntries_Preserve…` 断言条目值与 item 自身字段相等 + `Assert.Same(item)`。

## 8. SceneBounds 审查（任务书 §5.C）

【源码审查】+ 单元测试【已执行】。

- **inclusive 比较**（SceneContentModel.cs:91–99）：四个闭区间不等式正确；`EdgeTouchingRectangles_AreInclusive`（角接触 x=10,y=10）、`PointSizedBounds_TouchAtOnePoint_Overlap`（零尺寸点边界与区域接触）、`ContainedRectangle_OverlapsOuter`、`DisjointRectangles_DoNotOverlap`（错开 0.0001 不命中）、`EmptyBounds_NeverOverlap`（Empty/Empty、Empty/非 Empty 均恒 false）全部实证。
- **Empty 语义**：`default(SceneBounds)`（`_hasContent=false`，坐标全 0）是唯一 Empty 值；`Overlaps` 先查 `IsEmpty`，底层 0 值永不参与比较——Empty-Empty 相交不会因双 0 坐标误报 true。
- **极值 / 相同边界 / 零宽高**：`FromCorners` 允许 minX==maxX（零宽）与有限任意幅值；IEEE 比较对 ±MaxValue 正确。NaN/±Inf 经 `FromCorners`/`FromPoints` 的 `IsFinite` 门禁无法进入任何存储的 SceneBounds——不存在由非有限坐标导致的错误命中/漏命中。
- **构造与 Expand 一致性**：`Expand`（:71–83）仅向外扩展（`BitDecrement/BitIncrement` 各 1 ULP）且拒绝负/非有限 margin；向外扩展只会使 `Overlaps` 更宽松，方向一致，不存在 Expand 后丢失原有命中 的语义倒挂。margin==0 或 Empty 原样返回。
- **浮点边界导致的漏命中**：唯一理论入口是坐标已非有限——被构造门禁阻断（§上）；`Overlaps` 对有限值是精确比较，无舍入介入。未发现不正确命中/漏命中路径。

## 9. ViewportQueryRegion 数值与几何审查（任务书 §5.D，重点）

【源码审查】逐链路 + 专项测试【已执行】。逐项对照任务书 14 点：

1. **Width/Height 范围**（:38–41）：finite 且 ≥0；0×0 视口合法（degenerate 但安全，四角坍缩为相机点，inclusive 查询仍返回包含该点的候选——测试 `TryCompute_ZeroSizedViewport_IsSafe` 实证，非错误空候选集）。
2. **CameraX/CameraY 有限性**（:42–43）：非有限即 fail-open；测试覆盖 NaN/±Inf。
3. **Zoom / RenderScaling**（:44–47）：finite 且 > 0；0、负值、NaN、+Inf 全部 fail-open（测试覆盖四个参数组）。
4. **Zoom × RenderScaling**（:50–52）：乘积显式校验 finite 且 > 0——上溢 → +Inf 拒绝；下溢到 0 拒绝；正 subnormal 乘积可通过但随后 ε = 1/乘积 → 巨大值（见第 5 点）。
5. **1 / devicePixelsPerMapUnit**（:55–57）：分子恒 1.0，分母有限正 → 结果不可能为 0（最小值 1/double.MaxValue ≈ 5.56e-309 subnormal > 0）；结果为 +Inf（分母 subnormal）→ `!IsFinite` → fail-open；负值检查冗余但无害。
6. **四角逆变换**（:66–102）：四个角完整变换（(0,0)、(W,0)、(0,H)、(W,H)），`ScreenToWorld` 换算与 `ViewportTransform`（中心 = (W/2,H/2)，zoom = logical px per world unit）逐式核对无误；测试 `TryCompute_CoversExactlyTheFourInverseTransformedCorners` 用手算精确值（12−25−0.5 等）锚定。
7. **逆变换溢出 fail-open**：`ScreenToWorld` 内部除法可溢出至 ±Inf → `EnsureFinite` 抛 `ArgumentOutOfRangeException` → :76–84 捕获 → return false；测试 `FailsOpen_OnCornerTransformOverflow`（camera 1.5e308 × zoom 1e-308）实证。
8. **`FromCorners(...).Expand(...)` false negative**（:104–112）：四角经 Min/Max 聚合必然有序（`FromCorners` 的 inverted 抛出不可达）；`Expand` 仅向外（ULP 级保证）；坐标−margin 溢出为 ±Inf → `BitDecrement/Increment(±Inf)=±Inf` → 内部 `FromCorners` 抛 AOOR → 捕获 → fail-open。向外扩展单调加宽查询域，不产生漏候选。
9. **极值坐标 / 极小 margin / ULP 边界**：margin 相对坐标幅值被舍入吸收时（`MinX − ε` 舍回 `MinX`，即 ε < ½ULP），`BitDecrement` 仍外扩 1 ULP > 2ε；未吸收时外扩 ≥ ε + 1ULP。两种情形外扩均 ≥ ε = 1 device pixel。测试 `TryCompute_HandlesExtremeButFiniteWorldCoordinates`（1e300 坐标 + 1e-290 zoom）实证大坐标路径安全返回。
10. **单一 AA guard**：仅 :55 一处；与 RenderBounds 已含 STYLE-01 marker/stroke footprint（Map-space 单位，§5 文档 7 + `SceneContentItem.GetRenderMargin`）一致，无需第二 guard。
11. **返回 false → 全部候选**：:138–142 —— 正确绑定索引 → `QueryAll`（仍过严格身份校验）；索引缺失/不匹配 → `GetEligibleEntries(snapshot)`。两条路径均返回当前 Snapshot 全部合格候选（测试 `FailsOpen_OnNonFiniteOrInvalidInputs`、`NullIndex_FailsOpen…`、`MismatchedIndex_FailsOpen…` 各自实证 unsafe-frame 分支）。
12. **异常类型逃逸**：整条数值链路（`ViewportTransform` 构造 / `ScreenToWorld` / `SceneBounds.FromCorners` / `Expand`）抛出的异常类型全部为 `ArgumentOutOfRangeException`（逐文件核实，ViewportTransform.cs:33–47/59–67、SceneContentModel.cs:38–45/71–83）；:81/:109 两处 catch 恰好覆盖。`ArgumentException` 路径（inverted corners）如第 8 点证明不可达。`ViewportLogicalPixel` 为纯 struct 无校验。未发现逃出 fail-open 的异常通道。
13. **零尺寸 / 极端缩放 → 错误空候选集**：不存在——0×0 产生点域（包含该点的候选命中）；极端缩放要么安全计算（测试 `TryCompute_IncludesAntialiasGuard…` zoom=10/scaling=3），要么 fail-open 全量。
14. **pan/zoom/resize/DPI 用捕获帧值**：helper 只接受 `in ViewportFrameInput` 并全字段取用 frame（:38–60）；无任何可变 ViewModel 读取；测试直接构造 frame 驱动各变化。

**特别核查（ε = 0 / Infinity / 非正常值的"至少一个 device pixel 保守边距"契约）**：
- ε = 0 **不可达**（第 5 点：1/有限正 ∈ (5.56e-309, +∞)，永不舍为 0；分母 +Inf 已在第 4 点被拒）。
- ε = +Inf（zoom×scaling 为 subnormal）→ :56 显式拒绝 → fail-open。
- ε = 正 subnormal（≈5e-324）：通过校验并参与 Expand。此时如第 9 点证明：外扩 = max(有效 margin, 1 ULP)，且"被吸收 ⇒ ULP > 2ε"保证外扩恒 ≥ ε，即**恒 ≥ 1 device pixel**；viewport 内 devicePixelsPerMapUnit 均匀（无旋转、uniform zoom），device pixel 的 map-space 尺寸处处相同，故四边保守性一致。
- 结论：契约在全部数值情形下成立——不是由注释断言，而是由 IEEE 语义推演 + `TryCompute_ZeroSizedViewport_IsSafe`/`HandlesExtremeButFiniteWorldCoordinates`/`IncludesItemsJustInsideEdge_ThanksToAntialiasGuard`（50.4 > 50 视口边缘、依赖 ε 命中——该测试若去掉 guard 必失败，构成 guard 的真实 pin）三组测试实证。

## 10. Fail-Open 与 Snapshot 身份边界审查（任务书 §5.E）

【源码审查】（`SelectVisibleCandidates` 三路分发逐行核对）+ 测试【已执行】。逐项：

| 场景 | 行为 | 证据 |
|---|---|---|
| frame Snapshot 为 null | 返回空集合（无可服务内容） | :132–134；测试 `NullSnapshot_ReturnsEmpty`（index 有/无两种） |
| index 为 null | `GetEligibleEntries(当前 Snapshot)` | :145–147；测试 `NullIndex_FailsOpenToCurrentSnapshotCandidates`（测试侧独立列举 2 候选 + 逐个 ReferenceEquals） |
| index 与当前 Snapshot 完全相同（引用+身份） | 正常索引查询；区域不可安全推导 → `QueryAll` | :136–142；全部正常路径测试 |
| index 与当前 Snapshot 不同对象、ContentIdentity 相同 | 走 fallback，**完全不触碰索引条目** | :136 条件为 `ReferenceEquals`（ReferenceEquals false 即短路）；测试 `SameScidDifferentSnapshotInstance_FailsOpen…`（Assert.Same 当前 item / NotSame 旧 item） |
| index 与当前 Snapshot 不同对象且 ContentIdentity 不同 | 同上 fallback | 测试 `MismatchedIndex_FailsOpenToCurrentSnapshotCandidates`（含 unsafe-frame 情形） |
| 正常索引查询 | `index.Query`（ValidateBinding 全程在位） | :139 |
| 视口区域计算失败 | 正确绑定 → `QueryAll`；否则 fallback | :138–142；测试 unsafeFrame 分支 ×3 |
| 当前 Snapshot 含不合格层/内容 | fallback 与索引同一资格规则过滤 | 测试 `FailOpen_ExcludesIneligibleContent`（MapGeometry 内 BlankBackgroundItem + Background 层正式内容双排除） |
| fallback 集合 = 当前 Snapshot 真实资格集合 | 共享 `BuildEligibleEntries` 单一实现 + F-1 十测试独立锚定 | §11 |
| fallback 返回旧 Snapshot 对象 | 结构性不可能：`BuildEligibleEntries(snapshot)` 只遍历参数自身 Layers | 测试 Assert.Same/NotSame 正反面 ×3 处 |
| fallback 绕过 `Query`/`QueryAll` 严格身份检查 | 不存在：fallback 不调用任何索引实例方法；`ValidateBinding` 本 FIX 零改动（diff 核对 6a607e3 中 Query/QueryAll/ValidateBinding 未触碰） | 源码 diff + `Query_RejectsDifferentSnapshotReference…` 等测试仍在位 |

**路径隔离核实**：正常查询（`Query`）、数值 fail-open（`QueryAll`）、索引缺失 fail-open（`GetEligibleEntries`）是三条独立代码路径，入口条件互斥（`ReferenceEquals` 决定前两条 vs 第三条；`TryComputeVisibleMapBounds` 决定前两条之间），没有任何"合并成宽松身份判断"的路径。`GetEligibleEntries` 无身份校验是语义要求（服务对象就是"传入的当前 Snapshot"），不构成校验弱化。

## 11. 测试质量与 F-1 十项测试审查（任务书 §5.F）

### 11.1 测试清单与计数（实际统计【已执行：`grep -c '\[Fact\]'` + 运行发现】）

| 文件 | bdc8773（G2 交付） | 6a607e3（FIX-01） | 66f5e191（最终） |
|---|---|---|---|
| SceneBoundsOverlapsTests（Presentation） | 6 | 6 | 6 |
| SnapshotSpatialIndexTests（Presentation） | **15**（Taskbook 称 13） | 15 | 15 |
| SnapshotSpatialIndexDiagnosticsTests（Presentation） | 1 | 1 | 1 |
| SnapshotSpatialIndexEligibleEntriesTests（Presentation） | — | — | **10（F-1 新增）** |
| ViewportQueryRegionTests（Desktop） | 13 | 17（+4 FIX-01 回归） | 17 |
| **G2 相关合计** | 35 | 39 | **49** |

Taskbook "33 new tests / SnapshotSpatialIndexTests (13)" 与实际 35/15 不符（少数了 2 个）→ **P3-2** 文档偏差，测试只多不少、全部通过，无正确性影响。

### 11.2 逐项质量判断【源码审查】

- **oracle 独立性**：`SnapshotSpatialIndexTests.OracleQuery` 与 `EligibleEntriesTests.OracleEligibleItemIds` 均为测试侧独立实现——直接扫层结构、内联 overlap 数学（不调 `SceneBounds.Overlaps`）、`StringComparer.Ordinal` 排序，全文核实无任何生产 `BuildEligibleEntries`/`Query` 调用；Desktop 侧 `FailOpen_MaintainsItemIdOrdinalOrder` 同样测试侧 `OrderBy`。**未发现任何测试用生产逻辑构造预期。**
- **oracle 共谬风险**：oracle 与实现必然重述资格规则（oracle 等价测试的固有属性），受三重控制锚定：每条规则有具体夹具的独立断言（`Assert.Single`/精确 ItemId/精确 RenderBounds 数值 1.40/0.275/0.175/±50.5 等）、FIX-01 混合夹具测试附硬编码精确期望 `[point, polygon]` 兜底、Desktop 侧引用身份断言与规则正交。**单靠 oracle 共谬无法造成假通过。**
- **随机测试**：seed 固定（oracle 20261206；诊断 Seed 20261206 及 +count/+7 派生），完全可复现；150 items（point/line/polygon 轮转）× 120 queries（含每 17 个一次 Empty、每 13 个一次全域）。
- **候选集合 + 顺序 + 引用身份**：oracle 等价用顺序敏感 `Assert.Equal(List)`；排序测试三方一致；引用身份用 `Assert.Same`/`Assert.NotSame`/`Assert.All + ReferenceEquals`（FIX-01 三处 + F-1 第 8 项）。
- **MapGeometry 层内非正式对象 / Empty RenderBounds 非假阳性**：`BlankBackgroundItem` 明确放入 **MapGeometry 层**（Desktop `FailOpen_ExcludesIneligibleContent`、F-1 第 5/10 项）——排除只能由类型分支产生；Empty RenderBounds 反射注入同样置于 MapGeometry 层，且注入后 `Assert.True(item.RenderBounds.IsEmpty)` 自检保证 `IsEmpty` 分支真实触发。Background 层正式内容项反向覆盖层过滤。**均非因其他条件先行排除的假阳性。**
- **反射注入 Empty RenderBounds 的正当性**：源码证实公开构造不可达空 RenderBounds（`SceneContentItem` 构造拒 Empty GeometryBounds，`Expand` 保持非空）；该资格分支是防御分支，反射是唯一测试手段；`<RenderBounds>k__BackingField` 为 Roslyn 稳定命名 + 双重自检保证约定漂移时响亮失败；不修改生产实现。
- **实际几何类型覆盖**：Point（含 1e-9 微半径与 STYLE-01 1.25 半径两种）、Line（含 10000 单位长线）、Polygon（含 1400×1900 大面）RenderBounds 精确值断言 + oracle 混合夹具。
- **视口四角 / AA guard / DPI / pan/zoom/resize / 极值 / fail-open**：§9 表中逐项列出，全部有对应测试；`IncludesItemsJustInsideEdge` 是 AA guard 的功能性 pin。
- **诊断测试无时间阈值**：`Diagnostics_ScaleMatrix` 无任何 timing 断言，仅 `ITestOutputHelper` 输出 + 可选环境变量落盘。
- **发现的测试缺口**：无阻断性缺口。两个说明性边界（width=0+height>0 部分零尺寸；跨层重复 ItemId）前者被 0×0 测试与 inclusive 语义覆盖推演覆盖、后者被装配器不变量阻断（§7），均不构成关键契约缺口。

### 11.3 F-1 十项测试（PR #120 `51993ced`）逐项复审【源码审查 + 已执行】

本审查对 `SnapshotSpatialIndexEligibleEntriesTests.cs` 全文独立重读，并与生产 `BuildEligibleEntries` 逐行对照，10/10 独立判定 PASS：

1. SCID/1 空白 → 空集合（真实装配器 + schema 版本断言锚定）✅
2. 空 SCID/2 → 空集合（真实 `AssembleContent` + schema 版本断言）✅
3. 正式内容三字段值断言（预期由 item 自身字段推导）✅
4. 非 MapGeometry 层排除（Background + 自定义层 + 引用反证）✅
5. MapGeometry 层内 presentation-only 排除（真实触发 `is not SceneContentItem`）✅
6. 反射注入 Empty RenderBounds 排除（必要/响亮失败/不触生产实现）✅
7. ordinal 排序独立于插入顺序（测试侧排序 + 重建复验；夹具插入序 ≠ ordinal 序，具备捕获能力）✅
8. Entry.Item 引用传入 Snapshot 自身对象（NotSame 证明可区分 + Same/NotSame 正反 + Assert.All 全量引用核验）✅
9. null → ArgumentNullException（对应生产 ThrowIfNull）✅
10. 混合夹具 × 测试侧 oracle + 硬编码精确期望兜底 ✅

`-list tests` 实际发现恰好 10 个 EligibleEntries 测试；`-class` 定向执行 Debug 10/10、Release 10/10，XML 报告逐测试 `result="Pass"`（§13）。

## 12. 性能诊断复核（任务书 §5.G）【已执行：独立复现】

在 fresh-clone Release 配置独立运行 `Diagnostics_ScaleMatrix`（`G2_DIAGNOSTICS_OUTPUT` 落盘采集；固定 seed，可复现）：

| 夹具 | build (ms) | 平均查询 (ms) | 平均候选 | 分配/查询 (B) |
|---|---:|---:|---:|---:|
| uniform/1k | 0.90 | 0.019 | 0.7 | 108 |
| clustered/1k | 0.23 | 0.013 | 0.1 | 73 |
| long-extent/1k | 0.21 | 0.013 | 0.9 | 111 |
| uniform/10k | 12.15 | 0.039 | 2.3 | 132 |
| clustered/10k | 2.49 | 0.039 | 1.1 | 100 |
| long-extent/10k | 2.46 | 0.040 | 3.7 | 159 |
| uniform/100k | 59.32 | 0.353 | 15.7 | 472 |
| clustered/100k | 34.72 | 0.354 | 16.8 | 502 |
| long-extent/100k | 63.18 | 0.357 | 30.4 | 853 |
| dense-mixed/100k | 33.00 | 0.300 | 229.1 | 4732 |
| dense-mixed/10k | 2.09 | 0.024 | 22.3 | 619 |

- **内存可复现性**：100k 索引分配 10,897,704 B ≈ 109 B/entry ≈ 10.9 MB——与 Taskbook 记录（~105 B/entry，~10.9 MB @100k）一致【已执行】。
- **时延数值差异**：本环境（Ryzen 9 9950X，Release）100k 查询 0.30–0.36 ms，低于 Taskbook 报告的 4.3–13.7 ms；build 33–63 ms 亦低于报告 100–256 ms。差异方向与幅度符合"开发者硬件差异/实现者环境负载或配置"的解释；诊断契约明确不以数值为阈值，方向性结论（O(n) 线性、100k 时单查询可感知）不受影响。100k 全域扫描的 worst case 在较慢环境接近 16 ms 帧预算的谨慎判断**保留为有效的 G5 前瞻性提示**。
- **方法论合理性**：Stopwatch 每查询独立计时取 200 次均值；矩形构造在计时窗口外；分配用 `GC.GetAllocatedBytesForCurrentThread` 差分；分布覆盖 uniform / clustered-dense / long-extent + 生产 Point/Line/Polygon 类型密集夹具（样式值与 STYLE-01 契约值逐一核对一致：231,184,91,255/1.25、86,140,175,255/0.55、213,222,208,255+122,135,116,255/0.35）。无 warmup/JIT 预热属于诊断性弱点，不影响方向性结论。
- **算法选择**：线性扫描保留正确——本审查的独立数据不构成推翻"线性保留"决定的性能风险证据；任何替代结构（BVH/Sorted-X/R-tree）按授权须另立任务另行审查，本审查不作变更建议。

## 13. Debug / Release 完整测试结果（任务书 §6）【已执行】

命令：`dotnet restore WorldView.sln` → `dotnet build WorldView.sln -c Debug|Release` → `dotnet test WorldView.sln -c Debug|Release --no-build`（solution 级 MTP 在本环境正常）。另按任务书 §6.7 用 `dotnet exec` 直调 Presentation DLL 独立核验（`-list tests` / `-class` / `-xml`）。

| 项目 | Debug @ 66f5e191 | Release @ 66f5e191 |
|---|---|---|
| Domain | 784/784 ✅ | 784/784 ✅ |
| Infrastructure | 422/422 ✅（0 失败） | 422/422 ✅（0 失败） |
| Application | 200/200 ✅（0 失败） | 200/200 ✅（0 失败） |
| Presentation | 209/209 ✅（199+10 新增） | 209/209 ✅ |
| Desktop | 231/231 ✅ | 227/227 ✅ |
| **合计** | **1846/1846，0 失败** | **1842/1842，0 失败** |

- Debug/Release Desktop 差异（231 vs 227）为条件编译既有差异，与交付记录及两份前置审查一致，非 G2 引入。
- 实现者环境报告的 16 个 `FieldPackageValidationException` 失败（Infra 6 + App 10）在本环境**第 4 次独立零复现**（两配置），再次印证 F-2 的"实现者报告环境特有"表征。
- **10 个 EligibleEntries 测试显式核验**：`-list tests` 恰好 10 个；`-class` Debug **10/10**（Errors 0, Failed 0, 0.118s）、Release **10/10**（0.119s）；XML 报告（debug/release 各一份）逐测试名 + 10 × `result="Pass"`。
- 构建：Debug 0 错误（首建 1011 警告，增量构建可见的 CS0618 全部来自 `MapSceneRenderer.cs` 等 G2 未触碰的既有文件；grep 确认三个 G2 生产文件零警告）；Release 0 错误。CI 在精确 HEAD 双配置成功（§14）佐证警告为基线行为。
- 测试日志与 XML 结果保存于审查环境 `C:\review-tmp\pra03-g2-review-01\test-logs\`（`eligible-entries-debug.xml`、`eligible-entries-release.xml`、`g2-diagnostics.txt`）。

## 14. CI 与本地结果的 SHA 对应关系【已执行：gh CLI 查询】

| CI Run | head SHA（精确核验） | 事件 | 结果 |
|---|---|---|---|
| 47672202694 | `6a607e3e`（FIX-01 实现 HEAD） | pull_request | windows Debug ✓ / Release ✓ |
| **47672992961** | **`85ec6240`（PR #119 精确 HEAD）** | pull_request | windows Debug ✓ / Release ✓ |
| 47718502585 | `51993ced`（PR #120 代码 HEAD） | workflow_dispatch | windows Debug ✓ / Release ✓ |
| **47718924354** | **`66f5e191`（最终审查 HEAD，精确）** | workflow_dispatch | windows Debug ✓ / Release ✓ |

- 全部四 run 的 job 明细逐个核验为 `windows-latest / Debug: success` + `windows-latest / Release: success`；CI 矩阵仅 windows（macOS 按产品决定临时停用，workflow 注释明示）。
- 因此**存在精确 85ec624 与精确 66f5e191 的 CI 证据**（比 plan.md §10.75 记录的 51993ced 更贴近最终 HEAD）；PR #119/#120 当前 `mergeable: MERGEABLE`、均为 Draft/OPEN（2026-12-09 查询）。
- CI 仅作辅助证据；本审查结论以 fresh-clone 本地独立执行（§13）为准。

## 15. P0–P3 Findings

**无 P0 / P1 / P2。** 以下 P3 均为非阻断维护性/文档问题，**不要求在 G2 范围内修改代码**：

| ID | 级别 | 位置 | 描述 | 处置建议 |
|---|---|---|---|---|
| P3-1 | P3 | `SnapshotSpatialIndexEntry` 公开构造函数（SnapshotSpatialIndex.cs:15–21） | public 构造允许构造出 RenderBounds/ContentFingerprint 与 item 自身字段不一致的字面不一致条目。索引行为不受影响（索引只消费自建条目，条目类型无内部不变量可破坏），但这是超出当前需要的公开能力面。 | 无需在 G2 行动；建议 G5 设计索引所有权/安装点时将构造函数或类型本身收紧为 internal，或提供工厂语义。 |
| P3-2 | P3 | Taskbook v0.5 G2 实现记录（"33 new tests / SnapshotSpatialIndexTests (13)"） | 实际计数（`grep -c '[Fact]'` + 运行发现）为 SnapshotSpatialIndexTests 15、G2 新增合计 35；最终 HEAD G2 相关测试合计 49（+FIX-01 4、+F-1 10）。测试只多不少，全部通过，无正确性影响。 | 未来 docs 维护时顺手修正计数；不构成修改 PR #119/#120 的要求。 |
| P3-3 | P3 | plan.md §10.74（base 既有内容，PR #120 未触碰） | 项目标签转写错位："Presentation 416/422"、"Desktop 199/199" 应为 Infrastructure 416/422、Presentation 199/199（Taskbook 权威记录无误，§10.75 已给正确映射）。与前次 follow-up 审查 O-2 相同发现，本审查独立复核确认仍然存在。 | 可选的未来 docs 清理项；不在本次整改范围。 |
| P3-4 | P3（信息性） | Taskbook G2 实现记录诊断数值段 | 诊断时延数值环境间差异显著（本环境 Release 100k 查询 0.30–0.36 ms vs 记录 4.3–13.7 ms；内存一致 ~109 B/entry）。诊断契约无阈值，方向性结论不受影响；"100k 可逼近 16 ms 帧预算"作为 G5 前瞻提示保留。 | 建议 G5 做性能决策时在固定参考环境重采诊断基线；无需现在行动。 |

## 16. Out-of-Scope 检查（任务书 §5.H）【已执行：9 commit 逐一 `git show --stat` + 最终 diff】

相对 base `57736812` 的全部变更 = §4 的 11 文件清单。确认：

- **生产 Renderer、`MapViewportBinding`、Publisher/Coordinator 零改动** ✅（不在 diff 中；全仓 grep 确认索引唯一生产消费入口是 ViewportQueryRegion）
- **无 G3 Hit Testing / G4 Snap / G5 Renderer integration** ✅（无 hit/snap/cull 集成代码；无 Renderer 触碰）
- **无数据库/Schema/Migration/持久化/项目格式变更** ✅（无 Infrastructure/持久化文件在 diff 中）
- **无新项目、NuGet 包或额外基础设施** ✅（无 csproj/sln/props/targets/CI 配置改动；F-1 测试归入既有 Presentation.Tests，仅用 BCL System.Reflection 与既有 TestSupport）
- **PR #120 只含批准范围内的测试与文档 follow-up** ✅（51993ced = 1 新测试文件 + Taskbook 5 行；66f5e191 = plan.md 14 行）
- **所有 commit 逐一检查**，不只看最终文件列表 ✅（§4 表）

## 17. Independence Disclosure

- 本审查自 GitHub 全新 clone（`C:\review-tmp\pra03-g2-review-01\worldview`），checkout 精确 SHA `66f5e191`（detached），与实现者工作目录（`C:\projects\world-view`）及其 bin/obj/测试结果/构建缓存完全隔离；全程零实现/测试文件改动。
- 两份前置审查报告从其 review 分支读取，仅用于任务书要求的背景阅读与数字核对；本报告全部技术判断（契约符合性、三个生产文件逐行审查、数值安全推演、49 个测试质量审查、CI SHA 核验）均为本次独立完成，未沿用前置报告结论作为证据。
- **透明披露**：G2-FIX-01 审查、PR #120 follow-up 复审与本 G2 整体审查由同一评审职能的先后会话执行（同一 AI 评审角色）；本报告的全部执行结果与结论为本次 fresh-clone 独立再生成。
- 全部构建/测试/诊断在本审查环境独立执行，未以 CI 结论或交付文档陈述替代本地验证；CI 仅作辅助证据且逐 run 核验了精确 head SHA。
- 本审查未修改 PR #119/#120 的任何实现或测试文件；未合并任何 PR；未修改 master；未更新 plan.md 的 G2 验收状态；未启动 G3/G4/G5。

## 18. 最终 Verdict

## **APPROVED**

- **G2 整体（PR #119 主体 + PR #120 follow-up，最终 HEAD `66f5e191`）满足设计契约、实现正确性、测试充分性、数值安全性与范围约束**：
  - §6 契约符合性 17/17 PASS；§7–§10 源码审查未发现任何候选遗漏、身份错误、数值不安全或校验弱化路径；§9 特别核查（AA guard 极端数值）经 IEEE 语义推演 + 三组测试实证契约成立；
  - §11 测试质量 49 个测试逐一审查，oracle 独立、seed 固定、分支真实触发、引用身份证明完整；F-1 十项 10/10 PASS 且经显式执行核验；
  - §13 fresh-clone 独立执行 Debug **1846/1846**、Release **1842/1842** 全绿，0 失败；16 个环境特有失败第 4 次零复现；
  - §16 范围零越界；§14 存在精确 85ec624 与精确 66f5e191 的 CI 双 job 成功证据。
- 4 项 P3 均为信息性/文档性，不阻断 G2 提交产品负责人验收。

**门禁状态（本审查不改变任何门禁）**：本 Verdict 仅支持将 G2 提交产品负责人做 G2 整体验收。PR #119 / PR #120 的合并、G2 状态在 plan.md 中的更新、G3–G5 的任何授权均需后续明确决定，本审查未做且不授权。**本任务到报告交付为止，不推进下一阶段。**

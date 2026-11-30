# WP-DESIGN-EXTENT-R1-EMPTY-MAP-READOPTION-CLOSURE — 交付报告

**状态：READY FOR INDEPENDENT REVIEW**

（本报告不自行宣布 P1-1 已通过独立复审；关闭确认权在独立复审。）

## 1. 工作包编号及目标

- 工作包：`WP-DESIGN-EXTENT-R1-EMPTY-MAP-READOPTION-CLOSURE`
- 目标：修复独立复审报告 `docs/map-engine/WP-DESIGN-EXTENT-DECISIONS-01-R1-REVIEW.md` 的 **P1-1**（空 Map 首次采用 Profile 后，在尚无坐标承载内容时无法再次采用新 Profile）。按产品负责人裁决执行**方案 B**：允许没有坐标承载内容的 Map 通过显式重采用替换当前 Spatial Reference Definition；每次采用在同一数据库事务中创建新的 immutable Map-specific Definition 并更新 Map Binding；已有坐标承载内容后禁止直接替换（必须走未来独立设计的坐标转换流程）。

## 2. 基线 HEAD

`d9698543520fdef214b8749a1044deb67bc9fa43`（`design/extent-scene-contracts`，与 fetch 后的 `origin/design/extent-scene-contracts` tip 一致；执行前已核对，未发生分支移动）。

复审对象 HEAD：`2641264c6969c8a651e88fe1e6e547147dd68f4c`。复审基线（master）：`be78741f29e7c46ddca1fdc1a19d4ea7b47bb08b`。

## 3. 最终 HEAD

- 代码与契约文档提交：`7058005d7d535e7a9a08f589f7a2ef959c5c8f8d`
- 分支：`fix/extent-empty-map-readoption`（基于 `d969854` 建立独立工作分支）；本交付报告是分支末提交（报告自身不含自身 SHA）。
- master 未动；未创建/合并任何 PR；`plan.md` 零改动（§10 #10 保持 PENDING）。

## 4. 修改文件列表及修改理由

| 文件 | 修改 | 理由 |
|---|---|---|
| `WorldView/src/WorldView.Domain/Maps/SpatialReferenceServices.cs` | 新增 `SpatialReferenceAdoptionPlan` 记录与 `MapSpatialReferenceService.AdoptDefinition`；改写类级 XML 文档（BindInitial=初始配置路径、AdoptDefinition=空 Map 采用/重采用唯一路径） | 任务书 §5.1：设计明确表达"空 Map 重采用"的 Domain 操作；候选定义在 Domain 层规范化并计算指纹（`SpatialReferenceRules.Create`），不接受调用方自带指纹 |
| `WorldView/src/WorldView.Domain/Maps/SpatialReferenceDefinition.cs` | `SpatialReferenceRules` 新增 `ValidateCoordinateFrameEquivalence` | 任务书 §4：重采用只允许改变 Profile 相关信息；坐标框架等价必须在 Domain 规则层 fail-closed 判定 |
| `WorldView/src/WorldView.Domain/Persistence/ICoreDomainDatabase.cs` | 新增端口方法 `AdoptMapSpatialReference(SpatialReferenceAdoptionPlan)`；改写 `BindMapSpatialReference` 注释 | 任务书 §5.1：端口层明确原子采用操作；BindInitial 语义不变但注释明确其不可替换非默认绑定、采用必须走新操作 |
| `WorldView/src/WorldView.Infrastructure/Persistence/CoreDomain/SqliteCoreDomainDatabase.SpatialReferences.cs` | 实现 `AdoptMapSpatialReference`（§6 详述）；抽出 `CreateSpatialReferenceEntity` 供 Insert/Adopt 复用 | 任务书 §5.2：SQLite 实现七个步骤同一事务；实体字段映射抽取避免两处漂移 |
| `WorldView/tests/WorldView.Domain.Tests/TestDoubles/FakeCoreDomainDatabase.cs` | 新增 `InitialStateRevisionAssets` 内存镜像列表；实现 Fake 版 `AdoptMapSpatialReference` | Domain 单元测试需可在内存中镜像真实持久化的三段内容判定谓词（含 revision 几何证据行） |
| `WorldView/tests/WorldView.Domain.Tests/Maps/MapSpatialReferenceAdoptionTests.cs`（新） | 21 个 Domain 测试 | 任务书 §6.1 八个场景 + 框架等价九字段 Theory + 篡改指纹/跨 Project/未绑定 Map 守卫 |
| `WorldView/tests/WorldView.Infrastructure.Tests/Persistence/CoreDomain/MapSpatialReferenceAdoptionPersistenceTests.cs`（新） | 9 个真实 SQLite 集成测试 | 任务书 §6.2 十个场景（触发器注入真实失败）+ BindInitial 既有内容分支证据（R1 P2-6 缺口） |
| `docs/architecture/core-domain/map-spatial-reference-ownership-contract-v1.md` | 头部修订注记；§3 规则 6；§7 重写为 Binding 生命周期（六条）；§8 验收测试；§9 实施顺序 item 2 修订 + item 7 新增 | 任务书 §7：所有权契约至少修订 §7 Binding 生命周期、原 one-time/no-rebind 规则、空 Map 重采用规则、有内容 fail-closed 规则、事务原子性 |
| `docs/map-engine/DESIGN-EXTENT-contract-v0.1.md` | r8 → r9：头部、§3 依赖行、§5.7 规则 2/4（含撤回 "creates/reuses" 措辞）、§9 N4 行与交叉引用、§10 D2、§15 item 7、§16.4/§16.5（状态刷新 + 4 条新 open items）、§20.3（验证答案 4、选项表、依赖影响、生命周期规则 1/2/4/5、测试要求）、新增 §21 修订历史 | 任务书 §7 + R1 复审 §6 最小修订清单（改写规则 1/4、§15 item 7、依赖影响清单含所有权契约 §7 处置、补测试要求、递增修订标签、§16 修订历史条目、交叉引用同步、新待定项登记） |

未混入任何无关文件；`.workbuddy/`、`crash-stderr.log`、`desktop-run-stderr.log`、`DESIGN-EXTENT-DECISIONS-01-DELIVERY.md` 四个既有未跟踪文件（用户工作/日志）原样保留、未提交。

## 5. Domain API 变化

**新增（唯一的新写路径）：**

```csharp
// 端口（WorldView.Domain.Persistence.ICoreDomainDatabase）
MapRecord AdoptMapSpatialReference(SpatialReferenceAdoptionPlan plan);

// 计划记录（WorldView.Domain.Maps）
public sealed record SpatialReferenceAdoptionPlan
{
    Guid ProjectId; Guid MapId;
    SpatialReferenceDefinitionRecord CandidateDefinition; // Domain 已规范化+指纹
    long NowUtcMs;
}

// Domain 服务（WorldView.Domain.Maps.MapSpatialReferenceService）
static MapRecord AdoptDefinition(ICoreDomainDatabase database, Guid projectId,
    Guid mapId, SpatialReferenceDefinitionRecord candidateDefinition, long nowUtcMs);
// 内部：SpatialReferenceRules.Create 规范化并计算指纹 → 跨 Project 守卫 → 端口。
```

**Domain 规则新增：** `SpatialReferenceRules.ValidateCoordinateFrameEquivalence(current, candidate)`（§8 详述）。

**行为不变的既有 API：** `BindMapSpatialReference` / `MapSpatialReferenceService.BindInitial` 保持原实现（未绑定 Map 绑定已注册定义；或当前绑定为内置默认且无内容时替换）。仅注释更新：明确其是 FOUNDATION-01A 初始配置路径、不能替换非默认绑定、Profile 采用必须走 `AdoptDefinition`。无旧实现兼容负担（两者在生产代码中零调用方；仅测试使用，且行为未变）。

**设计约束落实：** 无无条件 Rebind（替换非默认绑定的能力只存在于 `AdoptMapSpatialReference`，且前置校验全部在事务内重读，调用方无法绕过空 Map 检查）；不允许"先独立插入 Definition 再单独更新 Binding"（采用操作是唯一组合路径）；不允许修改旧 Definition（定义仍只有 Insert/Find，无 UPDATE/DELETE）。

## 6. SQLite 事务边界说明

`AdoptMapSpatialReference` 的全部工作位于**一个** EF Core 事务（`db.Database.BeginTransaction()`），事务整体处于 `SqliteConnectionAccess` 统一连接协调器临界区内（CD-01-F1 模型，单机串行；无分布式锁）：

1. 读取目标 Map（不存在/跨 Project → `CoreDomainConflictException`）。
2. 校验候选同 Project、Map 当前绑定非空（未绑定 → 冲突，初始配置须走 `BindMapSpatialReference`）、候选身份未被占用（重复身份 → 冲突）。
3. 重读当前绑定定义并 `SpatialReferenceRules.Validate`（行损坏 → `CoreDomainDataException`，fail-closed）；`ValidateCoordinateFrameEquivalence(current, candidate)` 不等价 → 冲突。
4. 坐标承载内容检查（§7 谓词）→ 有内容 → 冲突。
5. 插入候选定义行（`CreateSpatialReferenceEntity`；候选在进入事务前已过 `SpatialReferenceRules.Validate` 指纹校验）。
6. `SaveChanges()`（定义行先落库——`core_map.spatial_reference_id` 的同 Project FK 在 `PRAGMA foreign_keys=ON` 下要求被引用行先存在；两次 `SaveChanges` 显式定序，均未提交）。
7. 更新 `map.SpatialReferenceId` + `UpdatedAtUtcMs`；`SaveChanges()`；`transaction.Commit()`。

任一步骤抛出（前置冲突 / `DbUpdateException`→解包 `SqliteException` / 任何异常）→ `transaction.Rollback()`，整体回滚：**不产生未被引用的孤儿 Definition；原 Binding 与其 Fingerprint 原样保留；失败不消耗候选身份**（测试证明解除注入后同一候选可成功采用）。本包无 schema 变更、无迁移（`core_spatial_reference` 与 `core_map` 的既有结构在同一事务内组合使用）。

## 7. 坐标承载内容判定规则

复用既有权威定义（EXTENT 契约 §20.3 规则 1 / 所有权契约 §7），并在本次修订中将其**逐字落成谓词**，契约、实现（SQLite 与 Fake）、测试使用同一规则：

Map 存在坐标承载内容 ⇔ 任一成立：

1. **Map Objects**：`core_map_object_ref` 存在任一行（任一 Object 注册即算，不论是否携带几何——契约规则 1 "no Map Objects" 的字面语义；本包有意保留，见 §11）。
2. **Initial State Members**：任一 revision 的成员引用坐标承载几何 Asset——持久化证据为 `core_map_initial_state_revision_asset` 行（成员附带的几何 component manifest 的 typed 投影；三种 `geometry_role`（location/centerline/extent）均为 Map Space 坐标）。**历史 Revision 语义（任务书 §3.3 要求明确）**：revision 树不可变、成员行与证据行永久保留、Undo 只是 cursor 移动——因此**已 Undo 的旧 revision 中的几何成员仍阻止重采用**；谓词不按活动 revision 过滤。实现不按"成员行存在"判定（不把任意成员混同坐标承载内容），而按成员实际引用的几何证据行判定；成员行与注册行之间存在 FK 不变量（成员行存在 ⇒ 注册行存在，`UnregisterMapObject` 在有成员引用时拒绝删除注册行），故注册行检查已覆盖全部可达成员状态，几何证据检查是契约语义的直接载体与纵深防御。
3. **Field Datasets**：`core_map_field_dataset` 存在任一行。

**明确不算坐标承载内容**：已声明的 Map Extent（Initial State revision 事实，§20.3 规则 1；实现中 extent 列尚未落地，与现状一致）。

**登记的判定歧义（任务书 §3.3"记录为独立问题，不扩大范围"）**，已写入 EXTENT 契约 §16.5：
- `initial_placement` 成员 payload 是否算坐标承载内容：V1 十二内置类型无一声明 `initial_placement`，不可达；登记待 Registry 侧裁决。
- 纯注册无几何对象（如 settlement）阻止采用：保留实现现状（契约规则 1 字面），是否放宽属产品/契约变更，登记待 profile-adoption 包。
- `geometry_role` 三角色均视为坐标承载：若未来出现无坐标 role 需另行设计。

## 8. 坐标框架等价判定规则

`SpatialReferenceRules.ValidateCoordinateFrameEquivalence`：候选与当前绑定（两侧均先过 `SpatialReferenceRules.Validate`，四段 JSON 已 canonical 化）逐项比较，任一不等即抛 `CoreDomainConflictException`（fail-closed：无法证明等价必须拒绝）：

**必须相等（坐标框架属性，按代码与正式契约 §3 规则 2 的字段为准，非仅比 JSON 字符串或 Definition ID）：**

| 属性 | 字段 | 比较方式 |
|---|---|---|
| Coordinate interpretation | `Kind`（Geographic/Projected/LocalCartesian） | 枚举 |
| Coordinate unit | `CoordinateUnit` | 序等字符串 |
| Axis definitions and ordering | `AxisOrder`（XY/YX） | 枚举 |
| Coordinate dimensionality | `Dimension`（2/3） | 整数 |
| Wrap/discontinuity behavior | `WrapBehavior` | 枚举 |
| Vertical reference identity | `VerticalReferenceId` | 序等字符串（含双 null） |
| Valid domain | `ValidDomainJson` | canonical JSON 序等（= 语义等价） |
| Definition parameters | `DefinitionParametersJson` | 同上 |
| Measurement capabilities | `MeasurementCapabilitiesJson` | 同上 |

**允许不同（正是采用要改变的量及其派生证据）：** `SpatialReferenceId`、`DefinitionVersion`、`PrecisionProfile`（ProfileId/Version/各数值）、`ProvenanceJson`、`CreatedAtUtcMs`。该分区与 R1 复审 P2-2 建议的"仅身份/版本/Profile/Provenance 不同"一致。

三段 JSON 的序等比较建立在 canonical 化之上（`FieldManifestCanonicalizer`）：进入比较前两侧均经 `NormalizeAndValidate`，文本相等即对象语义相等，不依赖 Definition ID 或原始 JSON 文本。

## 9. 新增测试清单

**Domain（`WorldView.Domain.Tests/Maps/MapSpatialReferenceAdoptionTests.cs`，Fake 内存替身，21 个全部通过）：**

| # | 测试 | 对应任务书 §6.1 场景 |
|---|---|---|
| 1 | `Adopt_FromBuiltInDefault_Succeeds` | Built-in Default → V1 成功 |
| 2 | `Adopt_ReadoptionChain_DefaultToV1ToV2ToV3_Succeeds` | V1 → V2、V2 → V3 成功（链式） |
| 3 | `Adopt_WithRegisteredMapObject_Rejected` | 有坐标承载内容时拒绝（对象注册） |
| 4 | `Adopt_WithGeometryMemberInUndoneRevision_StillRejected` | Undo 后旧 revision 几何成员仍拒绝（§3.3 语义） |
| 5 | `Adopt_WithFieldDataset_Rejected` | 有 Field Dataset 拒绝（且首次采用同样拒绝） |
| 6 | `Adopt_CoordinateFrameChange_Rejected`（×9 Theory：unit/kind/axisOrder/dimension/wrap/vertical/validDomain/parameters/capabilities） | 坐标框架变化拒绝（九项框架字段逐一） |
| 7 | `Adopt_ProfileOnlyDifference_IsNotAFrameChange` | 仅 Profile/身份/Provenance/时间不同 → 允许（分区正向证明） |
| 8 | `Adopt_MapA_LeavesMapB_BindingAndDefinitionUnchanged` | Map A 重采用，Map B Binding 与定义不变 |
| 9 | `Adopt_PreviousDefinitions_RemainImmutable` | 重采用后旧 Definition（含指纹）原样保留 |
| 10 | `Adopt_CandidateIdentityConflict_BindingUnchanged` | 新 Definition 创建失败（身份占用）→ 原 Binding 不变 |
| 11 | `Adopt_TamperedCandidateFingerprint_RejectedBeforeAnyWrite` | 篡改指纹候选在端口层被拒、零写入 |
| 12 | `Adopt_CrossProjectCandidate_Rejected` | 跨 Project 候选拒绝 |
| 13 | `Adopt_UnboundMap_Rejected` | 未绑定 Map 拒绝（范围守卫：初始配置不是采用） |

**SQLite 真实集成（`MapSpatialReferenceAdoptionPersistenceTests.cs`，真实 Microsoft.Data.Sqlite + 真实迁移 + 真实适配器，9 个全部通过）：**

| # | 测试 | 对应任务书 §6.2 场景 |
|---|---|---|
| 1 | `FirstAdoption_PersistsDefinitionAndBindingAtomically` | ① 默认定义首次采用（重读确认持久化、旧默认不变） |
| 2 | `RepeatedReadoption_Chain_PersistsAllGenerationsImmutable` | ②③ 已采用再采用 + 多次重采用（V1→V2→V3，前两代逐字节保留） |
| 3 | `Readoption_WithRealMapObjectContent_Rejected_BindingAndDefinitionUnchanged` | ④ 存在坐标内容拒绝（真实 Object 注册链 Reserve→Bind→Insert；先完成首次采用确保拒绝发生在"当前绑定非默认"的重采用分支本身，非目标定义缺失检查） |
| 4 | `BindInitial_WithRealMapObjectContent_Rejected_BindingUnchanged` | R1 P2-6 证据缺口：既有 BindInitial 的"已有内容拒绝"分支在真实适配器上被直接触达（目标定义已播种，拒绝来自内容检查） |
| 5 | `AdoptOnMapA_IsolatesMapB` | ⑤ 不同 Map 之间隔离（B 绑定与默认定义行不变） |
| 6 | `Readoption_FrameMismatch_Rejected_NoOrphanDefinition` | ⑥ 坐标框架不一致拒绝（候选除 unit 外完全等价，拒绝来自框架分支；无孤儿） |
| 7 | `Adoption_DefinitionInsertFailure_RollsBack_BindingUnchanged` | ⑦ Definition 插入失败回滚（测试专用 BEFORE INSERT 触发器 RAISE(ABORT)——真实 SQL 层失败） |
| 8 | `Adoption_BindingUpdateFailure_RollsBack_NoOrphanDefinition` | ⑧⑨⑩ Binding 更新失败回滚（BEFORE UPDATE 触发器）：无孤立 Definition、原 Binding 与 Fingerprint 不变、失败后解除注入同一候选可成功采用 |
| 9 | `Adopt_TamperedFingerprint_RejectedBeforeWrite` | 端口层指纹 fail-closed 在真实库上零写入 |

任务书 §6.2 附加要求"测试必须真正进入目标定义存在、当前 Binding 非默认的重采用分支，不能只因为目标 Definition 不存在而得到拒绝结果"：本操作自身创建候选定义（无"目标定义必须已存在"检查），拒绝测试 #3/#6 的候选均为合法可成功构造（相同构造在测试 #1/#2/#8 成功路径中实际成功），拒绝只可能来自内容/框架分支本身。

## 10. 实际执行的验证命令和结果

执行目录：`WorldView/`（memory 约束：dotnet test 须从 WorldView/ 目录跑；本机 solution 级 `dotnet test` 有既有 MTP NamedPipe 管道故障，按既定惯例对各测试 DLL `dotnet exec` 直调）。

| 命令 | 结果 |
|---|---|
| `dotnet build`（solution，全项目） | 0 error（既有 xUnit1051 警告与本包无关，改动前即存在） |
| `dotnet exec tests/WorldView.Domain.Tests/bin/Debug/net11.0/WorldView.Domain.Tests.dll` | **410/410 通过**（含新增 21 个） |
| `dotnet exec tests/WorldView.Infrastructure.Tests/bin/Debug/net11.0/WorldView.Infrastructure.Tests.dll` | **415/415 通过**（含新增 9 个；耗时 44.6s） |
| `dotnet exec tests/WorldView.Application.Tests/bin/Debug/net11.0/WorldView.Application.Tests.dll` | **190/190 通过** |
| `dotnet exec tests/WorldView.Presentation.Tests/bin/Debug/net11.0/WorldView.Presentation.Tests.dll` | **111/111 通过** |
| `dotnet exec tests/WorldView.Desktop.Tests/bin/Debug/net11.0/WorldView.Desktop.Tests.dll` | **182/182 通过** |
| 合计 | **1308/1308，0 失败**（基线 1279 + 新增 29；五测试工程 Debug 配置，Windows x64） |

未执行：CI 四平台流水线（本工作包按门禁 §11 以独立分支交付，不建 PR；按项目既有惯例可经临时 CI PR 验证 macOS）。

## 11. 未解决问题及风险

已全部登记进 EXTENT 契约 §16.5（r9 新增四条）：

1. **`BindInitial` 初始配置路径无框架检查（R1 P2-2 残留）**：原子采用操作强制框架等价，但 `BindInitial`（未绑定 Map / 内置默认替换）保留 FOUNDATION-01A 既有行为（接受任意已注册定义）。属初始配置路径契约，超出 P1-1 范围；生产代码零调用方。
2. **纯注册无几何对象阻止采用**：本包有意保留契约规则 1 字面语义；放宽属契约变更，交 profile-adoption 包携产品证据裁决。
3. **`initial_placement` payload 潜在坐标承载性**：V1 不可达（无内置类型声明）；待 Registry 侧裁决。
4. **"已声明、有效 Extent"前置未实现**（R1 P2-3 第二条，r8 既有）：Extent 持久化与操作属 EXTENT 契约独立实施包（§15 item 6），采用操作当前无法校验不存在的 Extent；落地后由 profile-adoption 包与内容检查同事务补齐。
5. **R1 P2-4（provenance 持久化形状/fingerprint 具体化）不受本包影响**：候选 `ProvenanceJson` 仅为直通字段；具体形状与指纹边界仍归 profile-adoption 包设计（`SpatialReferenceDefinitionRecord.ProvenanceJson`+`ComputeFingerprint` 是现成无 schema 变更位置，复审已点名）。
6. **风险**：真库上外部写锁冲突的既有表现（R1 复审附录：约 30 秒超时）同样适用于本操作的临界区；无新增缓解（协调器串行模型不变）。macOS 未验证（本机 Windows；无 CI）。

## 12. R1 P1-1 对照表

| R1 P1-1 要点（复审 §3 五处证据 + 后果） | 本包处置 |
|---|---|
| 证据 1：实现第 102 行 `ValidateDefaultLocalCartesian` 使二次采用永远拒绝 | 新增 `AdoptMapSpatialReference` 不含默认帧校验；重采用分支可达并有成功测试（默认→V1→V2→V3，Domain 21 + SQLite 9） |
| 证据 2：所有权契约 §7:110 "one-time / no-rebind" | §7 重写为六条 Binding 生命周期；头部/§3 规则 6/§8/§9 同步 |
| 证据 3：端口注释"不提供原位替换路径"、服务文档"A later change is not exposed here" | `ICoreDomainDatabase` 与 `MapSpatialReferenceService` XML 文档改写：Adopt=空 Map 采用/重采用唯一路径；BindInitial=初始配置 |
| 证据 4：上一轮交付自查"BindInitial 一次性绑定" | 不再依赖该路径；契约 §20.3/§5.7/§15/§10 D2/§3 依赖行的 BindInitial 措辞全部撤回并注明 r9 |
| 证据 5：契约 §3 "binding is one-time"、§10 D2 "one-time binding replacement rule" 自相矛盾 | §3 依赖行与 §10 D2 均改写为原子采用操作 + 撤回旧措辞；矛盾消除 |
| 后果：声明 Extent → 采用 → 选错参数 → 锁死 | 空 Map 重采用开放（V1→V2→V3 测试覆盖）；§20.3 测试要求补"Readoption chain / Readoption rejection"两条 |
| 复审 §6 最小修订 1：改写规则 1/4、§15 item 7、依赖影响清单（含所有权契约 §7 处置）、补测试要求 | 全部完成（§20.3 规则 1/2/4/5 重写、§15 item 7 重写、依赖影响 bullet 改写并记录所有权契约处置、测试要求补两条） |
| 复审 §6 最小修订 2："creates/reuses" 语义唯一化 | §5.7 规则 4 改为 "creates only"，并说明撤回理由（跨 Map 复用与规则 3 单一 source 矛盾） |
| 复审 §6 最小修订 3：修订标签递增 + §16 历史条目 + §9/§16.4 交叉引用 + 新待定项登记 | 标签 r9；§21 为修订历史条目（引用本包与 R1 复审报告）；§9 N4 行与交叉引用行更新；§16.5 登记 4 条新 open items |

## 13. R1 P2 项是否受影响

| P2 | 是否受影响 | 说明 |
|---|---|---|
| P2-1（内容前置定义与实现不一致） | **部分受益，不宣称关闭** | 本包把重采用判定谓词逐字落成"契约=实现=测试"同一规则（含成员按几何证据判定、Undo 语义明确）；"任意 Map Object 阻止"的剩余差异保留并在 §16.5 登记 |
| P2-2（首次采用缺框架保持前置） | **采用路径上已闭合** | `AdoptMapSpatialReference` 对默认→V1 与 V1→V2 均强制九项框架等价（Theory 9 例 + 集成 1 例）；`BindInitial` 初始配置路径残留登记 §16.5 |
| P2-3（原子性与已声明 Extent 校验点） | **原子性部分闭合** | 采用路径单事务（触发器注入双失败路径 + 孤儿断言）；"已声明 Extent"校验未实现（Extent 尚未落地，见 §11 第 4 条） |
| P2-4（provenance） | 不受影响 | 本包不改 provenance 形状/指纹组成；仍归 profile-adoption 包 |
| P2-5（可追溯性） | **本包自身合规** | r9 标签递增、§21 历史条目、交叉引用同步、open items 登记；本报告含最终 SHA/验证结果/风险/下包建议（R1 报告曾被指缺的字段） |
| P2-6（已有内容 fail-closed 证据缺口） | **部分受益** | 新增真实 SQLite 测试直接触达 BindInitial 内容拒绝分支（目标定义已播种）+ 采用操作内容分支；DB 级触发器防护仍是既有 separate hardening item |

## 14. 下一工作包建议

1. **独立复审本交付**（确认 P1-1 关闭、r9 契约自洽、原子性与谓词实现符合方案 B 裁决）。
2. 复审通过后按 R1 §7 条件启动 **N2/N3 Fixture Research**（届时才更新 `plan.md` §10 #10 为 In Progress；证据不进生产路径；WP-40-B1 维持冻结）。
3. **Profile-adoption 包**（WP-40-B1 解冻后）继承的事项：provenance 存储形状与指纹边界具体化（P2-4）、"已声明 Extent"校验与内容检查同事务化（P2-3 第二条，依赖 EXTENT 实施包）、§16.5 四条 r9 open items 的裁决。
4. **EXTENT 契约实施包**（§15 item 6）：Extent 四列迁移 + Domain 操作 + 读模型，与 N2/N3 解耦，可先行。

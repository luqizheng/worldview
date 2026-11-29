# WP-00 — 空间编辑能力盘点（Capability Inventory）

| 项 | 值 |
|---|---|
| 仓库 | `github.com/luqizheng/worldview` |
| 基线分支 / HEAD | `master` @ `3fd18150810adbf84a2e856b5fae37569a864c44` |
| 生成时间 | 2026-11-23（UTC 13:12） |
| 审计方式 | 只读代码审查：5 路并行源码盘点 + 全量测试运行 + 主审逐条抽查复核 |
| 配套机读文件 | `docs/map-editor/implementation/wp-00-capability-inventory.json` |
| 业务代码改动 | 无（本报告两份文件为唯一新增） |

**状态分类定义**（ME-08-08 §7 WP-00 口径）：

- `FormalEnabled` — 已有完整正式领域写入、验证和持久化路径。
- `TransientPreview` — 可交互和预览，但不能正式提交。
- `ViewOnly` — 只能读取或显示。
- `Unsupported` — 当前不支持，或缺少必要依赖。

> **全局警示（适用于本报告所有 `FormalEnabled` 条目）**：本 HEAD 的全部正式领域写路径（对象/定义/Initial State/几何发布/Map/Branch/字段修订）**只到 Domain 服务 + SQLite 端口，生产代码中没有任何调用方——仅测试可达**。Application 层生产代码只调用 `FieldDatasetService`（Field Package 导入/导出链）；Desktop UI 没有任何空间编辑入口。`FormalEnabled` 表示"领域能力已正式化"，**不表示"用户可操作"**。

---

## 摘要

- **Core Domain（强）**：封闭式 12 类型 Object Type Registry、对象身份/共享定义（CAS + canonical JSON 指纹）、Building/Cave 四层校验聚合、Map/Branch/History 结构与世系、Initial State 基线、资产完整性（不可伪造 `AssetByteDigest`）、Field Dataset 不可变修订、Field Package 全链（Writer/Reader/Importer/Exporter，fail-closed）——全部 `FormalEnabled`，27 张 core_ 表 + 5 个 EF Core 迁移，700/700 测试通过。
- **Map Engine（零）**：不存在任何空间计算层。无坐标变换、无空间谓词、无测量、无空间查询/索引、无命中测试/吸附、无场景生成/渲染投影、无几何布尔运算（split/merge 被显式类型化拒绝）；未引用任何几何/图形库（NTS/SkiaSharp/Mapsui 等零引用）。全部 14 项 `Unsupported`。
- **Editor（壳）**：仅两个文本窗口（项目创建/打开/最近列表 + 地图摘要/工作区会话列表）。无画布、无指针事件（grep 0 命中）、无工具/选择/Inspector/Undo/Redo/验证面板。除"项目包生命周期"外全部 `Unsupported` 或 `ViewOnly`。
- **ME-08 十三场景**：场景 1-5、8、9、11 在**领域层** `FormalEnabled`（其中 2/3/4/5/8/9/11 为 Building/Cave 聚合内嵌段，整包 CAS 重发布）；场景 10（Vertical Connector）因跨记录校验缺失 `Unsupported`；场景 6（Site）、7（Group）、13（Templates）`Unsupported`；场景 12 线状要素 `FormalEnabled` 但**连接语义** `Unsupported`（Relationship 层完全缺席）。
- **核心边界结论**：本仓库拥有"可持久化、可校验、可携带的世界数据内核 + Field Package 交换链"，但**没有任何一行代码能让用户在屏幕上画出一个多边形、选中一个对象或提交一次空间编辑**。WP-01~WP-03 的全部对象（画布、选择、手势、场景、命中、吸附）与 WP-04 的大部分对象（Application 用例层）都尚不存在。

---

## 1. 基线信息

1. 开始前检查：工作区干净（`git status --porcelain` 空）；审计起点分支为 `feat/field-package-reader-writer`（HEAD `acf55a1`）。
2. 远端同步：`git fetch origin` 后 `origin/master` = `3fd18150810adbf84a2e856b5fae37569a864c44`，**与期望基线完全一致**。
3. 本地 `master` 原落后于远端（`7e176dd`），以快进方式同步（`git fetch origin master:master`，无强推、无 reset），随后 `git checkout master`，工作区保持干净。
4. 审计全程只读；未修改任何业务代码、schema、迁移或测试。唯一新增文件为本报告与配套 JSON。

## 2. 当前架构结构

### 2.1 工程布局（`WorldView/WorldView.sln`，net11.0）

| 工程 | 源文件数 | 职责 | 引用 |
|---|---|---|---|
| `WorldView.Domain` | 39 | 领域记录/规则/服务/校验器/端口（无 IO、无 UI） | 仅 `MackySoft.Json.Canonicalization 0.1.0` |
| `WorldView.Application` | 41 | 用例（Create/OpenProject、VerifyAssetIntegrity）、会话（Project/MapWorkspace）、Field Package 编排、Settings、组合抽象 | → Domain |
| `WorldView.Infrastructure` | 36 | SQLite/EF Core 持久化、内容寻址资产存储、文件 IO、日志、Settings/Recent 实现 | → Application（实现其端口） |
| `WorldView.Desktop` | 6 (.cs) + 3 (.axaml) | Avalonia 12.1.6 壳：组合根 + 两个文本窗口 | → Application、Infrastructure |
| 测试 ×3 | 19 / 12 / 21 | Domain.Tests / Application.Tests / Infrastructure.Tests | 各对应工程 |

依赖方向：`Domain ← Application ← Infrastructure ← Desktop`。Infrastructure 反向引用 Application 是**端口适配**形态（实现 `Application/Abstractions` 端口），组合根在 Desktop `Program.cs:64-122`。

### 2.2 包清单（全仓 PackageReference，审计第 13 项证据）

| 工程 | 包 |
|---|---|
| Domain | MackySoft.Json.Canonicalization 0.1.0（RFC 8785 JCS） |
| Application | Newtonsoft.Json 13.0.4；Corvus.Text.Json 5.8.11（含 Draft 2020-12 schema 求值） |
| Infrastructure | Microsoft.Data.Sqlite 11.0.0；Microsoft.EntityFrameworkCore.Sqlite 11.0.0；Microsoft.EntityFrameworkCore.Design 11.0.0 |
| Desktop | Avalonia 12.1.6（含 Desktop/Themes.Fluent/Fonts.Inter）；AvaloniaUI.DiagnosticsSupport 2.2.3（仅 Debug）；CommunityToolkit.Mvvm 8.4.2；Microsoft.Extensions.DependencyInjection 11.0.0 |
| 测试 ×3 | xunit.v3 4.0.3；Microsoft.NET.Test.Sdk 18.12.0；xunit.runner.visualstudio 4.0.1；coverlet.collector 10.1.1 |

**关键否定性事实**：全仓无 NetTopologySuite / GeoAPI / SkiaSharp / Svg / Mapsui / proj4 / BruTile / SpatiaLite 等任何几何、空间、投影、渲染或瓦片库。Avalonia 仅用于窗口/列表 UI。

### 2.3 持久化层形态

- 5 个 EF Core 迁移（20261122090235 → 20261123090000，全部 forward-only，`Down` 禁用）：初始 18 表（`CoreDomainInitialSql.cs` 16 表原始 DDL + 2 内联表）→ 追加 `core_spatial_reference`（迁移 2）→ Field typed 元数据 3 表 + 28 列（迁移 3）→ `core_field_payload`（迁移 4）→ Settings 4 表（迁移 5）。
- 合计 **27 张 `core_*` 业务表** + `__EFMigrationsHistory` + `wv_bootstrap_metadata`（迁移外）。
- 写事务统一模式：`SqliteConnectionAccess` Monitor 临界区（`Pool=False`、`foreign_keys=ON`、`busy_timeout=5000`）内"事务内重读前置状态 → 写 → Commit，失败整体 Rollback"。不可变性由 9 个 SQLite 触发器（2 scope + 3 field + 4 settings）+ EF 并发令牌（`CurrentFieldRevisionId`）双保险。
- 业务查询无 `FromSqlRaw/ExecuteSqlRaw`（grep 零命中）；原始 SQL 仅存在于迁移 DDL、迁移历史守卫、`PRAGMA quick_check`、bootstrap 元数据表。

### 2.4 设计文档地图（仅意图参考，不构成实现证据）

ME 系列：ME-01（编辑器产品/架构）、ME-02（地形）、ME-03（聚落）、ME-04（建筑/室内）、ME-05（共享几何/空间操作）、ME-06（交互/工具契约）、ME-07（渲染架构）、ME-08（空间操作/领域集成，含 08-06 操作模型、08-07 UX 矩阵、08-08 交接与 WP 定义）。WP-00 本身的 ME-08-08 定义含"添加 fail-closed 测试"项——**本次任务明确只出报告不加测试，该残留项见 §11**。

## 3. Core Domain 能力矩阵

**对"重点回答"的直接回答**：

- **已正式存在的领域实体**（record + 服务 + 持久化 + 测试四件套齐全）：Project、Map、History、Branch、Calendar（结构占位）、SpatialReference（定义+绑定）、ObjectType/Allocator/Reservation、Object、ObjectDefinition、MapObjectRef、MapInitialState/InitialObject、Asset、ObjectDefinitionAssetLink、FieldDataset/FieldRevision（+plane/codec/category）、FieldPayload、Project/MapSettings（revision+current）。
- **仅 descriptor/schema**：Object/Relationship 的 `command_capabilities`（含 `core.relationship.establish/end`，无执行器）、`core_command_asset`（注释预留）、Calendar 语义（type=null、rules="{}"）。
- **拥有完整正式创建、修改和持久化路径的**：Object（Reserve→Bind→Insert 三段 + Definition CAS 编辑 + 几何原子发布）、Map/Branch（创建后**无**修改路径——创建即冻结结构）、Initial State（CAS 全量替换）、Asset（登记/验证/损坏标记/链接）、Field Revision（追加式）、Settings（追加式）。

### 3.1 矩阵（17 项）

| # | 实体/机制 | 状态 | 代码路径（相对 `WorldView/src/`） | 关键符号 | 创建/修改/持久化 | 测试 |
|---|---|---|---|---|---|---|
| 1 | Object Type Registry | **FormalEnabled**（封闭目录） | `Domain/Registry/ObjectTypeRegistry.cs`；`Domain/Objects/BuiltinObjectTypes.cs`；`ObjectTypeSeedingService.cs` | `ObjectTypeRegistry.Load/Require/ValidatePin/ValidateDefinition`；`BuiltinObjectTypes.TypeKeys`（12 键） | 播种于 Project 创建事务；无修改路径（设计意图：运行时封闭）；持久化 `InsertProject`/`FindObjectType*` | `Registry/ObjectTypeRegistryTests.cs`（12 descriptor、pin fail-closed）；`Cd02ObjectPersistenceTests.cs::ProjectCreation_SeedsTwelveTypes_TwelveAllocators` |
| 2 | Relationship/Connection 注册表 | **Unsupported** | 全 src 唯一命中：`Infrastructure/Persistence/CoreDomain/EfCore/CoreDomainInitialSql.cs:300`（注释"留待 Relationship 阶段"） | 无实体、无 `core_relationship` 表 | 无 | connection 校验仅存在于 Building/Cave 聚合 payload 内段（`Cd02AggregateVectorConformanceTests.cs`，含"几何相交不推断连通性"向量） |
| 3 | Command Catalog | **Unsupported**（仅 descriptor 数据） | `Domain/Registry/ObjectTypeRegistry.cs:107,475-482`；`Domain/Geometry/GeometryRules.cs:219-255` | `ObjectTypeDescriptor.CommandCapabilities`（原样 JSON）；`GeometryOperationKind/Rules`（只分类+拒绝，不执行） | 无命令记录/执行/存储 | `GeometryAndAssetRulesTests.cs::OperationPolicy_IdentityPreservation / SplitMerge_ExplicitlyRejected` |
| 4 | Descriptor schemas | **FormalEnabled** | `Domain/Registry/JsonSchemaSubset.cs`；嵌入资源 `p2-09-38/-39 v0.5`（building 22 defs / cave 14 defs） | `JsonSchemaSubset`（有界 Draft 2020-12，不支持关键词 fail-closed，`$defs` 全递归） | 编译期嵌入不可变；校验发生于 Definition 事务内 | `Registry/JsonSchemaSubsetTests.cs`（15 测试）；`Cd02AggregateVectorConformanceTests.cs`（55 向量全执行） |
| 5 | Object identity / Definition | **FormalEnabled** | `Domain/Objects/ObjectRecords.cs`、`CanonicalJson.cs`、`ObjectRules.cs`、`ObjectIdReservationService.cs`、`ObjectCreationService.cs`、`MapInitialStateService.cs:18-79` | `ObjectRecord`（P1）/`ObjectDefinitionRecord`（单行 current，SHA-256）/`ReservationState` 状态机/`ObjectRules.ValidateUsableForMapPresence` | Reserve→Bind→Insert（TX-55 原子）；CAS 编辑；`CanonicalJson.CanonicalizeAndHash` | `ObjectDomainServiceTests.cs`（25）；`Cd02ObjectPersistenceTests.cs`（27：回滚/重试/CHECK/UNIQUE/隔离）；`CanonicalJsonTests.cs` |
| 6 | Geometry roles / components | **FormalEnabled**（校验层；无引擎） | `Domain/Geometry/GeometryAssetEnvelope.cs`、`GeometryRules.cs`（仅 2 文件） | `GeometryComponentManifest`（10 规范字段）；`GeometryRules.ValidateManifest/Collection/Consistency`；`GeometryAssetEnvelope.Validate`（环闭合/有限坐标/curve 白名单）；13 个已声明 role | ⚠️ **两个校验器生产零调用点**（仅 2 个测试文件引用，主审复核）；生产发布走 `BuildingCaveAggregateValidator` | `Geometry/GeometryAndAssetRulesTests.cs`（28）；`GeometryAtomicPublicationTests.cs`（8） |
| 7 | Building / Cave aggregates | **FormalEnabled**（校验器+原子发布，非 DDD 聚合根） | `Domain/Aggregates/BuildingCaveAggregateValidator.cs`（827 行，Domain 最大文件）；`Domain/Objects/MapInitialStateService.cs:86-139` | 四层：schema→跨记录→publication（link 集合 `SetEquals`）→measurement；`PublishDefinitionWithGeometryAssets`（仅 building/cave_system） | Insert 强制空 geometry_components；CAS 禁改组件；原子发布单事务 | `Cd02AggregateVectorConformanceTests.cs`（55 向量）；`GeometryAtomicPublicationTests.cs`；`Cd02MapEditorIntegrationTests.cs::Me04_BuildingAuthoringPath` |
| 8 | Map / Branch / History | **FormalEnabled**（结构层） | `Domain/Maps/MapRecords.cs`、`MapCreation.cs`、`BranchCreation.cs`、`BranchLineage.cs`、`MapBranchServices.cs` | `MapRules.CreateMap`（Map+根 History+Calendar+day-zero 四件单事务）；`BranchService.CreateBranch`（祖先链预检）；`BranchLineageResolver.TryResolve`（环/悬空/跨 Map/深度 1000 拒绝）；闭边界继承 | 创建完整；**创建后无任何修改路径**（Map/Branch 无编辑服务） | `Maps/MapBranchRulesTests.cs`、`BranchLineageTests.cs`（8）；`PersistenceDomainIntegrityTests.cs`（Lineage_* 10） |
| 9 | Initial State | **FormalEnabled** | `Domain/Objects/MapInitialStateService.cs:222-328`；`CanonicalJson.cs:139-172` | `MapInitialStateService.EditInitialState`（CAS 指纹、P3⇒P2、全量替换）；`InitialStateFingerprint.Compute`（`initial-state-fingerprint-v1`，顺序无关） | 每 Map 恰一基线；成员须 active+已注册 | `ObjectDomainServiceTests`（3）；`Cd02ObjectPersistenceTests`（5：FK 拒绝/唯一基线/CAS 指纹确定性/draft 拒绝） |
| 10 | Field Dataset / Revision | **FormalEnabled** | `Domain/Fields/`（9 文件）；`FieldDatasetService.cs` | `PublishRevision`（JCS 强制 + ~200 行 manifest 穷举校验 + owner 上下文 + payload 字节 hash 实测 + CAS）；`FieldDescriptorRegistry`（硬编码 2 条种子：elevation/land_water） | 追加式不可变 revision；current 指针 CAS；**唯一被 Application 生产代码调用的写服务**（`FieldPackageImporter.cs:165` 等 5 处） | `Cd02FieldDatasetPersistenceTests.cs`（~25）；Domain `Fields/` 4 类；Application `FieldPackage*` 7 类 |
| 11 | Asset ownership / integrity | **FormalEnabled** | `Domain/Assets/`（4 文件）；`Infrastructure/Assets/FileAssetStore.cs` | `AssetService.RegisterAsset`（内容寻址幂等）/`LinkDefinitionAsset`（Verified-only 引用）；`AssetByteDigest`（internal `MeasureAsync` + `InternalsVisibleTo` 白名单，不可伪造凭证） | 登记/验证/损坏标记/typed link/孤儿对账（只读） | `Cd02AssetPersistenceTests.cs`（10）；`Assets/AssetByteDigestTests.cs`（6，含不可伪造断言）；`AssetIntegrityVerificationTests.cs`（11） |
| 12 | Time model | **HistoricalTime FormalEnabled；Calendar 结构占位** | `Domain/Time/HistoricalTime.cs`；`Domain/Maps/MapRecords.cs:106-172` | `HistoricalTime`（(day≥0, offset∈[0,86399])，全序/解析/规范）；`CalendarRecord.CalendarType=null`；`CalendarConfigurationRecord`（schema=0，payload="{}"） | HistoricalTime 被 Branch/Calendar 消费；无日历引擎 | `Time/HistoricalTimeTests.cs`（10） |
| 13 | Workspace / Projects | **FormalEnabled** | `Domain/Projects/ProjectRecord.cs`、`ProjectRules.cs`；`Domain/Workspace/WorkspaceContextResolution.cs`；`Infrastructure/Persistence/CoreDomain/CoreDomainAdapters.cs` | `ProjectRules.CreateProject/ValidateIdentityRows`（四分类 fail-closed）；`WorkspaceContextRules.TryResolve`（四步解析）；四个 CoreDomain 适配器 | Project 创建/读取完整；Workspace 上下文纯读 | `Projects/ProjectRulesTests.cs`（7）；`Workspace/WorkspaceContextRulesTests.cs`（8）；`ProjectIdentity_*`（8）；`SessionUseCaseTests.cs` |
| 14 | Validation / invariant 机制 | **FormalEnabled**（九类机制） | 见左列说明 | ①typed 异常族 ②静态规则类 ×10 ③Registry 加载期校验 ④Schema 执行器 ⑤DB CHECK/UNIQUE/FK+触发器 ⑥事务内重读 ⑦CAS 凭据 ×3 ⑧不可伪造凭证 ⑨Domain 独占规范化（两套 JSON 契约有意分离） | — | `PersistenceDomainIntegrityTests.cs`（FK/CHECK/UNIQUE 拒绝）等全量测试 |
| 15 | Persistence ports | **FormalEnabled**（无悬空端口） | `Domain/Persistence/ICoreDomainDatabase.cs`（同步端口，52 条签名）；`Infrastructure/Persistence/CoreDomain/SqliteCoreDomainDatabase*.cs`（partial ×5） | `SqliteConnectionAccess`（Monitor 串行、迁移每连接一次、Dispose fail-closed）；14 个 Application 端口全部有实现 | 全部 | Infrastructure.Tests 全套 + `RealPackageFlowTests.cs`（端到端） |
| 16 | 四存在区分（P1/P2/P3） | **FormalEnabled**（结构强制） | `Domain/Objects/ObjectRecords.cs`（L67" P1 存在层"、L171" P2"、L211" P3"） | `ObjectLifecycleStatus`（draft/active/abandoned/retired）；P3⇒P2 由服务检查+复合 FK 双强制；`Unregister` 在有 P3 成员时拒绝 | 无专门枚举——以记录类型+服务校验+DB 约束三重落地；层⑤（运行时 History 状态）缺席=设计内 | `InsertObject_DraftCannotRegisterOrJoinInitialState`；`InitialState_DraftMember_ServiceRejected`；`InitialState_MemberWithoutRef_FkRejectsRawInsert` |
| 17 | UPDATE 路径 | **部分 FormalEnabled** | 见 §7 写入路径矩阵 | 已实现：Definition CAS、几何原子发布、Initial State、注册/注销、Field/Asset/Reservation 更新。**明确不存在**：runtime attribute change（descriptor 声明 enabled 无实现）、对象 retire（无服务入口）、split/merge（类型化拒绝）、Map/Branch 就地更新、Geometry Command 写路径 | — | 同左 |

## 4. Map Engine 能力矩阵

**总判定：不存在 Map Engine（空间计算层）。** 全库无 `Math.Sqrt/Sin/Cos/Atan/Pow/PI` 命中；全部浮点字段仅 `WorkspaceViewState.CameraX/CameraY/Zoom` 三个占位属性。docs/map-engine/PRA-01 审计文档自身亦判 scene snapshot **NOT IMPLEMENTED**（意图佐证）。

| # | 能力 | 状态 | 证据 |
|---|---|---|---|
| 1 | 坐标变换 | **Unsupported** | `SpatialReferenceDefinitionRecord` 仅以 canonical JSON 字符串原样存储投影参数（无解析/变换矩阵）；`MapSpatialReferenceService.BindInitial` 只登记不可变绑定；Camera/Zoom 为无消费者占位（`Application/Sessions/MapWorkspaceSession.cs:109-125`） |
| 2 | 空间谓词 | **Unsupported** | grep `intersect/contains/within/touches/overlap/disjoint` 命中均为 `string.Contains`/`HashSet.Contains`/JSON 属性名匹配 |
| 3 | 距离测量 | **Unsupported** | `MeasurementCapabilitiesJson` 是存储声明未被执行；`ValidateMeasurement`（`BuildingCaveAggregateValidator.cs:582-602`）只查 datum 字段存在性 |
| 4 | 面积/周长/长度测量 | **Unsupported** | 无任何计算代码 |
| 5 | 空间查询 | **Unsupported** | `IMapQueryService` 仅按 projectId 列地图摘要（元数据读投影） |
| 6 | 命中测试 | **Unsupported** | Desktop 无 Pointer 事件（grep 0 命中）、无 Canvas |
| 7 | 吸附 | **Unsupported** | 无 snap 代码；`MinimumAuthoringTolerance` 是存储的政策值未应用 |
| 8 | 空间索引 | **Unsupported** | 仅 SQLite B-tree 主键 + ID 去重 HashSet |
| 9 | 场景生成 | **Unsupported** | 无 scene/layer 模型；`WorkspaceViewState` 占位；PRA-01 场景快照契约仅有设计文档 |
| 10 | 几何投影为渲染图元 | **Unsupported** | 无渲染图元类型；几何仅以 `worldview.geometry-json` Asset 字节存在，从未解析成结构化对象 |
| 11 | 派生几何/缓存 | **Unsupported** | 资产为内容寻址不可变字节；无 tessellate/mesh/cache |
| 12 | 多边形布尔/裁剪/偏移/简化 | **Unsupported**（显式拒绝） | `GeometryOperationRules.RejectSplitMerge()`（`GeometryRules.cs:249`）恒抛 `CoreDomainConflictException`（"V1 不支持"） |
| 13 | 几何/图形库 | **Unsupported**（零引用） | 见 §2.2 包清单 |
| 14 | Infrastructure 几何计算 | **Unsupported**（纯数据管道） | `FileAssetStore`/`FieldPayloadFileStore` = SHA-256 内容寻址+复制+删除；无瓦片解码/栅格数学 |

**Domain/Geometry 逐类型判定**：`GeometryComponentManifest`、`GeometryOperationKind` = data-only；`GeometryRules`、`GeometryAssetEnvelope` = 纯结构校验（字符串/枚举/数值范围比较、JSON 结构、首尾相等比较），**无任何空间计算**。生产发布路径不经这两个校验器（见 §3.1 第 6 行与 §10 缺口 G-P0-4）。

## 5. Editor 能力矩阵

**运行中应用实际呈现**：中文文本启动面（创建项目/打开项目/最近项目 + 状态栏）→ 打开成功后弹独立文本工作区窗口（项目身份 + 地图名称列表 + 工作区会话列表 + 状态栏）。AXAML 内注释自述"地图画布属于 PRA-01/PRA-02 之后的阶段"（`ProjectWindow.axaml:13-16`）。

| # | 能力 | 状态 | 证据 |
|---|---|---|---|
| 1 | 桌面应用架构 | **FormalEnabled**（最小双窗口） | `Program.cs:21-122`（[STAThread]、DI 组合根、异常边界、停机 `CloseAllAsync`）；`App.axaml.cs:28`；Avalonia 12.1.6 |
| 2 | Project 上下文 | **FormalEnabled**（项目全流程） | `CreateProjectUseCase.cs:103-179`（兄弟临时目录→manifest→SQLite bootstrap→种子→原子 MoveDirectory）；`OpenProjectUseCase.cs:124-281`（防双开→包校验→quick_check→bootstrap→身份→Field/Settings 启动对账→Ready） |
| 3 | Map 上下文（渲染层） | **ViewOnly** | `ProjectWorkspaceViewModel.cs:66-90` 列地图摘要；`MapWorkspaceSession.OpenWorkspaceAsync` 仅确认地图存在+解析 Branch/时间；**永不渲染任何几何** |
| 4 | Selection model | **Unsupported**（占位） | `MapWorkspaceSession.cs:124` `SelectedItemIds` 为占位 HashSet，Desktop 全代码零引用 |
| 5 | Inspector | **Unsupported** | 全 src 无 Inspector/PropertyGrid |
| 6 | Editing tools | **Unsupported**（占位） | `MapWorkspaceSession.cs:121` `ActiveTool` 占位字符串零读写方 |
| 7 | Gesture lifecycle | **Unsupported** | grep `PointerPressed/...` 0 命中（主审复核）；仅 2 个文件夹选择按钮 Click |
| 8 | Temporary geometry | **Unsupported** | 无临时几何类型（包内 staging 为文件发布暂存，与编辑无关） |
| 9 | Staging / Preview | **Unsupported**（UI 层） | 无 staged-changes/预览层 |
| 10 | Validation UI | **ViewOnly**（状态栏一行文本） | `StartViewModel.cs:148`（包校验摘要 `ToSummary()`）；无验证面板/弹窗 |
| 11 | Apply / Cancel | **Unsupported**（编辑器语义） | 仅有会话关闭与事务性文件发布，无修改集提交/回滚 |
| 12 | Undo / Redo | **Unsupported** | 全 src grep 无真实命中 |
| 13 | Scene navigation（pan/zoom） | **Unsupported**（占位） | `MapWorkspaceSession.cs:112-118` CameraX/Y/Zoom 零引用 |
| 14 | Keyboard interaction | **Unsupported**（仅菜单助记符 `_F`/`_C`） | `ProjectWindow.axaml:19-23`；无 KeyBinding/HotKey/KeyDown |
| 15 | 实际 UI 清单 | — | StartWindow（680×460）+ ProjectWindow（760×520）+ 2 个 ViewModel；`WorldView.Desktop` 共 6 .cs + 3 .axaml + csproj + app.manifest |
| 16 | Bootstrap 接线 | **FormalEnabled**；**Map/Branch/Object/Definition/Initial State 创建服务确认无 UI 入口**（本 HEAD 复核成立） | `Program.cs:64-122` 注册清单；无 UI 入口的服务：`VerifyAssetIntegrityUseCase`、`SettingsDocumentService`、Field Package 全系列；**死分支**：`StartViewModel.cs:90/142` 的 `CoreDomainProjectCreationUnavailable`/`ProjectIdentityUnavailable` 两分支因组合根已注册正式实现而不可达（过时注释残留于 `IMapQueryService.cs:12-13` 等） |

**Desktop 测试覆盖：零**（无 Desktop 测试工程，sln 中无测试引用 Desktop）。

## 6. ME-08 场景能力矩阵

### 6.0 前置事实：Object Type Registry 封闭清单（12 类型）

| type_key | 版本 | geometry roles | typed aggregate schema |
|---|---|---|---|
| landmass / mountain_range / mountain_peak / river / lake / terrain_region / settlement / road / political_region / point_of_interest | v2 | extent / ridge / location / centerline / reach / shoreline / anchor / boundary | — |
| building | v1 | footprint, space_region, boundary, partition_annotation, entrance_anchor | p2-09-38 v0.5（8 段） |
| cave_system | v1 | chamber_plan, passage_plan, cave_entrance_anchor, survey_station | p2-09-39 v0.5（7 段） |

注册三层：嵌入资源（`Domain.csproj:13-24`）→ fail-closed 运行时加载（`ObjectTypeRegistry.cs:279-308`）→ Project 创建事务播种 12 类型 + 12 allocator（`ObjectTypeSeedingService.cs:17-40`）。

**写入门禁（Building/Cave 专用）**：Insert 时 `geometry_components` 必须空（`ObjectCreationService.cs:58-63`）；CAS 编辑禁改组件（`MapInitialStateService.cs:53-61`）；Definition+完整几何 link set 仅可经 `PublishDefinitionWithGeometryAssets` 原子提交且仅限 building/cave_system（`MapInitialStateService.cs:114-118`）；单独 link 对采纳类型被拒（`AssetService.cs:78-82`）。

### 6.1 十三场景

| # | 场景 | 状态 | 领域证据 | 最大缺口 |
|---|---|---|---|---|
| 1 | World Map authoring | **FormalEnabled**（领域层）* | `MapBranchServices.cs:12-28`；`SpatialReferenceServices.cs:7/41`；地形对象类型 ×6；Field 种子 elevation/land_water；全链 CreateMap→SR→InsertObject→几何 link | 无 Application 用例、无 UI、无画布；placement 为 opaque JSON |
| 2 | Building exterior | footprint **FormalEnabled**；facade/massing **Unsupported** | `Cd02MapEditorIntegrationTests.cs:77`（Me04 footprint 全链）；`BuildingCaveAggregateValidator.cs:151-152`（2D-only 不变量 `CD_BLD_2D_ONLY`） | 无 facade/massing role 声明；2D-only 排除体量表达 |
| 3 | Building interior | **FormalEnabled**（内嵌段）* | spaces（10 种 space_kind）/boundaries 段 + 跨记录校验（`BuildingCaveAggregateValidator.cs:244-309`） | 无独立 room/boundary 实体与增量编辑；整包 CAS 重发布 |
| 4 | Multi-floor / vertical spaces | **FormalEnabled**（内嵌段）* | levels（8 种 level_kind）/plans.level_slices/vertical_frame；level_slices→levels 引用解析（`:266-273`） | 层级组织操作（增删/重排）无专门路径；`vertical_frame_required_when...` 不变量仅声明 |
| 5 | Cave / underground | **FormalEnabled**（领域层）* | cave_system 采纳 + survey_frames/chambers/passages/entrances/stations/connections 校验（`:366-469`）+ measurement datum 检查（`:582-602`） | 同上：无 UI、无增量编辑 |
| 6 | Spatial Site | **Unsupported** | src 中 "site" 零领域命中 | 一切（ME-08-06 §5.3 亦声明不假设新增持久化 Site descriptor） |
| 7 | Spatial Group | **Unsupported** | "Group" 唯一命中是校验器循环变量（`:667`）；core_object 无 parent 字段 | 一切 |
| 8 | Door / Opening | **FormalEnabled**（内嵌段）* | `access.openings`（opening_kind 枚举含 door/window/archway...）+ boundary_id 解析 + anchor 区间有序（`:312-326`） | invariant `opening_anchor_is_bound_to_boundary_component_revision` 仅声明未实现 |
| 9 | Entrance | **FormalEnabled**（内嵌段）* | building `access.entrances`/`exterior_anchors` + cave entrances；端点解析（`:348,786-796`） | entrance_id 重复无显式唯一性校验 |
| 10 | Vertical Connector | **Unsupported**（结构可随包写入但语义未验证） | schema `$defs.vertical_connector/connector_stop` 存在；**校验器零分支**（grep `vertical_connector` 于 `BuildingCaveAggregateValidator.cs` = 0，主审复核） | stops→levels 解析与有序性不变量未实现；无专门写路径 |
| 11 | Cave Passage | **FormalEnabled**（内嵌段）* | passages/connections 端点解析（`:437-461`）+ 跨 owner 拒绝（`:463-468`）；"几何相交永不推断连通性"向量（`Cd02AggregateVectorConformanceTests.cs:98-111`） | 无独立 CRUD；无 UI |
| 12 | Road / River 连接 | 要素 **FormalEnabled**；连接 **Unsupported** | road/river 为注册类型（centerline/reach role）；`Cd02MapEditorIntegrationTests.cs:178-217`（Me03 三对象全链）；`CoreDomainInitialSql.cs:300` relationship 留待后续阶段 | relationship 实体/写入路径完全缺失；`core.relationship.establish/end` 在 descriptor 声明 enabled 但无实现 |
| 13 | Templates / compound operations | **Unsupported** | grep template/module/recipe/changeset/compound 零领域命中 | 无模板库、无 Change Set、无撤销（`GeometryOperationRules` 仅规则库无引擎） |

\* "领域层"= 写入+校验+持久化在 Domain 服务与 SQLite 端口完整且被测试覆盖；无 Application/UI 入口（见全局警示）。内嵌段=该能力是 Building/Cave 聚合 JSON payload 的一个段，无独立实体或独立 CRUD。

## 7. 正式写入路径矩阵

| 写入路径 | 状态 | 机制 | 代码证据 | 测试 |
|---|---|---|---|---|
| Shared Definition | **FormalEnabled** | 定义_hash = SHA-256(canonical payload)；CAS 编辑比对 ExpectedDefinitionHash；读侧重验 hash；每 identity 恰一行；Building/Cave 几何仅原子发布 | `SqliteCoreDomainDatabase.Objects.cs:337-634`；`Domain/Objects/MapInitialStateService.cs:18-79,86-139` | `Cd02ObjectPersistenceTests::Definition_SingleRow_CasStaleRejected_HashTamperFailClosed`；`GeometryAtomicPublicationTests`（8：全部无部分写入） |
| Map Initial State | **FormalEnabled** | CAS 指纹（`initial-state-fingerprint-v1` 顺序无关）；基线缺失时 expected 必须 null；P3⇒P2 服务检查+复合 FK；全量替换成员 | `SqliteCoreDomainDatabase.Objects.cs:852-971,1020-1071`；`CanonicalJson.cs:139-172` | `InitialState_*` 5 项 + `CanonicalJsonTests` 指纹确定性 |
| Post-zero Map/Branch History 写入 | **Unsupported**（结构性不存在） | core_history 仅两处写入：`CreateMapStructure`（map_root）与 `CreateBranchStructure`（branch_owned 成对）；无 UPDATE/DELETE；P4 Command/Event 层整体缺席（`CoreDomainInitialSql.cs:371-374` 注释预留 `core_command_asset`） | `SqliteCoreDomainDatabase.cs:212-219,313-356` | `Transaction_InProgress_BranchOwnedHistoriesAlwaysPairedWithBranch` 等 |
| Field Dataset baseline | **FormalEnabled** | 首发布=事务内建 dataset（expected 必须 null）+ revision 1；后续=追加不可变 revision（触发器禁 UPDATE/DELETE）；`CurrentFieldRevisionId` 为 EF 并发令牌 | `SqliteCoreDomainDatabase.Fields.cs:101-311`；`CoreDomainV1ModelConfiguration.cs:230`（主审复核 `IsConcurrencyToken()`） | `Cd02FieldDatasetPersistenceTests`（43 项：不可变 lineage、stale CAS 拒绝、失败回滚） |
| Expected revision / fingerprint | **FormalEnabled**（13 种 digest 机制，三层分离） | 包哈希（WVFLDPK）/ payload 内容哈希（SHA-256）/ 语义指纹（content_fingerprint）在 import/export 两侧独立传播；`AssetByteDigest` 不可伪造；Profile Gate fail-closed（golden_fixture_only 默认拒绝） | `FieldPackageIntegrityVerifier.cs:21-55`（固定时间比较）；`FieldPackagePolicy.cs`；§digest 总表见 JSON | `INT_002_PackageHashMismatchIsDistinctFromTileHashMismatch`；`Import_DefaultPolicyRejectsGoldenFixtureOnlyProfile...`；`AssetIntegrityVerificationTests`（11） |
| Apply-time re-resolution | **FormalEnabled**（Field 链路最强） | import 在任何字节 stage 前从权威行重解析 owner 上下文（16 项 typed WVPK_OWNER_* 错误）；发布事务内第三次重读+CAS；Object/InitialState/Asset 均事务内重读 | `FieldPackageOwnerContextValidator.cs:77-162`；`Fields.cs:107-182` | `FieldPackageOwnerContextValidationTests`（16）；`Import_RejectsOwnerContextMismatchBeforeStagingAnyBytes` |
| Idempotency | **FormalEnabled**（分档） | Reservation `request_key` UNIQUE + 恢复；资产/文件内容寻址幂等；Field revision 重放防线=固定 ID+expected pin 的 CAS（无 applied-marker，设计如此）；Settings 无 CAS（依赖协调器串行） | `Objects.cs:67-155`；`FileAssetStore.cs:46-60`；`FieldPackageImporter.cs:19-40` | `Reserve_RequestKey_IdempotentOnRealDb`；`RegisterAsset_SameContent_Idempotent`；`PutAsync_IsIdempotentForIdenticalBytes` |
| Recovery / reconciliation | **FormalEnabled**（对账而非修复） | 五道启动闸（quick_check/bootstrap/身份/Field payload/Settings 逐 revision 重验证）+ 新鲜引用扫描后孤儿回收；损坏 fail-closed 拒绝打开；无自动修复 | `OpenProjectUseCase.cs:124-281`；`CoreDomainFieldPayloadRecovery.cs:13-44`；`CoreDomainSettingsDocumentRecovery.cs:19-63` | `ProjectOpenRecovery_CleansStagingAndOrphans...`；`StartupRecovery_FailsClosed...`；`CorruptFile_QuickCheckFails` |
| Project package manifest | **FormalEnabled**（部分契约）* | STJ 直排无哈希/JCS 契约（设计意图"manifest 不是第二身份权威"，`PackageManifest.cs:9-13`）；严格解析+版本门+fail-closed 校验器 | `PackageManifest.cs:89-134`；`ProjectPackageValidator.cs` | `ProjectPackageValidatorTests`；`RealPackageFlowTests` |

单机语义满足任务要求：无分布式锁，但本地新鲜度检查（CAS×3 + 事务内重读 + EF 并发令牌）与安全恢复（五闸+对账）齐备。已知边界：WAL 未启用、跨进程仅靠 SQLite 文件锁兜底（`SqlitePackageDatabase.cs:38` 注释承认）。

## 8. Windows / macOS 平台证据

| 项 | Windows | macOS |
|---|---|---|
| CI | `windows-latest` × Debug/Release | `macos-latest` × Debug/Release（`dotnet-ci.yml:20-22`，共 4 job） |
| 测试 | 700/700 通过（本机 Windows 实测 + CI） | 700/700 通过（仅 CI 证据；本环境未实测） |
| 平台分支 | `JsonRecentProjectsStore.cs:112-126`（`%LOCALAPPDATA%`）、`FileAppLog.cs:22-26`、`SettingsDocumentPaths.cs:53-55`（Windows OrdinalIgnoreCase 路径比较） | `~/Library/Application Support/WorldView` 同上三分支 |
| 应用清单 | `app.manifest`（注释明示 "used on Windows only"，声明 Win10 supportedOS） | 不适用 |
| UI 运行证据 | 有（本会话环境为 Windows；但本次审计未启动 UI 冒烟） | **无任何 macOS UI 冒烟/无头 Avalonia 测试**；macOS 仅 build+test |
| Desktop 代码平台性 | 平台中立（无 `RuntimeInformation` 于 Desktop；平台检测交 Avalonia `UsePlatformDetect`） | 同左 |

结论：macOS 有**构建+单测**证据，无**编辑器交互**证据——WP-05 的平台门禁尚未开启。

## 9. 测试覆盖证据

### 9.1 全量运行（本审计实测，Debug/net11.0/x64，2026-11-23）

```
WorldView.Domain.Tests          已通过  262  (1.2s)
WorldView.Application.Tests     已通过  125  (2.5s)
WorldView.Infrastructure.Tests  已通过  313  (26.1s)
总计: 700  失败: 0  成功: 700  跳过: 0
```

与 CI 基线一致（4 平台矩阵全绿，推送触发）。

### 9.2 覆盖映射（按板块）

| 板块 | 主要测试文件（`WorldView/tests/`） | 规模 |
|---|---|---|
| Registry/Schema | `Domain.Tests/Registry/ObjectTypeRegistryTests.cs`、`JsonSchemaSubsetTests.cs` | 12 descriptor 校验、15 schema 测试 |
| Object/Definition/Initial State | `Domain.Tests/Objects/ObjectDomainServiceTests.cs`（25）、`ObjectRulesTests.cs`、`CanonicalJsonTests.cs`；`Infrastructure.Tests/Persistence/CoreDomain/Cd02ObjectPersistenceTests.cs`（27） | 状态机/CAS/回滚/约束 |
| Building/Cave 聚合 | `Infrastructure.Tests/Persistence/CoreDomain/Cd02AggregateVectorConformanceTests.cs`（55 向量）、`GeometryAtomicPublicationTests.cs`（8）、`Cd02MapEditorIntegrationTests.cs` | 四层校验+原子性 |
| Map/Branch/Time | `Domain.Tests/Maps/`（4 类）、`Time/HistoricalTimeTests.cs`（10）、`PersistenceDomainIntegrityTests.cs`（Lineage 系列） | 世系/不变量 |
| Field/Asset/Package | `Domain.Tests/Fields/`（4 类）、`Assets/AssetByteDigestTests.cs`；`Infrastructure.Tests/Assets/`（2 类）、`Persistence/CoreDomain/Cd02FieldDatasetPersistenceTests.cs`（43）、`FieldPackage*`（Authority 19 + Import 16 + Writer/Reader/Conformance）；`Application.Tests/Packaging/`（9 类） | 三层哈希/幂等/对账 |
| 并发/事务 | `PersistenceConcurrencyTests.cs`（12）、`PersistenceDomainIntegrityTests.cs` | 串行协调器/回滚 |
| 会话/用例 | `Application.Tests/UseCases/SessionUseCaseTests.cs`（41） | 项目会话生命周期 |
| **Desktop** | **无** | **0 覆盖** |

### 9.3 测试替身声明（不计入生产实现）

`FakeCoreDomainDatabase.cs`（Domain.Tests，920 行内存实现）、`InMemoryFileSystem.cs`、`FakePackageDatabase.cs`（Application.Tests）——均为测试专用。

## 10. P0 / P1 / P2 缺口

### P0（阻断任何编辑器可用性）

| ID | 缺口 | 证据 | 影响 |
|---|---|---|---|
| G-P0-1 | **Map Engine 全缺失**（14 项能力 Unsupported：变换/谓词/测量/查询/命中/吸附/索引/场景/投影） | §4 | WP-01~03 的消费对象不存在；没有它 Canvas 无法做任何事 |
| G-P0-2 | **Editor 无画布/手势/选择/工具/Inspector/Undo**（仅文本列表壳） | §5 | 用户无法产生任何编辑动作 |
| G-P0-3 | **正式写路径无 Application 用例层**：Object/Map/Branch/Definition/Initial State 写服务仅测试可达；WP-04 要适配的"已采纳能力"没有用例入口 | §3.1、§6 全局警示、grep 复核（Application 仅调用 `FieldDatasetService`） | 领域能力无法被 UI/编辑会话触达 |
| G-P0-4 | **几何校验器生产零调用**：`GeometryAssetEnvelope.Validate` 与 `GeometryRules.Validate*` 未接入任何生产发布路径（legacy 类型几何 link 与 envelope 结构校验脱节；Building/Cave 走 BuildingCaveAggregateValidator 依赖链） | 主审 grep 复核（src 零调用点；tests 2 处） | 结构校验器形同虚设；legacy 类型几何资产完整性依赖调用方纪律 |

### P1（功能正确性/完整性缺口）

| ID | 缺口 | 证据 |
|---|---|---|
| G-P1-1 | Relationship 层完全缺失：无实体/无表/无写入路径；`core.relationship.establish/end` descriptor 声明 enabled 无实现；Road/River/Connection 语义全部阻断 | §6.1 场景 12；`CoreDomainInitialSql.cs:300` |
| G-P1-2 | Vertical Connector 跨记录校验缺失（validator 零分支）；opening anchor↔boundary 组件版本绑定不变量未实现；entrance_id 唯一性未校验 | §6.1 场景 8/9/10 |
| G-P1-3 | Calendar 语义占位（type=null/rules="{}"）；Initial State typed 内容 schema（OD-1）开放 | §3.1 第 8/9 行 |
| G-P1-4 | 恢复不对称：Field payload 有孤儿回收器，Asset 字节孤儿仅只读上报（`FindOrphanAssetIds`，`ICoreDomainDatabase.cs:205-206`）；corrupt/missing payload 无重取 | §7 Recovery |
| G-P1-5 | 写入纪律性缺口：Field `content_fingerprint` 与 payload 字节等值靠 importer 纪律+defect guard 而非 DB 强制；Settings 发布无 expected-revision CAS | §7 第 6/8 行缺口注 |
| G-P1-6 | 死代码/过时注释：`StartViewModel.cs:90/142` 两个不可达分支；`IMapQueryService.cs:12-13` 等"运行时不注册"注释已过时 | §5 第 16 行 |
| G-P1-7 | macOS 编辑器交互零证据（WP-05 门禁未开）；Desktop 测试覆盖为零 | §8/§9 |
| G-P1-8 | 文档漂移 ×3：CD-02 文档"十类型"vs 代码 12 类型（`Cd02ObjectPersistenceTests` 已改 Twelve）；`ICoreDomainDatabase.cs:30` 注释"十内置"vs 12；Domain 测试名 `ProjectCreation_SeedsTenTypesAndAllocators` 与断言（以 registry 为准，实际 12）不符 | 主审发现 |

### P2（设计内缺席 / 低危）

| ID | 缺口 | 说明 |
|---|---|---|
| G-P2-1 | P4 Command/Event 层缺席 | 设计内（V1 无 Command 路径）；`core_command_asset` 表注释预留 |
| G-P2-2 | 几何 split/merge、runtime attribute change、对象 retire、Map/Branch 就地编辑 | 均显式拒绝或无入口（V1 边界，ADR/设计一致） |
| G-P2-3 | Templates/compound operations、Editor Undo/Redo（ADR-004 的批量修复撤销属另一机制，其编辑器实现也不存在） | WP-09/ME-08-07 §4.7 范围 |
| G-P2-4 | WAL 未启用；跨进程并发仅文件锁 | 单机 V1 可接受，注释承认 |
| G-P2-5 | Project manifest.json 无哈希契约 | 设计意图"manifest 非第二身份权威" |
| G-P2-6 | WP-00 自身残留：ME-08-08 要求的"断言不支持工具 fail-closed"测试未随本任务添加（本任务禁止改代码） | 见 §11 |

## 11. WP-01 至 WP-09 的依赖和实施建议

依 ME-08-08 §7/§8 的定义与依赖序（`WP-00 → WP-01 → WP-02 → WP-03 → WP-04 → WP-05`；专家分支 WP-06~09），对照本盘点给出落地建议：

| WP | 本盘点给出的现实基线 | 建议实施边界 |
|---|---|---|
| WP-00（本报告） | 盘点完成；机器可读矩阵已产出 | **残留**：ME-08-08 要求的"unsupported 工具 fail-closed 测试"未添加（任务禁止改码）；建议并入 WP-02 的工具可用性状态实现 |
| WP-01 共享空间上下文与导航 | `WorkspaceViewState` 仅占位（Camera/Tool/Selection 零消费者）；`WorkspaceContextRules.TryResolve`（Branch 世系+时间）已 FormalEnabled 可直接复用；Map 上下文仅文本列表 | 可直接开工：上下文条 UI + 写上下文解析 + 面包屑。**注意**：导航所需"World Map/Building Interior/Level/Cave 场景切换"依赖场景模型（G-P0-1），建议先交付"上下文可检视、切换不产生正式变更"这一退出标准的子集 |
| WP-02 共享选择/Inspector/操作面 | 从零：无选择/无 Inspector/无工具可用性状态 | 从零实施；Inspector 数据源已存在（Definition/Registration/Initial State 读投影端口齐备）；工具 fail-closed 状态可挂接 registry 的 command_capabilities |
| WP-03 瞬态操作会话与预览 | **被 G-P0-1 硬阻断**：坐标变换/命中/吸附/场景生成全部不存在 | 建议在 WP-03 前置一个最小 Map Engine 切片（相机变换 + 点命中 + 场景快照只读投影），或将其并入 WP-01/03；手势/暂存/会话内 undo 从零 |
| WP-04 正式操作适配器 | **Domain 侧已全部就绪并测试覆盖**（对象/定义/Initial State/几何原子发布/字段/资产）；缺 Application 用例层（G-P0-3） | 本盘点显示 WP-04 是**就绪面最大**的工作包：把 Domain 服务包装成 Application 用例 + apply 时重解析已有 CAS/事务内重读机制承接；**严禁**为 UI 直开端口旁路 |
| WP-05 平台门禁 | macOS 仅 build+test；Desktop 零测试 | 依赖 WP-01~04 有可交互面后才有意义；建议先行补 Desktop 冒烟工程（当前为零） |
| WP-06 Building/Cave 采纳集成 | 领域采纳**已完成**（typed aggregate schema + 四层校验 + 55 向量 + 原子发布） | 核心域侧无 ME-04-H 阻塞项可在此确认；剩余全部是编辑器侧（依赖 WP-01~04）+ 少量校验缺口（G-P1-2） |
| WP-07 Site/Group 组织持久化决策 | 领域零代码（Unsupported） | 决策类工作包；现状（零实现）与其"决策前不持久化"退出标准天然一致 |
| WP-08 类型化连接启用 | Door/Opening/Entrance/Cave Passage 内嵌段 FormalEnabled；Vertical Connector 校验缺口；**Relationship 层缺失为最大阻断**（G-P1-1） | Road/River 连接性按 ME-03-H/ME-02 门禁继续封存；Door/Entrance/Cave Passage 在 WP-04 后可逐个启用；Vertical Connector 需先补校验分支 |
| WP-09 模板/复合实例化 | 领域零代码 | 依赖 WP-04+专项切片+WP-07；维持 P2 排序 |

**建议的 WP-01 实施边界（任务完成条件第 5 项）**：WP-01 应限定为"只读上下文层"——(a) 组合根注册 `IWorkspaceContextResolver` 已有实现（`CoreDomainAdapters.cs:160`），补 UI 呈现；(b) `WorkspaceViewState` 从占位升级为真实激活上下文（Project/Map/Branch/Time）+ 显式写上下文解析；(c) 场景切换仅做导航状态与面包屑，**不实现任何画布、几何、命中、写路径**；(d) 上下文切换时对活动手势/暂存提案的提示逻辑以当前恒空状态实现（占位安全）；(e) 验收以"上下文切换不产生任何正式变更 + 坐标系与时间范围可检视 + 陈旧选择被安全清除"为准。涉及新代码全部在 Application/Desktop 层，无 schema 变更。

## 12. 总体结论

1. **能力边界一句话**：这是一个"带 fail-closed 数据内核与交换链、无空间计算、无编辑交互"的系统。Core Domain 与 Field Package 是正式且测试密集的（700/700）；Map Engine 与 Editor 交互基本为零；两者之间的桥（Application 用例层）只有项目生命周期和字段包两座桥。
2. **FormalEnabled 的准确范围**：对象模型（身份/定义/注册/Initial State/几何原子发布）、Map/Branch 结构、资产完整性、字段修订、Settings、Field Package 全链、项目包生命周期。**每一项均无 UI 入口**（字段包链亦无 UI 入口，仅程序化）。
3. **最重要的三个单点事实**：(a) `GeometryAssetEnvelope`/`GeometryRules` 生产零调用（G-P0-4）；(b) Application 生产代码调用的 Domain 写服务只有 `FieldDatasetService`（G-P0-3 的精确边界）；(c) Relationship 层在代码中只存在于一条注释里（G-P1-1）。
4. **对 WP 序列的含义**：WP-01（部分）与 WP-02 可以立即开工；WP-03 被缺失的 Map Engine 硬阻断，需要最小空间计算切片先行；WP-04 的领域侧已 100% 就绪，是投入产出比最高的桥接工作包；WP-06 的核心域采纳阶段已可宣告完成。
5. **不确定性声明**见附录 A；所有 FormalEnabled 判定均经主审抽查复核（附录 B）。

---

## 附录 A：不确定项与方法局限

1. **代理覆盖与主审抽查比例**：5 路代理共报告 ~120 条证据主张，主审逐条复核 10 条最关键主张（全部吻合，见附录 B）；其余主张以代理的文件级证据为准，未逐行复核。
2. **55 向量集内容未逐条展开**：`Cd02AggregateVectorConformanceTests` 声明 55 向量全执行；未逐向量核对 vertical connector 是否有向量（校验器零分支 ⇒ 即使有向量也仅到 schema 层）。
3. **JsonSchemaSubset 对两个真实 schema 的完备性**：测试断言正反例通过；未做独立的 schema 关键词覆盖矩阵。
4. **"8 表契约"文档引用未找到**：Core Domain 代理在 CD-02-B 交接文档中未找到"8-table"字面表述，实际 schema 以代码为准（27 表）。本报告按实际代码引用。
5. **macOS 行为**：仅有 CI build+test 证据；本环境为 Windows，无法实测 macOS。
6. **run 行为差异**：本测试运行为 Debug；CI 另有 Release 矩阵（此前会话已验证全绿），本次未重复 Release 运行。
7. **UI 运行时行为**：StartWindow/ProjectWindow 的描述基于 AXAML/ViewModel 代码推导，本审计未实际启动应用截图验证。

## 附录 B：主审抽查记录（10/10 吻合）

| # | 主张 | 复核方式 | 结果 |
|---|---|---|---|
| 1 | `GeometryAssetEnvelope`/`GeometryRules` 生产零调用 | grep src（排除定义文件） | ✅ 零调用；tests 2 文件引用 |
| 2 | Desktop 指针/键盘事件为零 | grep Desktop *.cs/*.axaml | ✅ 0 命中 |
| 3 | `StartViewModel` 两分支不可达 | 组合根注册 + 分支位置对照 | ✅ Program.cs:83-87,112-113 已注册正式实现 |
| 4 | Vertical Connector 校验器零分支 | grep `vertical_connector` 于校验器 | ✅ 0 命中 |
| 5 | Relationship 层仅一条注释 | grep src `relationship` | ✅ 唯一命中 InitialSql.cs:300 |
| 6 | Registry 12 类型 | `BuiltinObjectTypes.cs:26-40` | ✅ 12 键 |
| 7 | `CurrentFieldRevisionId` 为 EF 并发令牌 | `CoreDomainV1ModelConfiguration.cs:230` | ✅ `IsConcurrencyToken()` |
| 8 | Field revision 不可变触发器 | 迁移 1 内联 SQL | ✅ `trg_core_map_field_revision_immutable_update/delete` + `trg_core_map_field_dataset_pin_immutable`（迁移 5 另有 4 个 settings 触发器） |
| 9 | 原子发布仅限 building/cave_system | `MapInitialStateService.cs:114-118` | ✅ 类型检查 + typed 冲突异常 |
| 10 | Object/Map/Branch 写服务无上层调用方 | grep Application/Desktop | ✅ 仅 `FieldDatasetService` 5 处（Field 包链）；其余零命中 |

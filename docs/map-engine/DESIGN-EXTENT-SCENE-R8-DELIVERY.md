# DESIGN-EXTENT-SCENE-R8-DELIVERY — 修正权威身份创建边界

- 日期：2026-11-30
- 交付状态：**READY FOR INDEPENDENT REVIEW**
- 仓库 / 分支：`luqizheng/worldview` · `design/extent-scene-contracts`
- 范围：仅修正身份创建边界；未重新设计 Scene Schema、SCID 编码或 Extent 数学模型；未创建 PR，未合并 master，**未批准 WP-40-B1 开始**

## 1. HEAD 记录

| 项 | SHA / 说明 |
|---|---|
| 修复前 HEAD | `bafbcfbe90199d0de0a51f6c7207f8158bc02b50`（R7，`origin/design/extent-scene-contracts` 同指） |
| 最终 HEAD | `bafbcfbe90199d0de0a51f6c7207f8158bc02b50`（**未创建提交**；全部变更为工作区 diff，便于独立复审直接审阅） |
| 当前 master HEAD | `be78741f29e7c46ddca1fdc1a19d4ea7b47bb08b`（本地与 `origin/master` 一致） |
| merge-base | `be78741…` — master 自分叉点以来未移动 |
| `plan.md` | 与 master、与 R7 均无差异；不影响本工作包 |

开始前已执行 `git fetch origin --prune` 并重新核实四项基线：分支 HEAD 仍为 R7；master 未变化；工作区无被跟踪文件的未提交改动（`git diff HEAD` 为空）；`plan.md` 未变化。工作区仅有三个**既有 untracked 项**：`.workbuddy/`、`crash-stderr.log`、`desktop-run-stderr.log`，本工作包未触碰。若按 r2–r7 惯例需要落提交，请在复审前由你确认后提交；本报告因此以工作区 diff 为复审对象。

## 2. 修改文件列表

| 文件 | 动作 | 变更量 |
|---|---|---|
| `docs/map-engine/DESIGN-SCENE-contract-v0.1.md` | 修改（r7 → r8） | +134 / −18（266 行完整 diff 见 §11） |
| `docs/map-engine/DESIGN-EXTENT-contract-v0.1.md` | **未修改** | — |
| `docs/map-engine/DESIGN-EXTENT-SCENE-R8-DELIVERY.md` | 新增（本报告） | — |
| 生产代码 / `plan.md` / 其他架构契约 | **未修改** | — |

## 3. 实际程序集与依赖关系分析（R8-01）

结论：`WorldView.Application.Abstractions` **不是独立程序集**，而是 `WorldView.Application` 程序集内的 namespace，因此身份类型由 Application 程序集持有，非公开创建入口在该程序集内天然可达。

| 核实项 | 实证 |
|---|---|
| `WorldView.Application` | `WorldView/src/WorldView.Application/WorldView.Application.csproj`：仅 `ProjectReference` → `WorldView.Domain`；`InternalsVisibleTo` 仅授予 `WorldView.Application.Tests`、`WorldView.Desktop.Tests` |
| `WorldView.Application.Abstractions` | `WorldView/src/WorldView.Application/Abstractions/` 下 12 个 `.cs` 全部声明 `namespace WorldView.Application.Abstractions;`；解决方案中不存在 `WorldView.Application.Abstractions.csproj` |
| `WorldView.Presentation` | `WorldView/src/WorldView.Presentation/WorldView.Presentation.csproj`：仅 `ProjectReference` → `WorldView.Application`；`InternalsVisibleTo` 仅授予 `WorldView.Presentation.Tests` |
| `WorldView.Domain` | `WorldView/src/WorldView.Domain/WorldView.Domain.csproj`：无 `ProjectReference`；`MapInitialStateService.ReadActiveState` 位于 `src/WorldView.Domain/Objects/MapInitialStateService.cs`，权威值为 `Snapshot.Revision.RevisionId` |
| `WorldStateRevision` | `WorldView/src/WorldView.Presentation/Identity/WorldStateRevision.cs` 仍为 `string RevisionIdentity` + `IsNullOrWhiteSpace` 校验（master 事实） |
| 身份类型当前状态 | 全源码搜索无 `MapInitialStateRevisionIdentity`；仍为契约提案，落点为 `src/WorldView.Application/Abstractions/` |
| 依赖方向 | `Domain → Application → Presentation`；无 `Application → Presentation` 引用；未新增任何依赖；无环 |

CLR 强制边界是 `WorldView.Application` **程序集**；同一程序集内更细的“仅权威读取路径”约束由架构测试 SCN-053 锁定。两个 friend 程序集均为测试专用，不构成 Presentation 生产路径。

## 4. 身份对象的最终创建权限设计（R8-02）

保持 R7 的 sealed `record` 引用类型、record 值相等语义、`Guid.ToString("D")` 单一文本形式；仅把构造权从公开改为受限：

```csharp
// Assembly: WorldView.Application; Namespace: WorldView.Application.Abstractions
public sealed record MapInitialStateRevisionIdentity
{
    public Guid Value { get; }
    private MapInitialStateRevisionIdentity(Guid value) { /* Guid.Empty -> typed exception */ }
    internal static MapInitialStateRevisionIdentity FromAuthoritativeRevision(Guid revisionId)
        => new(revisionId);
    public override string ToString() => Value.ToString("D");
}
```

| 要求 | 落实方式 |
|---|---|
| `Guid.Empty` 不可创建有效身份 | `private` 构造入口内 typed argument exception；`internal` 工厂同样拒绝 |
| `null` 非有效身份 | 引用类型的 absent 态即 `null`；`Evaluated` 与 SCID 入口均 typed rejection |
| Presentation 无法通过公开构造函数伪造 | 构造函数 `private`，无公开静态工厂、无公开 `init`；`with` 不能改变 `Value` |
| 仅 Application 权威读取路径可创建 | 唯一入口 `internal`，仅在 `WorldView.Application` 程序集可达；生产调用点由 SCN-053 约束 |
| 稳定值相等语义 | sealed `record` 保持不变；同一 `RevisionId` 两次铸造值相等 |
| `ToString()` 固定 D 格式 | 未改动，仍为 36 字符小写 D 格式 |
| SCID/1 字节不变 | 未改动字段编码、长度前缀与类别字节 |

## 5. Application → Presentation 数据流（R8-04）

```text
Application
    |
    v
MapInitialStateService
    |
    v
ReadActiveState(projectId, mapId)
    |
    v
Snapshot.Revision.RevisionId
    |
    v
MapInitialStateRevisionIdentity
    |
    | Application 创建（internal FromAuthoritativeRevision；非 public 入口）
    v
返回权威身份对象
    |
    v
Presentation
    |
    v
WorldStateRevision.Evaluated
    |
    v
SCID/1 Canonicalizer
    |
    v
Scene Assembly
```

`Evaluated` 只做呈现状态包装（R8-03）：接收 Application 返回的身份、拒绝 `null`、持有它、为 SCID/1 提供既有规范化文本；**不**创建 GUID、生成 RevisionId、查库、推测补造权威 Revision、把普通字符串转为权威身份。“创建权威身份”与“包装呈现状态”在 §6.2.1 中已用职责表明确区分，并同步修正 §14.3 Note 1 原“Presentation 从不构造 Evaluated”的措辞冲突。

## 6. 测试契约修改说明

SCENE §10 新增 SCN-052…056（原 SCN-001…051 不变），对应任务书五组要求：

| 新增用例 | 覆盖 |
|---|---|
| SCN-052 | 身份创建权限：Presentation 侧 `new` / 公开工厂 / `init` 均不可达；类型归属 `WorldView.Application` |
| SCN-053 | Application 权威铸造：返回身份与 `RevisionId` 一致、两次铸造值相等、无其他生产调用点 |
| SCN-054 | 依赖方向：`Domain → Application → Presentation`，无 `Application → Presentation`；身份未落在 Presentation 或独立 Abstractions 程序集 |
| SCN-055 | 无效状态：`Guid.Empty`、`Evaluated(null)`、SCID null、UI 字符串/任意 GUID 全部 typed rejection；全零 D 文本不进入任何流 |
| SCN-056 | 编码兼容：SCID-V1…V4、SCN-V1…V3、ContextFingerprint schema 1 向量与 digest 不变；不引入新 GUID 文本格式 |

同步更新：§12 实现依赖的证据范围由 SCN-001…051 改为 SCN-001…056；§14.4 的“Application boundary shape”未决项收窄为仅剩用例接线；§15.4/§17.3 的现时表述补记非公开创建入口。

## 7. SCID 原有向量不变的验证证据

从 §15.2 直接解析四条已发布 hex 流，用独立 SHA-256 实现重算（非 fixture corpus）：

| 向量 | 字节长度 | 重算 SHA-256 | 与文档一致 |
|---|---|---|---|
| SCID-V1 | 151 | `239e8413d27bc5bd048faa08e5ea43757c4f51d70be202d64389f09dad1c434c` | ✅ |
| SCID-V2 | 151 | `a11b298269392a15cf87c81fafb4cd6a59ca809c4c116ab9d39d058d68ebd1b3` | ✅ |
| SCID-V3 | 111 | `d9f3b305579927b60d69ea70d8938f2c8f37e42191167175f89fa027f3852b22` | ✅ |
| SCID-V4 | 186 | `0908b9d31372dc7ad808d4cedaec1ef8cde08e9e897931c7dd078013f2bb62a1` | ✅ |

SCID-V1 中还验证了 `0x02` Evaluated 类别字节、`i32 LE` 长度前缀 `0x24` 与 36 字节 ASCII 载荷 `aabbccdd-eeff-0011-2233-445566778899`。`git diff -U0` 中没有任何 §15.2 的向量表行、§5.6/§15.3 的 SCN 向量行被增删；§6.2.3 字段编码表仅新增一段“身份准入”说明，未改任何字节规则；因此 ContextFingerprint schema 1 的 gen-7/gen-8 关系保持不变。Windows/macOS Debug/Release 实机 fixture 仍属 WP-40-B1 平台门槛，本次设计包未执行，也不声称已执行。

## 8. `git diff --check`

```
$ git diff --check
（无输出）
exit=0
```

仅有 Git 的 LF→CRLF 工作树提示（仓库既有行尾配置），无空白错误。补充说明：若对本报告本身运行 `git diff --no-index --check`，§11 中**逐字嵌入**的统一 diff 会把上下文空行标记为单个空格（` `），因此被报为 trailing whitespace；这是统一 diff 的格式产物，不是 SCENE 契约或报告正文的空白缺陷，且为保证 §11 与实际 `git diff` 逐字节一致而不得删改。

## 9. 尚未解决的问题与观察

| 项 | 状态 |
|---|---|
| M1 Profile §3.2 修正（§14.3 Note 1） | 仍为 PROPOSED — NOT APPLIED；WP-40-B1 硬前置，本次仅修正 SCENE 内拟稿文本，未修改 M1 Profile 本体 |
| WP-40-B1 应用接线 | 未决但已收窄：类型归属、创建入口、权威路径已固定，仅剩用例接线 |
| 跨平台 `Guid.ToByteArray()` 稳定性 | 待 WP-40-B1 fixture 实机验证 |
| 跨 generation 结果复用（rule S5 + Note 2）、逐项降级策略 | 沿用既有未决项，本包未触及 |
| **任务书措辞观察** | R8-01 末句写“不得引入 `Presentation → Application` 的反向依赖”，与 §五.D 及实际工程（该方向已存在且为既定方向）不一致；本包按 §五.D 执行——不新增 `Application → Presentation`，并保持既有 `Presentation → Application`。请复审时确认该句是否应更正 |
| 未创建 git commit | 见 §1；如需按 r2–r7 惯例落提交，请确认后执行 |

## 10. 完成标准对照

| 完成标准 | 结论 |
|---|---|
| 身份创建权真正属于 Application | ✅ 程序集内 `internal` 入口 + SCN-053 |
| Presentation 无法伪造权威身份 | ✅ 无公开构造/工厂/init，SCN-052/055 |
| Application 不依赖 Presentation | ✅ csproj 实证，SCN-054 |
| `Evaluated` 只负责呈现状态包装 | ✅ 职责表 + Note 1 同步修正 |
| 原有 SCID/SCN 编码与向量不变 | ✅ 独立重算 + diff 无向量行变更 |
| 文档无新增相互矛盾的职责定义 | ✅ 全文扫描并修正 Note 1 / 未决项表述 |
| 修改范围符合任务书 | ✅ 仅 SCENE 契约 + 本交付报告 |

## 11. 完整 diff

以下为 `git diff --no-color -- docs/map-engine/DESIGN-SCENE-contract-v0.1.md` 的完整输出（未截断）。

```diff
diff --git a/docs/map-engine/DESIGN-SCENE-contract-v0.1.md b/docs/map-engine/DESIGN-SCENE-contract-v0.1.md
index 2b4bf37..a83a0e0 100644
--- a/docs/map-engine/DESIGN-SCENE-contract-v0.1.md
+++ b/docs/map-engine/DESIGN-SCENE-contract-v0.1.md
@@ -1,10 +1,10 @@
 # DESIGN-SCENE — Immutable SceneItem and Style Contract V0.1
 
-- Version: 0.1 (revision **r7**, 2026-11-30 — revised per the fifth independent design review (of r6): SCN-R6-F01 (revision identity default state), SCN-R6-F02 (SCID/1 strict UTF-8 and length rules), dispositions, unchanged vectors re-verified and dependency evidence re-checked in §17)
-- Date: 2026-11-30 (r1 2026-11-29; r2–r7 2026-11-30)
-- Status: READY FOR INDEPENDENT DESIGN REVIEW (resubmitted after r7) — decisions proposed, not yet implemented; implementation belongs to WP-40-B1
+- Version: 0.1 (revision **r8**, 2026-11-30 — revised per the sixth independent design review (of r7): R8-01…R8-04 — move `MapInitialStateRevisionIdentity`'s creation authority from a documentation convention to an enforced Application-assembly boundary, define `Evaluated` as presentation-state wrapping only, and pin the full authority-to-scene data flow; dispositions and unchanged-vector evidence in §18)
+- Date: 2026-11-30 (r1 2026-11-29; r2–r8 2026-11-30)
+- Status: READY FOR INDEPENDENT DESIGN REVIEW (resubmitted after r8) — decisions proposed, not yet implemented; implementation belongs to WP-40-B1
 - Work package: DESIGN-EXTENT + DESIGN-SCENE (plan.md §10 execution queue, order #10)
-- Baseline: master `be78741f29e7c46ddca1fdc1a19d4ea7b47bb08b` (PR #58 merged at `20d6c81`, head `4d36eea`); review history on `design/extent-scene-contracts` (r2 `c15fac2`, r3 `f1437f8`, r4 `4b5a886`, r5 `1fbc3ce`, r6 `96b83f6`). All §2 code facts were re-verified at this SHA for r3, again for r6 (§16.4) and again for r7 (§17.3); r4–r7 changes are design-only.
+- Baseline: master `be78741f29e7c46ddca1fdc1a19d4ea7b47bb08b` (PR #58 merged at `20d6c81`, head `4d36eea`); R7 design HEAD `bafbcfbe90199d0de0a51f6c7207f8158bc02b50`; review history on `design/extent-scene-contracts` (r2 `c15fac2`, r3 `f1437f8`, r4 `4b5a886`, r5 `1fbc3ce`, r6 `96b83f6`, r7 `bafbcfb`; r8 is delivered on top of `bafbcfb`). All §2 code facts were re-verified at this SHA for r3, again for r6 (§16.4), again for r7 (§17.3) and again for r8 (§18.3); r4–r8 changes are design-only.
 - Depends on: PRA-01 Presentation Context & Immutable Scene Snapshot Contract V0.1; PRA-01 M1 Implementation Profile V1; Renderer Contract & Scene Model V0.1; PRODUCTION_RENDERER_ARCHITECTURE V0.2; Spatial Reference Ownership Contract V1; ME-05-04 V0.1; FOUNDATION-01 time-zero contract V1.0; DESIGN-EXTENT contract V0.1 (r7)
 - Companion contract: [DESIGN-EXTENT-contract-v0.1.md](DESIGN-EXTENT-contract-v0.1.md) — Map Space, Map Extent, the declared/undeclared extent state and the numeric model of precision are defined there and only referenced here
 
@@ -368,6 +368,8 @@ Rationale: scene content is a projection of Domain-validated, gate-proven formal
 | FontToken | string |
 | SceneAssemblerVersion | `i32 LE` |
 
+**Identity admission at the SCID/1 entry (r8 — R8-02/R8-04).** The `WorldStateRevision` row above consumes **only** the `MapInitialStateRevisionIdentity` held by `Evaluated`; the encoder never accepts a raw `Guid`, a string, or a UI/cache value as the authority. A null identity is rejected with a typed failure before any byte is emitted (SCN-045, SCN-055). Because the identity's construction entry is non-public (§6.2.1), there is no path from Presentation to a fabricated authoritative identity reaching the encoder. The `0x02` category byte, the `i32 LE` length prefix `0x24` and the 36-byte lowercase D-form text are **unchanged**: r8 moves no encoding byte and introduces no new GUID text format (SCN-056).
+
 **Integer and string conventions (r6 — SCN-R6-01).** All multi-byte integers in this schema are **signed two's-complement little-endian** (`i32` = 4 bytes, `i64` = 8 bytes); the flag/category fields are single raw bytes (`u8`, values `0x00`–`0x02`). The `string` rule is normative: `string` = `[i32 LE byte length][raw UTF-8 bytes]`, where
 
 - the length is the **UTF-8 byte count**, never a character (UTF-16 code unit or code point) count;
@@ -394,17 +396,21 @@ SHA-256 is computed over the entire stream including the header. This encoding i
 
 #### 6.2.1 Evaluated: authorization, type and consistency (SCN-R4-02)
 
-**Authorization source.** The `Evaluated` state for the content projection is minted **only by the Application boundary**, sourced verbatim from the authoritative, fail-closed read: `MapInitialStateService.ReadActiveState(projectId, mapId)` → `Snapshot.Revision.RevisionId`. Presentation never constructs one from a string, a query of its own, or a UI selection (the existing "Presentation must not become the authority" rule, unchanged).
+**Authorization source (r8 — R8-04).** The authoritative revision identity for the content projection is obtained **only** from the Application's authoritative, fail-closed read path: `MapInitialStateService.ReadActiveState(projectId, mapId)` → `Snapshot.Revision.RevisionId`; the Application boundary mints a `MapInitialStateRevisionIdentity` from that result through the non-public entry defined below (R8-02). Presentation receives that identity and wraps it into `WorldStateRevision.Evaluated` **as presentation state only** (R8-03); it never creates a GUID, generates a RevisionId, queries persistence, infers a revision, converts an arbitrary string into an authoritative identity, or constructs one from a UI selection or cache (the existing "Presentation must not become the authority" rule, unchanged in substance).
+
+**R8-01 — assembly ownership, verified from the project files.** `WorldView.Application.Abstractions` is **a namespace inside the `WorldView.Application` assembly**, not an independent assembly: `WorldView/src/WorldView.Application/Abstractions/*.cs` all declare `namespace WorldView.Application.Abstractions;` and there is no `WorldView.Application.Abstractions.csproj` in the solution (§18.3). The identity type is therefore held by the Application assembly that also owns the authoritative read path. `WorldView.Presentation.csproj` references `WorldView.Application.csproj`; `WorldView.Application.csproj` references only `WorldView.Domain.csproj`; `WorldView.Domain.csproj` references no project. No new dependency is introduced: the existing `Presentation → Application` direction is used as-is and no `Application → Presentation` reference is added; the identity stays in the Application-owned namespace, so the strict chain `Domain → Application → Presentation` is preserved (§18.3).
 
-**Typed identity — no strings.** A new Application-owned type replaces the raw string (r6 — EXT-R6-01: the type contract, its serialization call and the D-format facts are stated exactly; r7 — SCN-R6-F01: the type is a **sealed reference type**, replacing r6's `readonly record struct` — the type-shape rationale and admission rules follow the code block):
+**Typed identity — no strings, and no public construction (r6 — EXT-R6-01; r7 — SCN-R6-F01; r8 — R8-02).** A new Application-owned type replaces the raw string; its shape remains the r7 **sealed `record` reference type** (R7 conclusion 5), and r8 only moves its construction entry behind a non-public boundary. The type is a public result type for Presentation to **read and pass**, never to mint:
 
 ```csharp
-// WorldView.Application.Abstractions
+// Assembly: WorldView.Application
+// Namespace: WorldView.Application.Abstractions
 public sealed record MapInitialStateRevisionIdentity
 {
     public Guid Value { get; }
 
-    public MapInitialStateRevisionIdentity(Guid value)
+    // private: no outside caller, including any Presentation caller, can mint an identity.
+    private MapInitialStateRevisionIdentity(Guid value)
     {
         if (value == Guid.Empty)
             throw new ArgumentException(
@@ -414,11 +420,18 @@ public sealed record MapInitialStateRevisionIdentity
         Value = value;
     }
 
+    // internal, NOT public: the sole construction entry, callable only from the
+    // WorldView.Application assembly (and explicitly declared test friend assemblies).
+    internal static MapInitialStateRevisionIdentity FromAuthoritativeRevision(Guid revisionId)
+        => new(revisionId);
+
     public override string ToString() => Value.ToString("D");
 }
 ```
 
-**Type shape — why a sealed reference type (r7 — SCN-R6-F01).** r6's `readonly record struct` rejected `Guid.Empty` in its constructor — but a C# struct's `default` value never runs a user-defined constructor: `default(MapInitialStateRevisionIdentity)` would be an instance carrying `Guid.Empty`, indistinguishable at the type level from a legal value, whose `ToString()` is the perfectly formed 36-character text `"00000000-0000-0000-0000-000000000000"` — encoding silently, without any error, into a plausible-looking digest (the exact corruption this contract must make unreachable; verified: the struct's validating constructor really is bypassed by `default`, and `Guid.Empty.ToString("D")` really is that 36-character text). Both candidate shapes were evaluated:
+**Why this closes the R7 gap.** R7 fixed the *source* of the revision id in prose but exposed a `public` constructor, so any Presentation caller could call `new MapInitialStateRevisionIdentity(guid)` and the authority boundary existed only by convention. In r8 the constructor is `private` and the single factory is `internal`: CLR accessibility — not documentation — rejects Presentation callers. No public static factory is introduced (an `internal` factory is not a public API). There is no public constructor, no public static factory and no public `init` accessor on `Value`; a `with` expression can therefore never change the identity value, and cloning an already-received identity cannot introduce a different authoritative RevisionId. `internal` visibility is also granted to `WorldView.Application.Tests` and `WorldView.Desktop.Tests` by `WorldView.Application.csproj`; these are test-only friend grants, never a production Presentation path, and `WorldView.Presentation` is not a friend.
+
+**Type shape — why a sealed reference type (r7 — SCN-R6-F01; construction restricted in r8 — R8-02).** r6's `readonly record struct` rejected `Guid.Empty` in its constructor — but a C# struct's `default` value never runs a user-defined constructor: `default(MapInitialStateRevisionIdentity)` would be an instance carrying `Guid.Empty`, indistinguishable at the type level from a legal value, whose `ToString()` is the perfectly formed 36-character text `"00000000-0000-0000-0000-000000000000"` — encoding silently, without any error, into a plausible-looking digest (the exact corruption this contract must make unreachable; verified: the struct's validating constructor really is bypassed by `default`, and `Guid.Empty.ToString("D")` really is that 36-character text). Both candidate shapes were evaluated:
 
 | | Option B — r6's `readonly record struct` + `IsValid` + site checks | Option A — sealed `record` class (**chosen**) |
 |---|---|---|
@@ -428,16 +441,66 @@ public sealed record MapInitialStateRevisionIdentity
 | value semantics | built-in | preserved by `record` value equality; the identity is minted once per authoritative read (not per frame, not per item), so allocation cost is irrelevant |
 | dependency direction | unchanged (`WorldView.Application.Abstractions`; §15.4 evidence) | unchanged — same assembly home, same direction, no new project or abstraction |
 
-The sealed reference type is chosen: it is the simpler long-term shape and it removes, rather than manages, the coexistence of a legal value and an indistinguishable illegal one inside the same value type. (The struct + `IsValid` pattern remains correct elsewhere in the scene schema where a high-volume payload favors a struct — `SceneContentFingerprint`, §5.6 — and stays exactly as defined there.)
+The sealed reference type is chosen: it is the simpler long-term shape and it removes, rather than manages, the coexistence of a legal value and an indistinguishable illegal one inside the same value type. (The struct + `IsValid` pattern remains correct elsewhere in the scene schema where a high-volume payload favors a struct — `SceneContentFingerprint`, §5.6 — and stays exactly as defined there.) **r8 does not change the adopted shape**: the sealed `record` reference type, its record value equality and its D-format `ToString()` are retained (R7 conclusion 5); only the construction entry is restricted.
 
 **Admission rules — fail-closed at every entry (r7 — SCN-R6-F01).**
 
-- `Guid.Empty` is rejected by the constructor (typed argument exception): an empty identity can never be held by the type.
+- **Only the Application authority can mint (r8 — R8-02):** the constructor is `private` and the sole entry is `internal static FromAuthoritativeRevision`; Presentation has no accessible creation path. `Guid.Empty` is rejected at that entry (typed argument exception): an empty identity can never be held by the type.
 - `null` is not a valid instance: `WorldStateRevision.Evaluated`'s constructor takes a **non-null** identity and rejects `null` with a typed argument exception; the SCID encoding entry point likewise rejects a null identity and never encodes one — a null and a value never share an encoding.
 - No `default` instance can exist (the default of a reference type is `null`); the all-zero identity text `"00000000-0000-0000-0000-000000000000"` is unreachable from this type — there is no code path from the type to that encoding.
 - **Evaluated revisions never contain an invalid identity**: the `Evaluated` state holds only the constructor-validated, non-null type.
 - **The SCID canonicalizer never serializes an invalid identity**: the encoding consumes only the typed value — never a raw `Guid` or a string — so it cannot receive a value the type has not already validated; a null identity reaching the encoding entry is a typed failure, not an empty-string encoding.
 
+**R8-03 — `Evaluated` is a presentation-state wrapper, not an authority (r8).** `WorldStateRevision.Evaluated` stays in the Presentation assembly (`WorldView/src/WorldView.Presentation/Identity/WorldStateRevision.cs`) and remains part of the Presentation presentation-state model. Its complete responsibility set is:
+
+| `Evaluated` does | `Evaluated` does not |
+|---|---|
+| receive a valid `MapInitialStateRevisionIdentity` returned by the Application authority | create a GUID or generate a RevisionId |
+| reject `null` with a typed argument exception | query a database or any persistence API |
+| hold that identity for the lifetime of the presentation state | infer, guess or patch an authoritative revision |
+| provide the existing normalized identity text (`ToString()` → D form) to SCID/1 | convert an arbitrary string (UI selection, cache, user input) into an authoritative identity |
+
+**Creating the authoritative identity and wrapping presentation state are two different responsibilities.** The first happens once, in Application, from the authoritative read; the second happens in Presentation, from the already-validated object it received. The constructor signature change from `string RevisionIdentity` to `MapInitialStateRevisionIdentity RevisionIdentity` expresses exactly this split; it does not make Presentation an authority.
+
+**R8-04 — complete data flow (r8).** The contract fixes the following flow; every arrow is a constraint, not a suggestion:
+
+```text
+Application
+    |
+    v
+MapInitialStateService
+    |
+    v
+ReadActiveState(projectId, mapId)
+    |
+    v
+Snapshot.Revision.RevisionId
+    |
+    v
+MapInitialStateRevisionIdentity
+    |
+    | Application 创建（internal FromAuthoritativeRevision；非 public 入口）
+    v
+返回权威身份对象
+    |
+    v
+Presentation
+    |
+    v
+WorldStateRevision.Evaluated
+    |
+    v
+SCID/1 Canonicalizer
+    |
+    v
+Scene Assembly
+```
+
+- The sole authority for `RevisionId` is the Application's formal read result; Application mints the typed identity once from it (no `Guid.NewGuid()` anywhere in this flow).
+- Presentation must not create an identity from a UI selection, a cache, or any arbitrary string; it may only wrap the received object into `Evaluated`.
+- SCID/1 consumes only the validated identity carried by `Evaluated`; a null identity is a typed failure before any byte is emitted (SCN-045, SCN-055).
+- Record value equality of the identity is unchanged: two mintings of the same authoritative `RevisionId` compare equal (SCN-053).
+
 **Serialization form.** The type defines exactly one text form — the parameterless `ToString()`, which returns `Guid.ToString("D")`. Canonical serialization calls exactly that:
 
 ```csharp
@@ -451,7 +514,7 @@ The D-format text has these normative properties (r6 correction: r5's prose said
 - UTF-8 encoding of that text is **exactly 36 bytes** (ASCII), so the string's length prefix in any §6.2.3-family encoding is **36** for every revision identity;
 - implementations in other languages **must not** substitute a different GUID textual form (uppercase, `"N"`/`"B"`/`"P"` formats, or any locale variant) and **must not** change the 16-byte GUID byte order (§6.2.3) — either deviation changes the canonical bytes and therefore the fingerprints, and is a contract violation, not an alternative encoding.
 
-`WorldStateRevision.Evaluated`'s constructor changes from `string RevisionIdentity` to `MapInitialStateRevisionIdentity RevisionIdentity`, rejecting both `null` and an identity the type has already rejected (`null` is a typed argument exception at this entry too — r7 — SCN-R6-F01). The canonical encoding is **unchanged** — the canonicalizer writes the same UTF-8 `"D"`-format text (§2 item 5) — so `PresentationContextCanonicalizer` keeps schema version 1 and existing context-fingerprint vectors stay valid. The pinned SCID vectors already carry the 36-byte `"D"`-form with length prefix `0x24` (§15.2), which is exactly what this section pins; the r5 streams and digests are unaffected, and r7's type-shape change moves no byte (§17.2). The change is a constructor-signature change in unreleased code, permitted under plan.md §2.3.
+`WorldStateRevision.Evaluated`'s constructor changes from `string RevisionIdentity` to `MapInitialStateRevisionIdentity RevisionIdentity`, rejecting both `null` and an identity the type has already rejected (`null` is a typed argument exception at this entry too — r7 — SCN-R6-F01). The canonical encoding is **unchanged** — the canonicalizer writes the same UTF-8 `"D"`-format text (§2 item 5) — so `PresentationContextCanonicalizer` keeps schema version 1 and existing context-fingerprint vectors stay valid. The pinned SCID vectors already carry the 36-byte `"D"`-form with length prefix `0x24` (§15.2), which is exactly what this section pins; the r5 streams and digests are unaffected, r7's type-shape change moves no byte (§17.2), and r8's construction-boundary change likewise moves no byte (§18.3): the `Evaluated` constructor only wraps the Application-supplied identity, it does not mint one. The change is a constructor-signature change in unreleased code, permitted under plan.md §2.3.
 
 **Consistency verification.** The content projection result carries the identity it was computed for; the assembler validates (rule S3) that (a) the result's identity equals the expected context identity and (b) **every content item's `SceneItemSource.RevisionId` equals `identity.Value`** — a per-item cross-check, not just an envelope check. An invalid identity (null or empty) can reach none of these checkpoints: it is rejected at the Application boundary's minting entry, at `Evaluated`'s constructor and at the SCID encoding entry (§6.2.1 admission rules) — fail-closed, never silently encoded as the all-zero GUID.
 
@@ -580,6 +643,11 @@ The D-format text has these normative properties (r6 correction: r5's prose said
 | **SCN-049** | SCID/1 strict encoding (r7 — SCN-R6-F02) | unpaired high surrogate `U+D800`; unpaired low surrogate `U+DC00` | both rejected with a typed failure before any byte is emitted; no `U+FFFD` substitution (the lossy default fallback is not used); the emitted stream never contains `EF BF BD` from substitution |
 | **SCN-050** | SCID/1 normalization / case neutrality (r7 — SCN-R6-F02) | NFC `U+00E9` vs NFD `e`+`U+0301`; `A` vs `a` | no normalization, no folding: 2 bytes vs 3 bytes, different streams, different digests; different identities by contract |
 | **SCN-051** | SCID/1 boundary with ContextFingerprint schema 1 (r7 — SCN-R6-F02) | existing canonicalizer streams re-encoded through the shared field conventions; §5.6 content encoding exercised | ContextFingerprint streams and digests unchanged (including SCID-V1's gen-7/gen-8 relation, §15.2); canonicalizer schema stays 1; the 65,535-byte bound is not applied to §5.6 count fields |
+| **SCN-052** | Identity construction authority (r8 — R8-01/R8-02; test contract A) | reflection/compile probes from a Presentation caller: `new MapInitialStateRevisionIdentity(guid)`, any public static factory, any public `init` accessor; inspect the type's declaring `Assembly` | no public constructor and no public static factory exist on the identity type; construction from Presentation fails to compile; `Value` has no public `init`; the type's assembly is `WorldView.Application` while `WorldStateRevision` is in `WorldView.Presentation` |
+| **SCN-053** | Application authoritative minting (r8 — R8-02/R8-04; test contract A) | drive the Application authority path for a known active state: `ReadActiveState(...)` → `Snapshot.Revision.RevisionId` → `FromAuthoritativeRevision`; mint twice for the same revision | the returned identity's `Value` equals the authoritative `RevisionId` exactly; the two mintings are value-equal (record equality); no GUID is generated by Presentation; no other production call site of the internal factory exists (§6.2.1) |
+| **SCN-054** | Dependency direction and assembly ownership (r8 — R8-01; test contract D) | architecture test over csproj ProjectReferences and compiled assembly references | `Domain → Application → Presentation` holds; no `Application → Presentation` reference exists; the identity's namespace is `WorldView.Application.Abstractions` inside the `WorldView.Application` assembly — not Presentation, not a separate Abstractions assembly |
+| **SCN-055** | No empty/forged identity can reach a legal SCID (r8 — R8-02/R8-03; test contract B) | `Guid.Empty` through the internal factory; `Evaluated(null)`; a null identity to the SCID entry; an arbitrary string/GUID from a UI selection offered to `Evaluated` | typed rejection at every attempt; the text `"00000000-0000-0000-0000-000000000000"` reaches no stream; no public API converts an arbitrary string into an authoritative identity; complements SCN-044/045 |
+| **SCN-056** | Encoding compatibility after the boundary change (r8 — R8-02; test contract C) | re-encode SCID-V1…V4 and recompute digests; re-check the ContextFingerprint schema 1 vectors and SCN-V1…V3; reflect `ToString()` | SCID-V1…V4 byte streams and SHA-256 digests byte-identical to §15.2 (151/151/111/186 bytes); ContextFingerprint schema 1 streams/digests unchanged; SCN-V1…V3 unchanged; `ToString()` remains the lowercase 36-character D form; no new GUID text format is introduced |
 
 ## 11. Non-goals
 
@@ -594,7 +662,7 @@ The D-format text has these normative properties (r6 correction: r5's prose said
 
 ## 12. Downstream implementation dependencies
 
-1. **WP-40-B1** implements this schema: Presentation value types (§5), the content projection subsystem fed by the active-revision read path, the **Application boundary extension that mints `MapInitialStateRevisionIdentity` from `ReadActiveState`** and passes it into the context (§6.2.1), the assembler extension with the content-identity checks (§6.1–§6.2), and the renderer content path in `MapSceneRenderer` (binary64 camera transform → pixel-space backend conversion → Skia), plus SCN-001…051 evidence and Windows/macOS runs — including the pinned-vector fixtures SCN-019/040 and SCID-V1…4 (§15.2). **Hard precondition (r5 — SCN-R5-02): WP-40-B1 must not start until the M1 Profile §3.2 minimal amendment (§14.3 Note 1) has been applied to the M1 Profile and passed independent review.** That amendment is PROPOSED — NOT APPLIED as of this revision.
+1. **WP-40-B1** implements this schema: Presentation value types (§5), the content projection subsystem fed by the active-revision read path, the **Application boundary extension that mints `MapInitialStateRevisionIdentity` from `ReadActiveState` through the non-public Application-assembly entry fixed in §6.2.1 (r8)** and passes it into the context (§6.2.1), the assembler extension with the content-identity checks (§6.1–§6.2), and the renderer content path in `MapSceneRenderer` (binary64 camera transform → pixel-space backend conversion → Skia), plus SCN-001…056 evidence and Windows/macOS runs — including the pinned-vector fixtures SCN-019/040 and SCID-V1…4 (§15.2). **Hard precondition (r5 — SCN-R5-02): WP-40-B1 must not start until the M1 Profile §3.2 minimal amendment (§14.3 Note 1) has been applied to the M1 Profile and passed independent review.** That amendment is PROPOSED — NOT APPLIED as of this revision.
 2. **PRA-03** consumes both bounds per item (culling/pick → `RenderBounds`; snap/geometry/measurement → `GeometryBounds`) and stable IDs; hit-test results map back through `SceneItemSource` to Domain identities.
 3. **PRA-04** consumes item layer/order for label-pass integration and is the first likely viewport-dependent subsystem (rule S5 + §14.4 amendment).
 4. **PRA-05** consumes (layer, kind, style) grouping keys, bounds and `ContentFingerprint` for batching/chunks/resource caches; logical order remains authoritative.
@@ -650,11 +718,11 @@ The work-package task statement requires decision records D1–D6. D1, D2, D3 an
 
 ### 14.3 Parent-contract amendment notes (PROPOSED — NOT APPLIED)
 
-> **Hard precondition (r5 — SCN-R5-02):** Note 1 below is a **blocking upstream dependency of WP-40-B1**. WP-40-B1 must not start until the M1 Profile carries this amendment and it has passed independent review. Its presence in this contract does not make it applied; the M1 Profile itself remains the evidence of application. The amendment text must establish, at minimum: `NotEvaluated` remains restricted to the blank-scene path; `Evaluated` is minted only by Application from the authoritative `MapInitialStateService.ReadActiveState` result; the typed revision identity's assembly home (evidence in §15.4: `WorldView.Application.Abstractions`); Presentation never constructs an `Evaluated` identity; and the content-scene assembler's admission rules (§6.2.1's table).
+> **Hard precondition (r5 — SCN-R5-02):** Note 1 below is a **blocking upstream dependency of WP-40-B1**. WP-40-B1 must not start until the M1 Profile carries this amendment and it has passed independent review. Its presence in this contract does not make it applied; the M1 Profile itself remains the evidence of application. The amendment text must establish, at minimum: `NotEvaluated` remains restricted to the blank-scene path; the authoritative identity is minted only by Application from the authoritative `MapInitialStateService.ReadActiveState` result and is wrapped into `Evaluated` as Presentation presentation state (r8 — R8-03); the typed revision identity's assembly home and non-public construction entry (evidence in §15.4 and §6.2.1: `WorldView.Application.Abstractions` inside `WorldView.Application`); Presentation never creates or mints the authoritative identity; and the content-scene assembler's admission rules (§6.2.1's table).
 
 **Note 1 — M1 Profile §3.2 (WorldStateRevision).** Proposed addition at the end of §3.2, as a new numbered rule after rule 6:
 
-> 7. The content-projection work package (DESIGN-SCENE §6.2) is authorized to construct `Evaluated` for time-zero content scenes. The authorization source is the Application boundary only: it mints a `MapInitialStateRevisionIdentity` from the authoritative `MapInitialStateService.ReadActiveState` result and passes it into the Presentation context. Presentation code never constructs an `Evaluated` state itself. M1's blank-scene path continues to use `NotEvaluated` and is unchanged; rule 2's serialization distinctions continue to apply (`Evaluated` remains distinguishable from `NotEvaluated` in the canonical encoding, whose schema stays 1).
+> 7. The content-projection work package (DESIGN-SCENE §6.2) is authorized to construct `Evaluated` for time-zero content scenes. The authorization source is the Application boundary only: it mints a `MapInitialStateRevisionIdentity` from the authoritative `MapInitialStateService.ReadActiveState` result through the identity's non-public Application-assembly entry (DESIGN-SCENE §6.2.1, r8) and passes it into the Presentation context. Presentation may only **wrap** that Application-supplied identity into the `Evaluated` presentation-state model; it never creates a GUID, generates a RevisionId, queries persistence, infers a revision, or converts an arbitrary string into an authoritative identity. M1's blank-scene path continues to use `NotEvaluated` and is unchanged; rule 2's serialization distinctions continue to apply (`Evaluated` remains distinguishable from `NotEvaluated` in the canonical encoding, whose schema stays 1).
 
 **Note 2 — PRA-01 V0.1.** No text change is required in V1: the context field semantics (§2.1), the never-relabel rule (§3.2), fail-closed assembly (§5.2) and atomic publication (§6.2) all remain exactly as written; this contract only adds assembly-time validity checks and defines when requests are issued. The following minimal amendment is **drafted for the future package that first introduces viewport-dependent subsystem outputs** (PRA-04 or PRA-05), to be applied there, not now — proposed addition to PRA-01 §5.2:
 
@@ -666,7 +734,7 @@ The work-package task statement requires decision records D1–D6. D1, D2, D3 an
 |---|---|---|
 | Result reuse across generations (rule S5 mechanism + Note 2) | No viewport-dependent subsystem exists yet; building the mechanism now would be speculative | The first such package (PRA-04 or PRA-05), applying the §14.3 amendment |
 | Per-item degradation policy for invalid items | Needs evidence from real content after WP-40-B1 | After WP-40-B1 |
-| Application boundary shape around `MapInitialStateRevisionIdentity` | The type and minting source are fixed here; the exact use-case plumbing belongs to WP-40-B1's design | WP-40-B1 |
+| Application boundary shape around `MapInitialStateRevisionIdentity` | **Narrowed in r8 (R8-01/R8-02):** the assembly home, the non-public creation entry and the authoritative read path are now fixed here (§6.2.1, §18); only the surrounding use-case plumbing (which use case calls the authority, how the result travels in the context) is left open | WP-40-B1 (plumbing only) |
 | Applying the parent-contract notes | **Note 1 is a WP-40-B1 hard precondition (r5)**: it must be applied to the M1 Profile and independently reviewed before WP-40-B1 starts; Note 2 only by the first viewport-dependent package | Product owner's go-ahead, then the M1 Profile amendment + review |
 | FNV-1a hash constant/offset basis pinning | **Resolved in r5 (§15.3)**: FNV-1a 64 (offset `0xCBF29CE484222325`, prime `0x100000001B3`) over the 32-byte digest; fold = `u32(h ^ (h >> 32))`; pinned vector for SCN-V1's digest: FNV-64 = `0x8CD347210527CC3D`, folded u32 = `0x89F48B1C` (int32 `-1980462308`) | Closed; fixture corpus adopts the pinned values |
 
@@ -728,7 +796,7 @@ Verified from the repository's project files and type definitions — not inferr
 | Where is `PresentationContext` defined? | `WorldView/src/WorldView.Presentation/Identity/PresentationContext.cs` — same assembly. |
 | Where is `PresentationContextCanonicalizer` defined, and what does it write? | `WorldView/src/WorldView.Presentation/Identity/PresentationContextCanonicalizer.cs` — same assembly, `internal static`, schema `SchemaVersion = 1`. Its `WriteString` writes `[int32 LE byte length][UTF-8 bytes]`; integers are written as `int32`/`int64` LE via explicit byte loops; Guids via `Guid.ToByteArray()`. These are the encodings §6.2.3 reuses field-for-field. |
 | Where do `WorldView.Application.Abstractions` types physically live? | In the **WorldView.Application** project: `WorldView/src/WorldView.Application/Abstractions/*.cs` (`IAssetStore.cs`, `IPackageDatabaseFactory.cs`, `IRecentProjectsStore.cs`, `IMapQueryService.cs` — which defines `ValidatedWorkspaceContext` —, …). `PresentationContextFactory` already consumes `ValidatedWorkspaceContext` from that namespace (`using WorldView.Application.Abstractions;`), so the Presentation → Application.Abstractions direction is exercised by shipped code today. |
-| Where does `MapInitialStateRevisionIdentity` live today? | **Nowhere** — a full-source search at master `be78741` finds no such type. It is introduced by this contract (§6.2.1) as a design proposal, to be added under `WorldView/src/WorldView.Application/Abstractions/`. |
+| Where does `MapInitialStateRevisionIdentity` live today? | **Nowhere** — a full-source search at master `be78741` finds no such type. It is introduced by this contract (§6.2.1) as a design proposal, to be added under `WorldView/src/WorldView.Application/Abstractions/`. r8 keeps this home and fixes the construction entry as non-public (§6.2.1). |
 | Who is the revision-identity authority? | `MapInitialStateService.ReadActiveState(database, projectId, mapId)` is **Domain** code (`WorldView/src/WorldView.Domain/Objects/MapInitialStateService.cs`), fail-closed and fingerprint-verified, returning the active revision's identity (`Snapshot.Revision.RevisionId`). Application use cases already call it (e.g. `WorldView/src/WorldView.Application/UseCases/AuthorFirstSliceGeometryUseCase.cs`). The Application boundary therefore mints the typed identity from the Domain's authoritative read; Presentation never constructs, guesses or infers one — it only receives it through the context (§6.2.1). |
 | Project references | `WorldView/src/WorldView.Presentation/WorldView.Presentation.csproj`: `<ProjectReference Include="..\WorldView.Application\WorldView.Application.csproj" />` (its header comment states Presentation consumes only Application-provided, Domain-validated context). `WorldView/src/WorldView.Application/WorldView.Application.csproj`: only `<ProjectReference Include="..\WorldView.Domain\WorldView.Domain.csproj" />` (plus NuGet packages; no Presentation reference). `WorldView/src/WorldView.Domain/WorldView.Domain.csproj`: no ProjectReference at all. |
 | Reverse dependency / cycle? | None: Application's csproj contains no reference to Presentation; Domain references no project. The graph is the strict chain `Domain ← Application ← Presentation` (with Presentation's consumers in Desktop, outside these three). Adding `MapInitialStateRevisionIdentity` to `WorldView.Application.Abstractions` keeps the graph acyclic. |
@@ -813,7 +881,7 @@ Performed for this revision by independent computations outside the fixture corp
 Re-read from the repository's project files and type definitions at the r7 working tree (same master baseline `be78741`):
 
 - `WorldStateRevision` — `WorldView/src/WorldView.Presentation/Identity/WorldStateRevision.cs` (assembly WorldView.Presentation): `Evaluated` still carries `string RevisionIdentity` with a `IsNullOrWhiteSpace` rejection; the typed identity remains this contract's proposal (§6.2.1), now shaped as a sealed record class.
-- `MapInitialStateRevisionIdentity` — still absent from the entire source tree (full-source search); to be added under `WorldView/src/WorldView.Application/Abstractions/` (unchanged home; the struct → class change does not move the assembly).
+- `MapInitialStateRevisionIdentity` — still absent from the entire source tree (full-source search); to be added under `WorldView/src/WorldView.Application/Abstractions/` (unchanged home; the struct → class change does not move the assembly). r8 restricts the creation entry to the Application assembly (§6.2.1) without moving the type.
 - `PresentationContextCanonicalizer` — `WorldView/src/WorldView.Presentation/Identity/PresentationContextCanonicalizer.cs`, `internal static`, `SchemaVersion = 1`; `WriteString` writes `[int32 LE byte length][UTF-8 bytes]` via `Encoding.UTF8.GetBytes` (the default, non-strict encoding instance — the exact fact SCN-R6-F02 addresses); integers via explicit `int32`/`int64` LE byte loops; Guids via `Guid.ToByteArray()`.
 - Project references: `WorldView.Presentation.csproj` → `WorldView.Application.csproj` (single ProjectReference); `WorldView.Application.csproj` → `WorldView.Domain.csproj` only (plus NuGet packages); `WorldView.Domain.csproj` — no ProjectReference at all. The chain is the strict `Domain ← Application ← Presentation`; Application is the revision-identity authority boundary (minting from Domain's `MapInitialStateService.ReadActiveState`, `WorldView/src/WorldView.Domain/Objects/MapInitialStateService.cs`); Presentation only receives. **No new project, no abstraction layer, no cycle, no reverse dependency** — unchanged by r7.
 
@@ -830,3 +898,51 @@ Re-read from the repository's project files and type definitions at the r7 worki
 ### 17.5 r7 open items
 
 Carried unchanged from §16.4: the M1 Profile §3.2 amendment (PROPOSED — NOT APPLIED; WP-40-B1 hard precondition — unchanged by r7 and still unapplied), cross-platform `Guid.ToByteArray()` stability, result reuse across generations (rule S5 + Note 2), per-item degradation policy, and WP-40-B1's application plumbing for the identity type (whose proposed shape is now the sealed record class of §6.2.1). Nothing new is opened by r7; no parent-contract text is modified by this revision; no ContextFingerprint or SCID vector changes.
+
+## 18. r8 revision history and review response
+
+### 18.1 Response to the R7 independent design review (R8-01…R8-04)
+
+| Review item | Finding | Disposition |
+|---|---|---|
+| **R8-01** | R7 asserted the identity type's home and dependency direction without establishing that the creation right belongs to the Application assembly; if `WorldView.Application.Abstractions` were a separate assembly, a non-public construction entry in Application could be inaccessible. | Verified from the actual project files: `WorldView.Application.Abstractions` is a **namespace inside the `WorldView.Application` assembly** (no separate csproj; every file under `Abstractions/` declares that namespace). The identity type stays public in that assembly; its construction entry is non-public, so the Application assembly owns creation. ProjectReferences are `Presentation → Application → Domain`, Domain has none; no `Application → Presentation` reference is introduced (§6.2.1, §18.3). |
+| **R8-02** | R7's `public MapInitialStateRevisionIdentity(Guid value)` let any Presentation caller fabricate an authoritative identity; the "Application authority" was only a documentation convention. | The constructor becomes `private` and the single entry `internal static FromAuthoritativeRevision(Guid)` (§6.2.1). CLR accessibility rejects Presentation callers; no public factory is introduced; `Guid.Empty` is still rejected at the entry, `null` is rejected at `Evaluated` and SCID entries, record value equality and the D-format `ToString()` are unchanged. SCN-052/053/055 added. |
+| **R8-03** | R7 did not separate "create the authoritative identity" from "wrap presentation state", leaving `Evaluated`'s responsibilities ambiguous (and Note 1 appeared to forbid Presentation from constructing `Evaluated` at all). | §6.2.1 now states the complete responsibility table: `Evaluated` is a Presentation presentation-state wrapper — receives the Application identity, rejects `null`, holds it, supplies the existing text to SCID/1; it creates no GUID, generates no RevisionId, queries no persistence, infers no revision and converts no arbitrary string. §14.3 Note 1 is corrected to the same split. |
+| **R8-04** | R7 named the authority but did not fix the end-to-end flow from the authoritative read to scene assembly. | §6.2.1 pins the complete `Application → MapInitialStateService → ReadActiveState → Snapshot.Revision.RevisionId → identity → Presentation → Evaluated → SCID/1 → Scene Assembly` flow with normative bullets; SCN-053/054/056 verify it. |
+
+### 18.2 Permission matrix and preserved R7 conclusions
+
+| Capability | Application authoritative path | Other Application code | Presentation | Outside caller |
+|---|---|---|---|---|
+| Mint a new identity from a `Guid` | ✅ sole production call site via `internal FromAuthoritativeRevision` | technically inside the same assembly; constrained by the architecture test (SCN-053) | ❌ no accessible constructor or factory | ❌ |
+| Read `Value` / `ToString()` | ✅ | ✅ | ✅ public result type | ✅ |
+| Wrap into `WorldStateRevision.Evaluated` | n/a | n/a | ✅ only from an Application-supplied identity | ❌ |
+| Convert an arbitrary string into an authoritative identity | ❌ | ❌ | ❌ | ❌ |
+| Feed SCID/1 | ✅ through the context | ✅ through the context | ✅ through a validated `Evaluated` identity only | ❌ |
+
+The CLR-enforced boundary is the `WorldView.Application` assembly; a stricter per-method boundary would require a new assembly, which the verified single-assembly structure makes unnecessary. Within that assembly the sole production minting site is the authoritative read path, locked by SCN-053. All ten R7 conclusions of the work package are preserved: no p-grid requirement on Extent boundaries; `s* = q` NoWarning; `s* > q` Warning; exact integer/rational advisory arithmetic; sealed record reference identity; strict UTF-8; 1…65,535-byte SCID length; no normalization/case folding; the 65,535-byte bound not touching ContextFingerprint schema 1; and unchanged SCID/SCN vectors and digests. R8 changes none of them.
+
+### 18.3 Verification evidence added in r8
+
+1. **Git baseline (re-verified at start, not assumed):** `git fetch origin --prune`; design branch `HEAD` = `origin/design/extent-scene-contracts` = `bafbcfbe90199d0de0a51f6c7207f8158bc02b50` (R7); local and remote `master` = `be78741f29e7c46ddca1fdc1a19d4ea7b47bb08b`; `git merge-base HEAD master` = `be78741…`, so master has not moved since the branch point; `git diff master..HEAD` contains only the two design documents; `git diff HEAD` for tracked files is empty; `plan.md` is unchanged from master and from R7. The only untracked items are `.workbuddy/`, `crash-stderr.log` and `desktop-run-stderr.log` — untouched by this work package.
+2. **Assembly facts (read from project files, not namespace inference):** `WorldView/src/WorldView.Application/WorldView.Application.csproj` references only `..\WorldView.Domain\WorldView.Domain.csproj` and declares `InternalsVisibleTo` for `WorldView.Application.Tests` and `WorldView.Desktop.Tests` only; `WorldView/src/WorldView.Presentation/WorldView.Presentation.csproj` references only `..\WorldView.Application\WorldView.Application.csproj` and declares `InternalsVisibleTo` for `WorldView.Presentation.Tests`; `WorldView/src/WorldView.Domain/WorldView.Domain.csproj` has no ProjectReference. All 12 files in `WorldView/src/WorldView.Application/Abstractions/` declare `namespace WorldView.Application.Abstractions;`; no `WorldView.Application.Abstractions.csproj` exists. `WorldStateRevision.cs` is in `WorldView/src/WorldView.Presentation/Identity/` and still carries `string RevisionIdentity` with a whitespace check at master. `MapInitialStateService.ReadActiveState` is in `WorldView/src/WorldView.Domain/Objects/MapInitialStateService.cs`, returning `MapInitialStateRevisionState` whose `Snapshot.Revision.RevisionId` is the authority; no `MapInitialStateRevisionIdentity` exists anywhere in the source tree.
+3. **Vector preservation:** the four published SCID hex streams were parsed from §15.2 and independently hashed (SHA-256) outside the fixture corpus: lengths 151/151/111/186 and digests `239e8413…`, `a11b2982…`, `d9f3b305…`, `0908b9d3…` all match (full values in the delivery report). SCID-V1 contains the `0x02` Evaluated category, `i32 LE` prefix `0x24` and the 36-byte ASCII payload `aabbccdd-eeff-0011-2233-445566778899`. No line of §15.2 (SCID vectors) or §5.6/§15.3 (SCN vectors) is edited by r8; §6.2.3's field encodings are untouched, so the gen-7/gen-8 ContextFingerprint relation of schema 1 is unchanged.
+4. **No production code was modified:** the r8 diff lists only `DESIGN-SCENE-contract-v0.1.md` plus the delivery report; the Windows/macOS Debug/Release fixture runs remain WP-40-B1's platform gate and were not executed in this design-only revision.
+
+### 18.4 Changes from r7 to r8
+
+| Area | r7 | r8 |
+|---|---|---|
+| Identity type shape | sealed `record` reference type, `Guid.Empty` rejected by a **public** constructor | same shape and validation; constructor `private`, single `internal static FromAuthoritativeRevision` entry (§6.2.1) |
+| Creation authority | stated in prose as "Application boundary" | enforced by CLR accessibility at the `WorldView.Application` assembly boundary + SCN-052/053 (§6.2.1) |
+| `Evaluated` responsibility | implicit; Note 1 said Presentation "never constructs an `Evaluated` state itself" | explicit responsibility table: wrap only, never mint (§6.2.1, §14.3) |
+| Authority-to-scene flow | named source only | full pinned flow with four normative bullets (§6.2.1) |
+| Test contract | SCN-001…051 | + SCN-052…056 (creation permission, minting path, dependency direction, no empty/forged identity, encoding compatibility) |
+| Vectors / encodings | unchanged | unchanged; independently re-hashed (§18.3) |
+| Sections revised | — | header, §6.2.1, §6.2.3, §10, §12 item 1, §14.3, §14.4, §15.4, §17.3, new §18 — each directly required by R8-01…R8-04; the EXTENT contract is untouched |
+
+### 18.5 r8 open items and sign-off
+
+Carried unchanged: the M1 Profile §3.2 amendment remains **PROPOSED — NOT APPLIED** and a WP-40-B1 hard precondition; cross-platform `Guid.ToByteArray()` stability awaits the fixture runs; result reuse across generations (rule S5 + §14.3 Note 2) belongs to the first viewport-dependent package; per-item degradation policy awaits real content. Narrowed, not newly opened: WP-40-B1's "application plumbing" item now covers only use-case wiring — the identity's home, creation entry and authority path are fixed by r8. No parent contract is modified; no new contradiction is introduced; the modification scope is limited to the SCENE contract plus the required delivery report.
+
+**r8 status: READY FOR INDEPENDENT REVIEW.** WP-40-B1 remains unapproved.
```

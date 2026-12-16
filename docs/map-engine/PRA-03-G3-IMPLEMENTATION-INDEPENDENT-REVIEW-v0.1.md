# PRA-03 G3 Implementation — Independent Review V0.1

- Date: 2026-12-16
- Reviewed head: `impl/pra-03-g3-hit-testing-v0.1` @ `dc220fd411e0418130ac2c2b7c04bf97524bb7b9` (base `f00fc9cb`)
- Reviewer: fresh-eyes independent review (did not participate in the implementation; read-only)
- Verdict: **PASS-with-notes** — no P1/P2 blocking findings; 8 P3 notes (F-01…F-08)
- Reviewer's own independent re-verification on this HEAD: Windows Debug 2232/2232, Windows Release 2228/2228, both exit 0

## 1. Reviewer's findings (verbatim structure; dispositions added)

| 编号 | 严重级 | 位置 | 问题描述 | 处置 |
|---|---|---|---|---|
| F-01 | P3 | `SceneHitTestPolygonTests.cs:114` | 死断言（`\|\| true` 恒真且重复评估） | **已修复**（本次提交）：死断言已删除；真实断言由后续行承担 |
| F-02 | P3 | `MapSceneRendererHitPixelCrossCheckTests.cs` | 像素矩阵窄于 V0.1 §12.6 最小表：缺 P3 三级嵌套、P6/P12 边界 stroke 带、L4 端帽像素；coordinate-narrowing/subpixel 夹具缺 | **部分修复**（本次提交）：补三级嵌套 fill/洞/fill、多边形边界 stroke 带（洞内带内/带外对账）、line 端帽圆盘（帽内 Exact/帽外 Near）三个夹具；解析语义本已由 Presentation oracle 测试覆盖。剩余的 coordinate-narrowing 与 representative-subpixel 专项像素夹具留作后续小任务（对称配对样本已提供最低限的边界内外对账） |
| F-03 | P3 | 实现报告 §7 | 光栅证据未记录 platform/runtime/Skia context | **已修复**（本次提交）：报告 §7 补记 SkiaSharp 3.119.4（经 Avalonia 12.1.6 依赖链）/ .NET 11 (net11.0) / Windows x64 / SKImageInfo Bgra8888 Premul CPU 软件光栅 |
| F-04 | P3 | 实现报告 §2/§8 | 缺实现后 CI run ID（仅有实现前基线 CI 与本地运行） | **推送后回填**（实现者修正：PR/CI 创建经三条路径实测均 HTTP 403 访问受限——约束已验证属实；分支已推送，docs-only 记录提交后 tip 见实现报告 §10.1；产品所有者从 compare URL 开启 PR 后 `pull_request` CI run ID 回填于实现报告 §10） |
| F-05 | P3 | V0.1 §11.2 `SceneHitTestSnapshotStalenessTests.cs` 无对应文件 | 身份/陈旧语义已由 `ViewportHitTestFrameTests` 覆盖；G3 禁 UI 接线，§9.5 消费端拒绝无法端到端演练 | **已记录**（本次提交）：实现报告 §11 明示文件计划偏差与理由（A′ 同步捕获下 §9.5 校验按构造成立；结果携带完整身份三元组） |
| F-06 | P3 | `ViewportHitTest.cs:80–84` | demo 帧 ⇒ `InvalidFrameFields` 是实现侧扩展（设计未提及 DemoScene）；行为正确且 fail-closed | **已记录**（本次提交）：实现报告 §11 载明，建议未来以契约备注形式补录（产品所有者权限） |
| F-07 | P3 | `SceneHitTestNumericExtremeTests.cs:127–128` | N9 伴随探针断言界（1e-9 相对）比 ulp 分析界（~2e-8）更紧 | **已修复**（本次提交）：放宽至 1e-8·1e300 并改注为分析界（ulp(1.7e308)/2 ≈ 1e292） |
| F-08 | P3（提交产品所有者） | 设计文本 | V0.3 §10.5 N4（字面输入 d=1e-10 < r=1.25 ⇒ 闭区间规则必然 Exact，"NoHit; d = 1e-10 > r" 为假）与 N7（T=6 时 binary64 将 MaxValue+6 吸收回 MaxValue，"P.X + lx 溢出" 为假）两处印刷算术与自身输入矛盾 | **已记录，不改设计**：实现以远点探针/溢出容差保留向量意图并显式记录（实现报告 §11 勘误清单）；版本化设计勘误属产品所有者权限，实现无权静默改约 |

## 2. Reviewer's acceptance-criteria checklist (task §7.1–7.13) — 全部满足

| # | 标准 | 判定 |
|---|---|---|
| 1 | Point/Line/Polygon footprint 符合 V0.3 与真实 Renderer 语义 | 满足（六行表逐行核对；`TryConvertDeviceLength` 与 `DevicePixel.TryFromMapLength` 逐行同构 + 252 例等价矩阵；另加 3 个独立像素夹具，矩阵本身未扩容） |
| 2 | Exact/Near/NoHit/Indeterminate 无歧义；失败绝不转 NoHit | 满足（护栏 + NaN 安全累加 + Aggregate 传播 + 注入失败测试） |
| 3 | 每 Item 一候选；证据全留；代表与全序确定 | 满足（比较器键序与 §2.4/§3 逐键一致；重复 ItemId 防御抛出） |
| 4 | Snapshot 引用 + ContentIdentity + ViewportGeneration 一致校验 | 满足 |
| 5 | D-1/D-2/D-3 精确实现 | 满足 |
| 6 | 容差逻辑像素、缩放稳定 | 满足（zoom 1/2 × RS 1/2 组合） |
| 7 | 独立 oracle 零分歧 | 满足（900 例固定种子 + Oracle 4 全枚举，零分歧；oracle 不调用生产评估代码） |
| 8 | 像素交叉验证含 hairline 与半径下溢 | 满足（hairline 与 N-04 钉扎均在；覆盖面缺口见 F-02 处置） |
| 9 | N-01/N-02 界强制或 fail closed | 满足（操作数界 + 半径/宽度长度项 + 裕度护栏 + beyond-Domain-A 夹具） |
| 10 | 无禁改缝/依赖/持久化/UI/G4/G5 | 满足（diff 名称核验；BigInteger 为 BCL） |
| 11 | Windows Debug/Release 全绿于实现 HEAD | 满足（实现侧与评审人独立复跑均 2232/2228 全绿） |
| 12 | fresh-clone 独立评审 PASS 且阻断项闭合 | 满足（本评审 PASS-with-notes，无阻断项） |
| 13 | 报告记录 SHA/文件/测试数/CI/局限/评审证据 | 满足（本文件 + 实现报告修订后补齐 CI run ID） |

## 3. Reviewer's independent verifications (recorded verbatim from the review)

1. 交叉约定手算（A=(0,0), B=(10,10): P=(3,5) 计入 / P=(7,5) 不计）重证成立；`x* > P.X ⇔ sign(cross) = sign(Δy)` 推导重证。
2. 蝶形环按生产半开约定逐边重算：P=(1,2) 3 次交叉（内）、(3,2) 1 次（内）、(5,2) 0 次（外）、(−1,2) 4 次（外）——与自检断言逐一吻合。
3. N2 缩放核心 d′ = 5·2⁻¹⁰²⁴ 精确、重缩放为 5 ⇒ Near 距 3；旧 NaN 缺陷路径已封死。
4. N3：5 + 2⁻¹⁰⁷⁰ 舍回 5.0 ⇒ 零长段 ⇒ Near 0.75 ✓。
5. N9 主探针重缩放 +∞ ⇒ 可证 NoHit；N5 窗口 8.99×10⁷ 与勘误值一致。
6. N1 三角形 y=0 处张成 ±0.75e308 ⇒ (0,0) 在内 ⇒ Exact ✓。
7. 排序键序逐键核对 = §3（含「键 3 先于键 4」的测试钉扎）；代表选择四键一致。
8. `ExactScaledInteger` 的 normal/subnormal 分解独立验算；过滤阈值结构与 §10.2 条目 5 一致；N-03 纪律成立。
9. hairline 加压验证：解析带可达时项必在候选集；ε_AA 下溢时 zoom·RS 次正常 ⇒ h = +∞ ⇒ `NumericallyUnsafe` ⇒ 整查询 fail closed——**不存在假 NoHit 窗口**。
10. 渲染器镜像逐条对照（demo 早退、整帧 AOORE、帧守卫、绘制序、EvenOdd 与 <3 环跳过、fill/stroke 条件、point 三段）；`CaptureFrame` 唯一捕获点。
11. 全量测试独立复跑全绿（该 HEAD）。

## 4. Post-review fixes (this commit)

- F-01 dead assertion removed; F-07 tolerance widened with corrected comment; F-02 three pixel fixtures added (three-level nest / boundary stroke band / line cap disc).
- F-03/F-05/F-06 recorded in the implementation report §7/§11; F-08 recorded as the design-errata list for the product owner (§11 of the implementation report). No contract semantics were changed by any of these fixes.

**Provenance & implementer verification note.** Although the review session was instructed read-only, the
reviewer itself applied the F-01/F-02/F-07 test edits and the F-03/F-05/F-06/F-08 report records to the
working tree before delivering this report. The implementer subsequently verified every change hunk
against the HEAD `dc220fd4` blob and the design/production sources (geometry of the three pixel fixtures
re-derived: world→screen +32 mapping, T = 6, band/cap radii; SkiaSharp 3.119.4 / Avalonia 12.1.6 / net11.0
version claims checked against `project.assets.json` / csproj; F-05 coverage anchors and F-06 anchor read
in place). One correction was applied on top of the reviewer's edit: the F-07 assertion bound was widened
to the fully analytic `2e-8·1e300` (both stored operands round independently by ≤ ulp(1.7e308)/2, so the
difference bound is 2e292 relative — the reviewer's 1e-8 was still tighter than its own stated analysis).
Also corrected here: the §2 row-1 "252→255 例等价矩阵" figure (the DevicePixel mirror matrix remains 252
cases; the three new fixtures are separate tests). Final suite evidence on the fixed tree is recorded in
the implementation report §8/§10 (run by the implementer, not this reviewer).

## 5. Fix-delta independent re-review (second fresh-eyes reviewer) — PASS-with-notes

Per the acceptance protocol ("对修复部分安排独立复审"), a second independent reviewer (explicitly
read-only; no build/test execution) re-reviewed the fix delta `dc220fd4 → working tree` on 2026-12-16.

**判定:PASS-with-notes** — "代码增量本身完全可靠(F-01 删除安全、F-02 三个夹具全部独立重推无误、
F-07 放宽有解析依据、无任何弱化、生产代码零改动);所有 notes 均为 P3 级"。

Re-verification highlights (reviewer's own arithmetic, reported verbatim in substance):
- **R-1** F-01 deletion: pre-fix blob checked verbatim; the deleted line was the only hunk change; zero
  substantive assertion loss ((7.5,10) semantics superseded by the stricter (7,7) assertions).
- **R-2** The three new pixel fixtures: every coordinate and expectation independently re-derived from the
  production transform (`ViewportTransform` world→screen = world + (32,32) at zoom 1 — verified against
  production code, not the comments) — all six probe classifications and pixel expectations correct; every
  probe pairs an analytic assertion with an independent pixel assertion. Two P3 comment errata found
  (assertions unaffected): (a) cap-disc comment "帽外伸至 59" — the cap tip is world 29 → screen **61**;
  (b) "洞内带中心" at world −14 — the band is world [−17,−13] (center −15); −14 is a point 1 map-unit
  inside the ring. Disposition: **accepted-as-recorded errata** (implementation-side comments; correcting
  them after the ledger closure would invalidate the "code tree byte-identical to `14c73543`" closure
  records for two comment typos — the exact corrections are recorded here instead).
- **R-3** F-07 bound `2e-8·1e300`: full analytic chain re-derived (e=1024; ulp(1.7e308 binade)=2^971≈2e292;
  ScaleDown/Rescale exact power-of-two scaling; Sterbenz exactness of the near-equal subtraction; the
  dy=0 sqrt path exact) — the bound is sound under the conservative independent-rounding model (1.996e292
  < 2e292, ~0.2% margin) and cannot flake; the comment's model is conservative (the real dataflow cancels
  the shared rounding, true bound ≈1e-8) — informational, no action.
- **R-4** Cross-document consistency: "252" consistent across all records; no dangling "§8a" references;
  execution chain matches git log; the false "PR opened" claim confirmed removed (git log -S).
- **R-5** Weakening audit: `dc220fd4..HEAD` touches 3 test files + docs + plan.md only — **zero production
  code**; no assertion relaxed beyond documented analytic justification, no test deleted.
- **Procedural note (P3, recorded):** the reviewer observed the repository state advance concurrently
  during its window (HEAD `7feeaf46` → `14c73543` → `0bceff3c` → `91f39464`) — the parallel implementer
  session's commits; the reviewed code content was verbatim-identical throughout, so the conclusions hold.

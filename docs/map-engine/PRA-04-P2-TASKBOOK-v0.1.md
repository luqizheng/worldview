# PRA-04 P2 — Shaped-run Model & Contract Taskbook V0.1

- Date: 2026-12-17
- Status: **P2 DESIGN REVISED / REVIEW PENDING; NOT ACCEPTED; implementation NOT AUTHORIZED**
- Parent: PRA-04 design Contract V0.1 (ACCEPT WITH CONDITIONS).
- P2 contract: `PRA-04-P2-SHAPED-RUN-MODEL-CONTRACT-v0.1.md`.
- Branch: `docs/pra-04-p2-shaped-run-contract-v0.1`.
- Baseline: PR #133 reviewed head `378784fd3914524c95823bf94dc13462f3ead0da` (Draft, unmerged).

## 1. Authorization and scope

Product-owner authorization permits P2 design work only: renderer-neutral shaped-run model, exact source mapping, bounded cache/lifetime policy, glyph-path selection and future test specification.

Permitted:
- documentation and contract authoring;
- source/API/evidence inspection needed to validate the model;
- documentation-only updates to the parent Contract, implementation boundary and root plan.

Not permitted:
- production or test source changes;
- package/native dependency changes;
- font binary/license asset additions;
- Domain/Application source or projection implementation;
- persistence/schema/migration changes;
- UI/editor work;
- PRA-05;
- macOS V1 validation;
- merge of PR #133 or this P2 branch without separate product-owner authorization.

All phases are sequential on one machine. Runtime UI/render lifecycle safety remains required, but no worker pool or generalized concurrency infrastructure is admitted.

## 2. P2 deliverables

1. **Shaped-run Model & Contract V0.1** — immutable renderer-neutral DTO, typeface identity, glyph/run/label records, source-range semantics, script/language/direction/culture, metric semantics, cache/lifetime, Option B glyph path and acceptance test specification.
2. **Parent Contract status synchronization** — record product-owner acceptance with conditions and preserve C1–C6.
3. **Implementation boundary synchronization** — mark P2 design authorized/in progress and keep P3+ and production implementation blocked.
4. **Root plan ledger** — append the explicit owner decision, P2 scope, branch and non-authorization boundary.

## 3. Binding design decisions proposed by P2

| Topic | P2 contract |
|---|---|
| DTO boundary | Immutable Presentation-owned value data only; no Avalonia/Skia/HarfBuzz/native objects |
| Source range | Exact half-open UTF-16 range propagated from segmentation/layout input; never reconstructed by IndexOf |
| Script/language | ISO 15924 + canonical BCP 47 fields on every run |
| Bidi | Paragraph bidi resolved before run shaping; preserve bidi level and direction |
| Culture | InvariantCulture per label for Windows V1 |
| Font identity | SHA-256 of resolved font bytes + family/style/version/resolver key |
| Glyph ordering | Preserve engine visual glyph order and explicit run visual-order index |
| Measurement/render | Same DTO metrics and same resolved font identity |
| Glyph output | Option B: DTO → public SKTextBlobBuilder → SKTextBlob on leased SKCanvas |
| Shaped cache | max 4,096 entries / 16 MiB; LRU; oversize bypass |
| Layout cache | max 8 entries / 8 MiB; LRU; oversize bypass |
| Raster cache | max 8,192 entries / 32 MiB; LRU; oversize bypass; Desktop-owned disposal |

Capacity values are proposed normative bounds for review, not measured performance claims. P6 must prove actual accounting, eviction, disposal and representative retained-memory behavior.

## 4. Condition ledger

| Condition | Status |
|---|---|
| C1 script/language + source ranges | **Addressed in draft; review required** |
| C2 cache bounds/eviction | **Specified in draft; review + P6 evidence required** |
| C3 unique glyph raster path | **Option B selected in draft; review required** |
| C4 production font set | **OPEN; must decide before P3** |
| C5 compositor, liga, culture, disposal, Definition coherence | **Carry-over explicitly recorded; phase-specific closure** |
| C6 authority boundary | **Binding; P2 is docs-only** |

## 5. P2 review checklist

- Verify every DTO field is backend-neutral and sufficient to reconstruct Option B output.
- Verify source ranges are exact, half-open UTF-16 ranges propagated before shaping; duplicate substrings prove no IndexOf inference.
- Verify cluster coordinate system is not conflated with UTF-16 source ranges.
- Verify script/language are explicit per run and not inferred after shaping.
- Verify paragraph bidi responsibility and culture policy are explicit.
- Verify metrics include all layout-relevant offsets/baseline/extents and are shared by measurement and rasterization.
- Verify all cache keys include all shaping/layout/raster inputs and version identifiers.
- Verify each cache has both entry and byte caps, LRU, oversize bypass, checked accounting and explicit resource disposal.
- Verify Option B is the sole production path and the pixel oracle targets it.
- Verify all P1 NOT-VERIFIED items remain NOT-VERIFIED and C4 remains open before P3.
- Verify no production/test source, package/font asset, Domain/Application, UI or PRA-05 change appears in the diff.
- Verify root plan and parent boundary/contract status are synchronized and exact branch ancestry is recorded.

## 6. Exit criteria

P2 design is ready for acceptance only when:
1. the P2 contract and parent Contract are internally consistent;
2. C1–C3 have no unresolved P0/P1/P2 review findings;
3. C2 capacities and accounting can be implemented without unbounded side structures;
4. C5 NOT-VERIFIED items and stage ownership are preserved;
5. independent review is completed (or any single-maintainer exception is explicitly recorded by the product owner);
6. diff is documentation-only and exact-head Windows Debug/Release CI succeeds where repository workflow runs for docs changes.

P2 design acceptance does not authorize P3 implementation. Production/test source changes require a separate product-owner authorization.

## 7. Current state

- P2 design: **REVISED / REVIEW PENDING; NOT ACCEPTED**.
- P2 implementation: **NOT AUTHORIZED / NOT STARTED**.
- P3 shaping adapter/font resolver: **BLOCKED** until P2 acceptance and C4 production-font decision.
- P4 viewport layout: **BLOCKED** until preceding design/implementation gates.
- P5 Desktop backend: **BLOCKED**.
- P6 cache implementation/performance: **BLOCKED**.
- P7 integration: **BLOCKED**.
- PRA-05: **NOT STARTED / NOT AUTHORIZED**.



## 8. Review remediation record — 2026-12-18

The P2 contract addendum is normative and supersedes conflicting shorthand in the original draft. The revision addresses the recorded review findings:

- Avalonia 12.1.6 exposes no public Script or LanguageTag field in TextShaperOptions. Script is now versioned segmentation metadata; V1 language is "und" without an authoritative source; InvariantCulture remains the actual shaping culture. Avalonia owns paragraph bidi and internal script itemization.
- Source mapping names the public TextLine.FirstTextSourceIndex / GetTextBounds / TextRunBounds source-position seam and fails closed if fallback-run association cannot be proven. Repeated substrings, bidi, fallback, multiline and supplementary-plane cases are mandatory.
- Glyph clusters have a pinned Avalonia 12.1.6 run-relative UTF-16 coordinate identity/version and a validated source-offset mapping equation.
- The DTO is horizontal-only; unsupported AdvanceY/vertical writing is removed. Run metrics and their coordinate units are enumerated.
- Raster keys include em/device size, subpixel origin, transform and raster flags.
- Byte budgets are explicitly logical payload budgets; entry/index structures are bounded, and P6 must report managed/native retained-memory overhead separately.

**Disposition:** document revision delivered; P2 acceptance and all implementation remain blocked pending review. C4 remains OPEN before P3; C5 NOT-VERIFIED carry-over and C6 authority boundary are unchanged.

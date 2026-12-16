# PRA-03 — Projection, Spatial Index and Geometry Interaction Implementation Taskbook V0.9

- Date: 2026-12-16
- Status: **G1 APPROVED AND INTEGRATED; G2 APPROVED, ACCEPTED AND INTEGRATED; POST-G2 BASELINE COMPLETE; G3 DESIGN V0.2 SECOND REVIEW COMPLETED (FAIL — R2-01/R2-02); G3 DESIGN V0.3 CORRECTION DELIVERED — TARGETED RE-REVIEW PENDING; D-1/D-2/D-3 CONFIRMED BINDING; G3 IMPLEMENTATION AND G4–G5 NOT AUTHORIZED**
- Supersedes: V0.8 for current planning; V0.1–V0.8 remain unchanged historical records.
- Source baseline: master @ `fdb4d6bc12141d3ac15066f2e250c644952748aa` (unchanged)
- Design branch: `design/pra-03-g3-hit-testing-contract`
- Repository: https://github.com/luqizheng/worldview
- Current design: `docs/map-engine/PRA-03-G3-HIT-TESTING-DESIGN-v0.3.md` (V0.2 preserved unchanged as the second-review baseline; V0.1 preserved unchanged)
- Second review report: `docs/map-engine/PRA-03-G3-HIT-TESTING-V0.2-INDEPENDENT-REVIEW-RESULT.md` (reviewed V0.2 head `eba78b5ceedc41e91d073332e2f49ef3cb7991a5`, verdict **FAIL**)
- Execution model: local-first single-machine desktop; serial work packages; Windows Debug/Release mandatory under the current roadmap; macOS platform work remains governed by plan.md §10.36.

---

## 1. Objective and authority

PRA-03 adds the minimum correct spatial-presentation capability needed to make the map renderer interactive while retaining Core Domain as the sole geometry authority.

- G1 identity adapter: approved and integrated.
- G2 spatial index: approved, accepted and integrated.
- G3 hit testing: design only. V0.2 second review completed (FAIL, two P2 doc findings); V0.3 docs-only correction delivered; targeted re-review of the corrections is the current gate. Implementation awaits re-review acceptance and separate explicit product-owner authorization.
- G4 snap proposals: blocked.
- G5 production renderer integration: blocked.

The V0.3 design contract is normative for G3. It supersedes V0.2 only in the provisions listed in V0.3 §1 (Tables 1–2); V0.1 and V0.2 are preserved unchanged. V0.6–V0.8 of this taskbook are preserved unchanged.

## 2. Gate ledger

| Gate | Status | Evidence |
|---|---|---|
| G0 baseline source audit | APPROVED_WITH_FOLLOW_UP; P2 closure recorded | Taskbook V0.5; G0 closure record |
| G1 predicate and identity adapter | APPROVED / INTEGRATED | plan.md §§10.62–10.69 |
| G2 spatial index | APPROVED, ACCEPTED AND INTEGRATED | plan.md §10.76; PR #119/#120 |
| Post-G2 baseline | COMPLETE | PR #124; master baseline `fdb4d6bc` |
| G3 design V0.1 | Superseded historical review candidate; first review returned CHANGES REQUIRED (FIX-01…FIX-06) | review HEAD `995427f8`; canonical archival summary `docs/map-engine/PRA-03-G3-HIT-TESTING-V0.1-FIRST-REVIEW-SUMMARY.md` |
| G3 design V0.2 | Second independent review **FAIL** — all six first-round findings verified closed; two new P2 findings R2-01/R2-02; five P3 follow-ups R2-03…R2-07 | RV2 report; reviewed head `eba78b5c` |
| **G3 design V0.3** | **DELIVERED — READY FOR TARGETED RE-REVIEW (corrections only)** | this revision; V0.3 contract §11 amendment record |
| G3 implementation | **BLOCKED / NOT AUTHORIZED** | requires targeted re-review acceptance and separate explicit authorization |
| G4 snap proposals | **BLOCKED / NOT AUTHORIZED** | depends on accepted G3 and its own gate |
| G5 renderer integration | **BLOCKED / NOT AUTHORIZED** | separate design/implementation gates |

## 3. Baseline and retained architecture

The post-G2 baseline and V0.1 source audit remain applicable where not amended by the correction layers:

- `SnapshotSpatialIndex` is an immutable snapshot-scoped broad-phase index; identity validation uses exact Snapshot reference plus ContentIdentity.
- The index is not a narrow-phase hit test and does not own geometry truth.
- Presentation owns pure map-space geometry evaluation and result types.
- Desktop owns frame capture, pointer conversion, tolerance conversion and orchestration.
- Renderer semantics remain the source of footprint truth: Point marker fill/stroke (each painted only when actually rendered), Line round-cap/round-join stroke, Polygon per-element EvenOdd fill and separately drawn centered boundary stroke.
- Polygon ring order/winding has no exterior/hole role.
- Frame identity includes Snapshot reference, ContentIdentity and ViewportGeneration.
- No new project, package, GIS dependency, persistence schema or generalized concurrency framework is admitted.

See V0.6 §§3–4 and the V0.1 design §3 for the detailed source audit.

## 4. G3 design status

### 4.1 Product decisions — confirmed binding (normalized 2026-12-16)

**The product owner confirmed D-1/D-2/D-3 as binding in PR #125 comment `7647949620` (2026-12-12T08:11:11Z)**: *"These are approved and binding product decisions, not pending recommendations. This confirmation changes decision status only; it does not authorize G3 implementation. G3 implementation remains NOT AUTHORIZED pending independent second design review and a separate explicit implementation authorization. G4 and G5 remain NOT AUTHORIZED."*

| ID | Decision (binding) | Contract effect |
|---|---|---|
| D-1 | Default tolerance | **6 logical pixels (DIP)**; RenderScaling does not multiply it; a query-level override may be exposed later |
| D-2 | Overlap policy | **Exact-first + Visual Stack**, followed by deterministic draw-order (with the equal-`Order` stable-sort rule), distance and ItemId tie-breaks |
| D-3 | Frame policy | **A′ event-time latest complete immutable frame approximation**; stale identity is rejected; **no** presented-frame guarantee |

Historical note (content unchanged; status superseded by the confirmation above): commit `8f94fa09` (2026-12-12) first recorded the decisions as approved "in the project conversation"; Taskbook V0.8 §4.1 then carried them as pending because no confirming record existed outside that claim; plan.md §10.80 requested product-owner confirmation during the second design review. The PR comment cited above is that confirming record. The pending state is superseded; the decision content is unchanged everywhere. Binding status does not authorize implementation.

### 4.2 First-round findings (historical; dispositions re-verified CLOSED by the second review)

| Finding | Severity | Required correction | V0.2 disposition |
|---|---|---|---|
| P1-01 Polygon Near distance | P1 | Measure distance from true stroke-extended footprint; for stroke use `max(0,d_ring-w/2)`; Near iff that distance ≤ tolerance | §2.3 |
| P1-02 Candidate granularity | P1 | One candidate per SceneContentItem; collect per-element evidence; deterministic representative evidence; unique item-level total ordering | §§2.4–3 |
| P1-03 Numerical stability | P1 | Scale-normalized distance/predicate operations; detect ambiguous/unsafe arithmetic; candidate-level failure propagation to query Indeterminate | §4 |
| P1-04 Frame timing claim | P1 | Remove "one render tick" bound; event-time capture does not prove compositor presentation | §5 |
| P2-01 Point Near distance | P2 | Measure from radius `r+w/2` when stroked, otherwise `r` | §2.1 |
| P2-02 Indeterminate propagation | P2 | Any potentially relevant candidate evaluation failure makes the whole query Indeterminate; no partial selectable result or false NoHit | §4.3 |
| P2-03 AA guard / float narrowing | P2 | Separate AA coverage, coordinate narrowing, stroke-width narrowing and hairline behavior; remove universal 1px claim | §6 |

### 4.3 Second-round findings (RV2) and V0.3 dispositions

| Finding | Severity | V0.3 disposition |
|---|---|---|
| R2-01 Point footprint keyed to style presence, not actually-rendered paint (stroke-only hole; width-conversion fallback) | **P2** | V0.3 §2.1 redefined against actually-rendered paint: fill disc iff painted; stroke annulus [max(0, r−w/2), r+w/2] iff width converts; fill+stroke ⇒ disc r+w/2; stroke-only inner disk **not Exact**; width-conversion fallback mirrored (fill-only r, or no candidate); style-combination fixtures with independent-oracle expectations (§7). Mirror-semantics option chosen explicitly. |
| R2-02 §10.4(2) coordinate-narrowing bound omitted the binary32 term; 2⁴⁰ domain incorrect | **P2** | V0.3 §10.4 includes the binary32 term (≤ 2⁻²⁴ relative, `DevicePixel.cs:14–18`), withdraws the 2⁴⁰ claim, states the general budget `√2/2 + (4u₆₄+2⁻²⁴)·|c| + 2⁻²⁴·w`, proves Domains A (|c| ≲ 2²² unqualified) and B (|c|, w ≲ 2¹⁷ viewport-bounded ⇒ ≈ 0.72 < 1 device px), and records the beyond-domain fail-closed limitation (§6 governs; fixture mandated). |
| R2-03 V0.1 §4.3 record-shape supersession unlisted | P3 | V0.3 §1 Table 1 row + normative statement in §2.4 (evidence list + representative accessors; `SceneHitTestResult` envelope unchanged). |
| R2-04 Equal-`Order` layer tie-break underspecified | P3 | V0.3 §3: stable-sort collection-order rule mirroring `MapSceneRenderer.cs:60–63` (later-collected = topmost = higher rank). |
| R2-05 First-round review report not archived | P3 | Canonical archival summary committed: `docs/map-engine/PRA-03-G3-HIT-TESTING-V0.1-FIRST-REVIEW-SUMMARY.md` (original reviewer text never committed; provenance from the authoritative dispositions stated). |
| R2-06 §10.1 wording overstates ("forces overflow", "W/2 ≤ MaxValue/4") | P3 | V0.3 §10.1: "may overflow"; `W/2 ≤ MaxValue/2`; window declared a conservative fail-closed superset (spurious Indeterminate possible, nothing missed). No behavioral change. |
| R2-07 D-1/D-2/D-3 state stale vs the product owner's confirmation | P3 | V0.3 §8 (+ §3/§5/§9 status phrases) normalized to confirmed binding with the PR #125 comment `7647949620` citation; decision content unchanged; normalized here (§4.1) and in plan.md §10.81. |

### 4.4 Normative G3 semantics after V0.3 (supersedes V0.8 §4.3)

- Point footprint: union of **actually painted** components — fill disc (r) iff fill is painted; stroke annulus [max(0, r−w/2), r+w/2] iff the stroke width converts; fill+stroke ⇒ disc (r+w/2). The stroke-only inner disk (w < 2r) is **not Exact**; its Near distance is measured to the annulus. Width-conversion failure mirrors the renderer fallback (fill-only (r), or no candidate when nothing paints). A stroke narrowed to a 0-device hairline stays fixture-pinned outside the analytic proof.
- Line footprint: union of round-capped radius-`w/2` segment capsules; Near distance is `d_centerline-w/2`. Unchanged.
- Polygon: fill parity and boundary stroke are independent; Near distance outside a stroked footprint is `max(0,d_ring-w/2)`; fill-only uses `d_ring`. Unchanged.
- One SceneHitCandidate per SceneContentItem, carrying all matching element/part evidence and one deterministic representative (V0.1 §4.3's single-fact record is amended, R2-03).
- Cross-item ranking is Exact → family visual stack (Point > Line > Polygon) → reverse draw order within family → footprint distance → ItemId ordinal; **equal-`Order` layers rank in the renderer's stable-sort collection order** (R2-04).
- Any unsafe/ambiguous candidate evaluation makes the complete query Indeterminate. No failed candidate may be silently dropped.
- Whole-frame paintability mirroring (V0.3 §10.1): if any eligible item's RenderBounds escapes the transformable world window `cam ± MaxValue/(2·Zoom)`, the whole query is Indeterminate (`RendererTransformFailure`) — a renderer blank frame can never surface as a misleading NoHit. The window is a conservative fail-closed superset ("may overflow", `W/2 ≤ MaxValue/2`), not an equivalence (R2-06).
- §10.4 AA/narrowing bounds corrected (R2-02): binary32 coordinate narrowing included; the 2⁴⁰-domain claim withdrawn; the 1-device-px guard is proved only within Domain A (|c| ≲ 2²² device px) / Domain B (|c|, w ≲ 2¹⁷ viewport-bounded); beyond-domain candidates fail closed per §6.
- Capture one latest complete immutable frame at pointer-event time (D-3, binding). This is not a presented-frame guarantee and has no fixed temporal upper bound.

Full normative details, equations, failure categories and required fixtures are in the V0.3 design contract.

## 5. Review status and targeted re-review

### 5.1 Second review outcome (completed; report `PRA-03-G3-HIT-TESTING-V0.2-INDEPENDENT-REVIEW-RESULT.md`)

**FAIL — design closure not yet reached.** All six first-round findings (P1-01…P1-04, P2-01…P2-03) were re-verified CLOSED against V0.2 text and the actual source. Two new P2 findings (R2-01, R2-02) blocked closure; R2-03/04/05/06/07 (P3) were recommended to ride the same amendment. No P0/P1 finding. The review confirmed D-1/D-2/D-3 binding per the product owner's comment and recommended (§13): V0.3 docs-only correction on this branch, then a targeted re-review of just the corrections.

### 5.2 Targeted re-review scope (current next gate)

The targeted reviewer verifies only the corrections, on the V0.3 contract:

1. §2.1 and the §7 style-combination fixtures close R2-01: footprint keyed to actually-rendered paint; annulus Exact/Near/Miss semantics; stroke-only inner hole not Exact; width-conversion fallback mirroring; fixture expectations derived by independent oracles, never by production evaluators.
2. §10.4 closes R2-02: binary32 term included with the correct source citation; the 2⁴⁰ claim withdrawn; the general budget and both domains arithmetically verifiable; the beyond-domain limitation consistent with §6's fail-closed rule.
3. §1 Table 1 / §2.4 (R2-03), §3 (R2-04), §10.1 (R2-06) corrections are accurate against the renderer source.
4. §8 decision normalization matches PR #125 comment `7647949620` (2026-12-12T08:11:11Z) without altering decision content; consistent with Taskbook §4.1 and plan.md §10.81.
5. The R2-05 archival summary's provenance is honest and complete (original text absent; dispositions authoritative).
6. The V0.3 errata (N2 mechanism, N5 window constant, N9 scaled distance) do not change any §10.5 expected result.
7. The V0.3 diff is docs-only; V0.1/V0.2/V0.8 preserved byte-for-byte; no G3 implementation, G4 or G5 work has begun.

The review must inspect the actual current source baseline and the V0.3 text, not rely only on this summary.

## 6. G3 implementation remains a separate future work package

Only after the targeted re-review accepts the corrections may a separate implementation task be prepared for product-owner authorization.

Expected implementation boundaries, subject to that future authorization:
- Presentation: map-space narrow-phase evaluators, typed result/evidence/failure model and deterministic item ranking primitives.
- Desktop: capture-at-event orchestration, transform/tolerance/query bounds, broad-phase acquisition and stale-result rejection.
- Tests: independent mathematical oracles, numeric adversarial fixtures, candidate-failure propagation, deterministic ranking and renderer pixel cross-checks.
- No changes to formal geometry authority, persistence, schema, Renderer production drawing, Binding/Coordinator lifecycle, G4 snapping or G5 culling unless separately designed and authorized.

## 7. Serial route

1. ~~G1~~ — complete.
2. ~~G2~~ — approved, accepted and integrated.
3. ~~Post-G2 baseline~~ — complete.
4. ~~G3 design first review~~ — completed: CHANGES REQUIRED (FIX-01…FIX-06); closed by V0.2.
5. ~~G3 design second review~~ — completed: FAIL (R2-01/R2-02; R2-03…R2-07 follow-ups).
6. **G3 design V0.3 targeted re-review** — current next step.
7. G3 implementation — not authorized.
8. G4 design/implementation — blocked.
9. G5 design/implementation — blocked.

Windows Debug/Release verification is mandatory for implementation gates. Platform scope remains as recorded in the current project roadmap; no macOS validation claim is made by this design-only delivery.

---

*End of Taskbook V0.9. This revision records the V0.2 second-review outcome, the V0.3 correction delivery, the D-1/D-2/D-3 decision-state normalization and the targeted re-review scope only; it does not authorize code implementation.*

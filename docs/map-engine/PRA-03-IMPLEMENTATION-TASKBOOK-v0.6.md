# PRA-03 — Projection, Spatial Index and Geometry Interaction Implementation Taskbook V0.6

- Date: 2026-12-09
- Status: **G1 APPROVED AND INTEGRATED; G2 APPROVED, ACCEPTED AND INTEGRATED; POST-G2 BASELINE AUDIT COMPLETE; G3–G5 BLOCKED / NOT AUTHORIZED** (G3 design authoring may be proposed separately; G3 implementation is NOT authorized by this taskbook)
- Supersedes: V0.5, V0.4, V0.3, V0.2 and V0.1 (V0.5 is preserved unchanged as historical delivery evidence; this file does not modify it)
- Source baseline for this revision: `master` @ `65317d75ca181b1499876af028b43f9c097c8ba2` (PR #123 merge commit, 2026-12-09)
- Basis documents: `plan.md` (§§10.62–10.77); `docs/map-engine/PRA-03-G3-G5-ROUTE-REVIEW-v0.1.md`; `docs/map-engine/PRA-03-POST-G2-BASELINE-AUDIT-v0.1.md` (this revision's evidence base); G2 acceptance ledger in Taskbook V0.5 §"Product-owner acceptance and integration — PRA-03 G2 overall (2026-12-09)"
- Repository: https://github.com/luqizheng/worldview
- Execution model: Windows-only before V1.0; local-first single-machine desktop; one work package at a time; serial G3 → G4 → G5

---

## 1. Objective (unchanged from V0.5 §1)

Add the minimum correct spatial-presentation capability needed to make the real map renderer interactive and avoid unnecessary work as maps grow: explicit coordinate-space boundaries and a replaceable projection adapter (done — G1); snapshot-scoped spatial querying and viewport culling (index done — G2; production culling remains G5); deterministic geometry hit testing and snap proposals (G3/G4, not started).

PRA-03 remains a presentation capability. It does not create a second geometry authority and does not write formal map data.

## 2. Current gate ledger (authoritative at this revision)

| Gate | Status | Evidence |
|---|---|---|
| G0 Baseline source audit | APPROVED_WITH_FOLLOW_UP; P2 findings closed via G1 predicate sub-gate | Taskbook V0.5 §5 G0 record; `PRA-03-G0-P2-CLOSURE-01.md`; plan §10.62+ |
| G1 Predicate sub-gate | APPROVED (all five P2 findings PASS/CLOSED) and integrated (PR #102, merge `7e7673af`) | plan §10.62–10.63; Taskbook V0.5 G1 records |
| G1 Identity Adapter | APPROVED_WITH_FOLLOW_UP; A-2/A-3 renderer follow-ups CLOSED; integrated (PR #109 `7bf976f8`, PR #113 `e5984826`, PR #117) | plan §10.64–10.69; Taskbook V0.5 G1 records |
| G2 Spatial index | **APPROVED, ACCEPTED AND INTEGRATED** — final candidate `66f5e1919d63798e9ae6f80b15f31711c61c4beb`; PR #119 merge `0aff7e62`; PR #120 merge `97ef1689`; independent review APPROVED (report `docs/map-engine/PRA-03-G2-INDEPENDENT-REVIEW.md` @ `04ad03be`, review branch `review/pra-03-g2-independent-review`); 17/17 design-contract checks PASS; fresh Windows clone Debug 1,846/1,846, Release 1,842/1,842; 0 P0/P1/P2 | plan §10.76; Taskbook V0.5 acceptance record |
| Post-G2 baseline audit (this task) | COMPLETE — see §4 and `PRA-03-POST-G2-BASELINE-AUDIT-v0.1.md` | this revision |
| G3 Hit testing | **BLOCKED / NOT AUTHORIZED** (design authoring is the next planned route step; implementation requires separate explicit product-owner authorization) | route review §6; plan §10.77 |
| G4 Snap proposals | **BLOCKED / NOT AUTHORIZED** | route review §6 |
| G5 Renderer integration | **BLOCKED / NOT AUTHORIZED** | route review §6 |

Four G2 P3 informational follow-ups remain non-blocking (never reopen G2); their disposition after this audit:

1. **Entry public construction surface** — independently re-verified by the post-G2 audit: no real invariant leak exists (`BuildEligibleEntries` is the only entry producer; queries return only internally built entries; no external construction sites). Decision on tightening (internal/factory) remains owned by **G5 design**; no change now. (Audit report D-F-5.)
2. **Taskbook test-count transcription** — reconciled here in §3.2; V0.5 preserved unchanged. (Audit report D-F-2.)
3. **plan.md §10.74 label transcription** — corrected in place on this audit branch with a correction note; Taskbook V0.5 untouched. (Audit report D-F-3.)
4. **Diagnostic timing environment variance** — recorded only; re-sample in a fixed reference environment if/when G5 performance decisions require it. (Audit report D-F-4.)

## 3. Post-G2 source baseline audit — summary of verified facts

Full evidence with file/line citations: `docs/map-engine/PRA-03-POST-G2-BASELINE-AUDIT-v0.1.md`. Headline facts (all verified at `65317d75`, not inferred from reports):

### 3.1 G2 index as delivered

- `SnapshotSpatialIndex` (Presentation) is an immutable, snapshot-scoped linear AABB index over `SceneLayerIds.MapGeometry` formal `SceneContentItem`s with non-empty `RenderBounds`; entries sorted by ItemId ordinal; queries inclusive; binding validated by exact object reference + ContentIdentity at every query; `SnapshotVersion`/`ViewportGeneration` excluded from identity.
- `SceneBounds.Overlaps` is the sole overlap-semantics entry point (closed interval; Empty never overlaps).
- `ViewportQueryRegion` (Desktop, internal) derives the conservative visible map region from the captured `ViewportFrameInput` (four-corner inverse transform + single AA guard ε = 1/(Zoom × RenderScaling)) and fails open to all current-snapshot candidates on any unsafe derivation or missing/mismatched index (`SelectVisibleCandidates`).
- Production consumers of the index: none yet by design — `SelectVisibleCandidates` has zero production callers; renderer/Binding/Coordinator are untouched. Production culling is G5-only.

### 3.2 Corrected G2 test accounting (P3-2 reconciliation)

Taskbook V0.5's "33 new tests / SnapshotSpatialIndexTests (13)" undercounts. Actual, verified by count and by direct run at current master:

| Test file | Facts | Origin |
|---|---|---|
| `SceneBoundsOverlapsTests.cs` | 6 | G2 original |
| `SnapshotSpatialIndexTests.cs` | 15 (not 13) | G2 original |
| `SnapshotSpatialIndexDiagnosticsTests.cs` | 1 | G2 original |
| `ViewportQueryRegionTests.cs` | 13 G2 original + 4 FIX-01 = 17 | G2 + FIX-01 |
| `SnapshotSpatialIndexEligibleEntriesTests.cs` | 10 | F-1 (PR #120) |
| **G2-related total** | **49** | matches the G2 independent review's count |

G2-new at original delivery = 35 (6+15+1+13), not 33. Tests only exceed the recorded counts; no correctness impact; G2 verdicts unchanged.

### 3.3 Renderer geometry semantics (normative input to G3)

- **Polygon**: one `SKPath` per polygon element with `SKPathFillType.EvenOdd`; ALL rings of that polygon are added to the one path (ring order carries no fixed exterior/hole meaning; nested rings alternate fill by parity — island–lake–land renders filled again); fill drawn only if `FillColor` set; boundary stroke drawn as a separate `DrawPath` on the same path only if `StrokeColor` set; the stroke is centered (half-width outside and inside the fill boundary). Ring <3-vertex guard is defensive and unreachable through public construction (`SceneRing` requires ≥3 distinct vertices, implicit closure).
- **Line**: stroke-only (no fill possible at construction); per-part polylines; `StrokeCap.Round` + `StrokeJoin.Round`; footprint = polyline ± strokeWidth/2 with round caps extending half width beyond endpoints. Parts <2 vertices guard is defensive (`ScenePolyline` requires ≥2).
- **Point**: marker radius (map units) converted to device pixels; fill circle plus optional stroke circle **at the same radius**, so the total footprint is radius + strokeWidth/2.
- **Draw order**: type-major passes — all polygons (every MapGeometry layer by `Order`, then items) → all lines → all points. This order is a renderer fact; G3 hit-ranking policy is separate and must be defined explicitly.
- **Footprint conversion**: device footprint = mapLength × Zoom × RenderScaling; logical footprint = mapLength × Zoom. DPI applies only at `DevicePixel` boundaries.
- STYLE-01 palette: POI marker radius 1.25 / stroke 0.30; river stroke 0.55; landmass stroke 0.35 (map units).

### 3.4 Scene geometry and identity

- `SceneContentItem` subtypes carry typed geometry (`Polygons`/`Parts`/`Position`), `ItemId` (`scene.item.{kind}.v1/{MapId:D}/{ObjectIdentityId:D}/{GeometryComponentId:D}`), full `SceneItemSource` provenance (MapId/ObjectIdentityId/GeometryComponentId/RevisionId/ObjectTypeKey), `ContentFingerprint`, `GeometryBounds`, and `RenderBounds = GeometryBounds.Expand(margin)` (margins: point markerRadius + strokeWidth/2; line/polygon strokeWidth/2) — computed once at construction from immutable data. G3 consumes this directly; no identity plumbing is missing.
- `ScenePolygonRings` enforces ≥1 ring but no ring-order/nesting semantics (the former stale "ring zero is exterior" XML comment was corrected by this audit — documentation-only, see §4).
- Projection is deterministic: KindOrder polygon(0) → line(1) → point(2), then ObjectId ordinal, then ComponentId ordinal; SCID/2 binds content identity to context + Map Initial State + Spatial Reference identities.

### 3.5 Camera and frame capture

- `ViewportTransform` is a pure pan + uniform-zoom binary64 transform (no rotation input, no non-uniform scale; DPI deliberately excluded).
- `MapViewportBinding.CaptureFrame` is the single capture point (ADR-11): one atomic snapshot read + cached viewport scalars + camera + ViewportGeneration → one immutable `ViewportFrameInput`. `MapDrawOperation` holds only that frame value + the stateless renderer; render leases Skia within the callback.
- The renderer builds its `ViewportTransform` from the frame; `ViewportQueryRegion` does the same — a G3 hit test **can** be evaluated against exactly the captured frame of one render.
- Pointer events today build transforms from live camera state (`MapViewportControl.OnPointerMoved`) and pointer position is not part of `ViewportFrameInput`. **G3 design must define the frame-acquisition policy (capture at event time vs last rendered frame) and staleness rejection (snapshot identity + ViewportGeneration).** (Audit D-F-6.)

### 3.6 G3 gap summary

IMPLEMENTED and reusable: broad phase, camera math, footprint length conversion, conservative region helper, scene geometry + identity + style on one object, pixel-test infrastructure, deterministic ordering primitives.
MISSING (G3 scope): all narrow-phase evaluators, typed hit result model, ranking/tie-break policy, logical-pixel tolerance contract, interaction staleness contract, analytic oracles and nested-ring/3-level parity fixtures.
CONTRACT_ONLY: tolerance, ranking, staleness (Taskbook G3 + `world-view-spatial-presentation-and-geometry-interaction-contract-v0.1.md`).
DEFERRED: curve families (explicit PRA-03 V1 exclusion; projector fails closed).

## 4. Post-G2 baseline verification (executed on the audit HEAD)

Source changes made by this task: the comment-only `ScenePolygonRings` correction and the plan §10.74 label correction (both documented in the audit report §G). Per the verification rule, both configurations were built and the full test suites were executed by direct per-project test-executable runs on this dev workspace (the solution-level `dotnet test` MTP named-pipe handshake remains broken machine-wide here — same disclosure as plan §10.75; CI provides the independent full-solution verification):

- Build: `dotnet build WorldView.sln --configuration Debug` and `--configuration Release` — **0 errors** each.
- Debug: Domain **784/784**, Infrastructure **422/422**, Application **200/200**, Presentation **209/209**, Desktop **231/231** — total **1,846 passed / 0 failed**.
- Release: Domain **784/784**, Infrastructure **422/422**, Application **200/200**, Presentation **209/209**, Desktop **227/227** — total **1,842 passed / 0 failed**.
- Both totals equal the G2 independent fresh-clone review's counts (Debug 1,846 / Release 1,842), confirming the audit HEAD is behaviorally at the accepted G2 baseline. (The 16 `FieldPackageValidationException` failures previously seen in this dev environment did not reproduce in this run — consistent with the G2 review's fresh-clone qualification that they are machine-state-specific, not code facts.)

Exact-HEAD CI on the audit PR provides the independent full-solution `dotnet test` evidence for both configurations.

## 5. Serial route from here (unchanged authority — route review §3/§6)

1. ~~Post-G2 source/doc baseline~~ — **complete** (this revision + audit report).
2. **G3 design** (`WP-PRA03-G3-DESIGN`): contract closure per route review §3 — typed exact/near/indeterminate results; Point/Line/Polygon narrow-phase semantics bound to the renderer facts in §3.3; separately evaluated boundary stroke; logical-pixel tolerance; deterministic ranking; frame acquisition + staleness (audit D-F-6); independent analytic oracles and the mandated nested-ring fixtures (including 3-level parity and renderer pixel cross-checks). Design must be reviewed against actual source; product-visible policy ambiguities stop at the product owner.
3. G3 implementation — **only after** G3 design review and separate explicit authorization.
4. G4 design → G4 implementation (depends on accepted G3).
5. G5 design → G5 implementation (owns production culling, Entry-ownership decision P3-1, indexed-vs-unculled pixel equivalence, and any fixed-reference performance re-sampling).

Windows Debug/Release are mandatory per gate; macOS stays deferred until after V1.0. No new infrastructure, GIS dependency, schema/persistence work, generalized concurrency, or broad UI work is admitted.

## 6. Standing constraints (carried from V0.5 §3, unchanged)

Core Domain remains the sole geometry authority; Presentation owns indexes/candidates/proposals; renderer consumes only the immutable SceneSnapshot; index bound to one exact snapshot; broad phase conservative; narrow phase evaluates actual geometry; tolerance in logical pixels via the captured transform; snap is proposal-only; deterministic ordering; small in-process mechanisms only; Windows Debug/Release mandatory.

## 7. Historical note

All delivery-time gate statements, review records and dispositions from V0.1–V0.5 remain in those files and are incorporated by reference; where a later gate entry supersedes an earlier statement, the latest accepted entry in `plan.md` is authoritative. V0.5's header ("G2 in progress / G3–G5 blocked") was a delivery-time snapshot; §2 of this revision states the current ledger.

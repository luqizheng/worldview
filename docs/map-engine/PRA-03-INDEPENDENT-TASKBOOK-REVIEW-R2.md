# PRA-03 Implementation Taskbook V0.2 — Independent Follow-up Review (R2)

- Date: 2026-12-04
- Review target: PR #88 HEAD `f255a4ab21a9f9216d5bf9da80f90d7b06abe0e1`
- Base: `2e3305f4165eddfb0e136089ea0c95df9e6a08f9`
- Taskbook under review: `docs/map-engine/PRA-03-IMPLEMENTATION-TASKBOOK-v0.2.md`
- Governing plan: root `plan.md`
- Review method: independent fresh clone of `https://github.com/luqizheng/worldview`, checkout of the exact PR HEAD in a separate workspace; all claims below were re-verified against source at that HEAD. The author's V0.1 disposition summary (`docs/map-engine/PRA-03-INDEPENDENT-REVIEW-R1-DISPOSITION.md`) was used only as the list of findings to verify, not as evidence.
- Diff reviewed: taskbook V0.2 (new, 266 lines), R1 disposition record (new, 30 lines), `plan.md` queue row 14 update + taskbook reference update. No production code changed.

## Final conclusion: **APPROVED_WITH_FOLLOW_UP**

All eight V0.1 findings (F1–F8) are closed in V0.2, and each closure matches the actual integrated source. No P0, no P1, no core-correctness P2 findings. Four new P3-level documentation/wording follow-ups (N1–N4) are recorded below; they do not block taskbook acceptance and must be handled in the G0 audit or a later reviewed documentation slice. Production implementation remains unauthorized until G0 is refreshed against then-current master, per §9.

---

## 1. Verification of V0.1 findings F1–F8

### F1 — Curve deferral (P2) — CLOSED ✅

| Verification point | Result | Evidence |
|---|---|---|
| Domain curve vocabulary vs Scene projector non-support accurately distinguished | ✅ Yes | Domain: `GeometryAssetEnvelope.cs:329` accepts `geometry_family = "curve"`; `GeometryAssetEnvelope.cs:505–526` parses `cubic_bezier` segments; `ExactGeometryEnvelopeWriter.cs:13,148` writes `ExactCurveCubicBezierSegment`. Presentation: `MapSceneContentProjector.cs:305–334` the family switch covers only `point`, `line_string`, `multi_line_string`, `polygon`, `multi_polygon`; a `curve` asset falls to the unsupported-combination branch and throws `InvalidOperationException` — fail-closed, not silent. |
| V0.2 explicitly restricts V1 to integrated Point/Line/Polygon | ✅ Yes | Taskbook §4 exclusion: "Curve geometry is **explicitly deferred for PRA-03 V1** … PRA-03 therefore handles only the integrated Point, Line and Polygon SceneContentItem families." |
| Flattening / silent drop / line approximation explicitly forbidden | ✅ Yes | §4: "Do not flatten curves, approximate them as lines, or silently omit them from a claimed supported interaction path." |
| G0 re-verification of the current projector required | ✅ Yes | §4 "(G0 must re-verify the current projector and record exact evidence)" and closure item F1. |

Source-level confirmation matches the taskbook's claim exactly: the deferral statement is accurate, and since the projector already rejects curve content before any Scene item can exist, the deferral cannot strand live curve content in the interaction path.

### F2 — Identity mapping predicate (P2) — CLOSED ✅

| Verification point | Result | Evidence |
|---|---|---|
| Predicate corresponds to the authoritative Spatial Reference | ✅ Yes | `SpatialReferenceDefinition.cs:84–106` `CreateDefaultLocalCartesian`: `Kind = SpatialReferenceKind.LocalCartesian`, `CoordinateUnit = "world-unit"`, `AxisOrder = SpatialAxisOrder.XY`, `WrapBehavior = SpatialWrapBehavior.None`, `Dimension = 2`, canonical id `local-cartesian-2d-world-unit-{mapId:N}`. `ValidateDefaultLocalCartesian` (`:108–127`) is an existing machine-checkable Domain equivalent of the same predicate. |
| Machine-judgeable from the authoritative definition | ✅ Yes | All four predicate facts are typed record members/enum values (`SpatialReferenceDefinition.cs:19–24`); enums at `:34–53`. §2.1: "All four facts must be read from the bound authoritative definition; callers may not infer them from coordinate magnitudes, labels, defaults, or the absence of a projection." The "(or the exact equivalent authoritative enum/value names verified by G0)" hedge covers the minor naming deltas (`SpatialWrapBehavior.None` vs `wrap_behavior = None`). |
| `NotConfigured` keeps its original meaning | ✅ Yes | §2.1: "`ProjectionDefinition.NotConfigured` remains `NotConfigured` … MUST NOT mint or synthesize `Configured(id, version)`." Consistent with current code: `MapSceneContentProjector.cs:204–205` requires `NotConfigured`; `ProjectionDefinition.cs:18–22` is a singleton record; tests assert mapping never guesses (`PresentationContextFactoryTests.cs:66–69`). The identity adapter is a coordinate conversion, not a projection-identity mutation — no conflict with the existing projector contract. |
| No fake `Configured` identity generated | ✅ Yes | §2.1 bullet list and G1 requirement both forbid it; fail-closed on absence/mismatch. |
| §2.1 and G1 fully consistent | ✅ Yes | Both state the identical predicate: built-in Local Cartesian + XY + `world-unit` + `WrapBehavior.None`, fail-closed otherwise, no `Configured` minting. No residual "source semantics permit it" language remains. |

One wording residual (N4, P3, below): the predicate should pin "built-in" to the Domain canonical default (Dimension = 2 and the canonical id/fingerprint), since the four listed facts alone would also admit a hypothetical custom LocalCartesian/XY/world-unit/None `Dimension = 3` definition, which `SpatialReferenceRules` permits to exist (`Dimension is not (2 or 3)`, `:183`).

### F3 — Polygon EvenOdd (P2) — CLOSED ✅

| Verification point | Result | Evidence |
|---|---|---|
| Renderer actually uses EvenOdd | ✅ Yes | `MapSceneRenderer.cs:75`: `new SKPath { FillType = SKPathFillType.EvenOdd }`; all rings of one `ScenePolygonRings` are added to one path (`:76–85`), so parity applies across nested rings; fill and boundary stroke are drawn from the same path (`:87–102`). |
| G3 requires reproducing actual rendering semantics | ✅ Yes | Taskbook G3 "Polygon fill truth": hit testing MUST reproduce EvenOdd, explicitly forbids ring-index interpretation, requires G0 re-verification, and binds contract+fixtures to change together if the fill rule changes. |
| Triple nesting and boundary stroke test requirements explicit | ✅ Yes | G3: "Nested rings therefore alternate filled/unfilled regions by parity (including island–lake–land nesting)" and "Boundary stroke distance is evaluated separately from fill containment." Test matrix rows "Hit testing: … holes, vertices …" and "Snapping" support this. |
| Ring-index semantics conflict with EvenOdd | ⚠️ Handled, with one source residual | The taskbook resolves the conflict by making the renderer authoritative. However, `SceneContentModel.cs:158` still documents "ring zero is exterior and remaining rings are holes" — a stale ring-index claim that contradicts EvenOdd for ≥3 rings (see N3). |

### F4 — Snapshot binding key (P3) — CLOSED ✅ (with wording residual N1)

- §3.4 requires the exact authoritative tuple `(SceneSnapshot.SceneContentIdentity, SceneSnapshot.SceneContentVersion)` "where both members exist in the current contract", mandates G0 verification of actual member names, forbids independently reconstructed hashes/object references, and explicitly instructs: if only a single immutable SCID identity exists, bind to that exact SCID and document the absence of a separate content-version member — "do not invent one."
- Source reality: `SceneSnapshot.cs:52–61` exposes `SnapshotVersion` (publisher-scoped monotonic `long`), `SceneAssemblerVersion`, and `ContentIdentity` (`SceneContentIdentity`). There is **no** `SceneContentVersion` member anywhere in `src/` (verified by search). The fallback clause therefore is the branch that will actually execute, and it is the correct one: `ContentIdentity` is a content-derived identity (SCID/1 blank, SCID/2 computed from context + authoritative source identities), so binding to SCID alone is content-accurate.
- The guard against invention is present and effective. Residual: §3.4 could be misread as expecting a second member that happens to be named like `SnapshotVersion` (see N1).

### F5 — Camera rotation (P3) — CLOSED ✅

- G2 requires G0 to verify whether rotation is represented or reachable; if not implemented, "explicitly assert/reject non-zero rotation rather than pretending the AABB inverse is rotation-safe"; if supported, derive the query region from **all** inverse-transformed viewport corners and never only two opposite corners.
- Source: `ViewportTransform.cs` is strictly axis-aligned — `ViewportCamera(CenterX, CenterY, Zoom)` with uniform `Zoom` only; no rotation member exists; `WorldToScreen`/`ScreenToWorld` are pure scale+translate. The taskbook's "If rotation is not implemented, explicitly reject" branch is the one G0 will confirm, and the requirement is correctly stated for both branches.
- Minor wording note (N5): "pan + uniform/non-uniform scale as supported by the actual transform" — the actual transform supports uniform zoom only; the trailing qualifier saves correctness, but G0 should record the actual capability precisely.

### F6 — Index build context (P3) — CLOSED ✅

- §3.11 constrains to "small in-process lifecycle mechanisms only. No generalized scheduler, event bus, worker pool, distributed lock or multi-user concurrency." Closure F6 adds: build from an immutable captured snapshot on the existing in-process lifecycle, no new worker infrastructure, and G0 must identify and document the actual calling/thread-affinity boundary.
- This matches the existing single-machine desktop lifecycle (`MapViewportBinding` owns frame capture per §2 audit row; no worker infrastructure exists in the rendering path). No unnecessary infrastructure is introduced.

### F7 — Contract references (P3) — CLOSED ✅

- G0 inspection list includes "existing Domain geometry validators and ME-05/ME-06/ME-08 interaction contracts", and closure F7 requires citing exact document paths/revisions and distinguishing normative requirements from advisory content.
- The referenced documents exist and have multiple revisions, which confirms the requirement is necessary rather than decorative: `docs/map-editor/world-view-me-05-*` (multiple versions incl. v0.1–v0.5 of the field-dataset authority contract), `docs/map-editor/world-view-me-06-shared-interaction-and-tool-contracts-v0.1/-v0.2/-v0.3.md` plus ME-06-a…g, `docs/map-editor/world-view-me-08-spatial-operations-and-domain-integration-v0.1.md` plus ME-08-06/07/08. G0 has a real disambiguation task and the requirement to pin revisions is correct.

### F8 — Coordinate type separation (P3) — CLOSED ✅ (with editorial note)

- plan.md §10.46 (`plan.md:1160`) requires "distinct domain/map/viewport-logical/device coordinate types". The closure section binds this: "retain the plan's requirement for distinct coordinate types; 'equally strong' alternatives are not accepted unless a reviewer demonstrates equivalent compile-time non-interchangeability."
- Residual: the G1 body text still reads "Define explicit types **or equally strong compile-time boundaries** for…" — the closure section governs as the later, binding disposition, but the body wording should be aligned when V0.3 is next touched (editorial only; no ambiguity about the governing rule given the explicit closure).

---

## 2. New-risk checks

1. **Identity predicate vs actual enums/DB model/Spatial Reference — no conflict.** Predicate members map 1:1 onto `SpatialReferenceDefinitionRecord` members (`SpatialReferenceDefinition.cs:19–24`, enums `:34–53`); `ValidateDefaultLocalCartesian` proves machine-judgeability in the Domain itself. `NotConfigured` semantics are preserved and no existing code path mints `Configured`. N4 below tightens "built-in".
2. **EvenOdd vs actual `ScenePolygonRings` structure — applicable.** `ScenePolygonRings` is an ordered ring list (`SceneContentModel.cs:159–163`); the renderer adds every ring to one EvenOdd `SKPath` per polygon, so parity semantics are well-defined for the actual structure, including triple nesting. N3 records the stale doc comment.
3. **Snapshot identity/version tuple — no unnecessary double identity, one naming trap.** `SceneContentVersion` does not exist; the fallback (bind to exact SCID, document absence) prevents a double-identity design. `SnapshotVersion` is publisher-lifecycle monotonic and must not be mistaken for a content version (N1).
4. **Curve deferral vs existing formal requirements/acceptance contracts — no impact.** The projector already fails closed on `curve` family content, so no Scene-side acceptance contract can currently observe curve content; plan.md's PRA-03 entry (row 14) and §10.46 scope make no curve commitment. The deferral only documents an existing boundary.
5. **Scope — not expanded.** The PR diff adds only the V0.2 taskbook, the R1 disposition record, and two plan.md status/reference updates. Included/excluded scope lists are unchanged in substance from V0.1's structure; no new capability, gate, or dependency was added.
6. **plan.md principles preserved.** Single-machine/in-process (§3.11, F6), Windows-only pre-V1.0 gates (§3.12), serial G1→G5 execution with review gates (§9), no compatibility burden and no schema/persistence changes (§4 exclusions). Nothing in V0.2 contradicts plan.md §§2, 7, 8, 9, 10.46.

---

## 3. New findings

No P0/P1 findings. The following are P3-level follow-ups; none blocks taskbook acceptance.

### N1 — P3: §3.4 tuple names a member that does not exist; disambiguate `SnapshotVersion`

- **Evidence:** `SceneSnapshot.cs:52–61` — members are `SnapshotVersion` (publisher-scoped monotonic, increments even when content is unchanged), `SceneAssemblerVersion`, `ContentIdentity`. No `SceneContentVersion` exists (`src/` search: 0 hits).
- **Risk:** a G0 auditor mapping "content version" → `SnapshotVersion` would produce a key that over-invalidates (safe but wrong documented semantics) or, worse, a narrative that a version member exists when it does not.
- **Suggestion:** in §3.4/G0 instructions, add one sentence: "Note that `SceneSnapshot.SnapshotVersion` is a publisher-lifecycle counter, not a content version; it must not be used as the second tuple member." Keep the SCID-only fallback as written.

### N2 — P3: G3 bullet wording "fill containment with ring/hole semantics" conflicts with the binding EvenOdd paragraph

- **Evidence:** Taskbook G3 requirement bullet list ("Polygon: fill containment with ring/hole semantics plus boundary stroke distance") vs the G3 "Polygon fill truth" paragraph that forbids ring-index interpretation.
- **Risk:** an implementer skimming the bullet could reintroduce the exact ring-index reading F3 removed.
- **Suggestion:** reword the bullet to "fill containment with EvenOdd parity semantics (nested rings alternate by parity) plus boundary stroke distance". Documentation-only; the binding paragraph already governs.

### N3 — P3: stale `ScenePolygonRings` doc comment asserts ring-index hole semantics against renderer EvenOdd

- **Evidence:** `SceneContentModel.cs:158` — "One polygon: ring zero is exterior and remaining rings are holes." Renderer truth: `MapSceneRenderer.cs:75–95` — single EvenOdd path over all rings; for island–lake–land (3 rings) the third ring is *filled*, contradicting "remaining rings are holes".
- **Risk:** future implementers reading the model will encode the wrong hole semantics; this is precisely the trap F3/N2 guard against, and the stale comment will keep regenerating the confusion.
- **Suggestion:** G0 must record this comment/renderer divergence as explicit evidence, and a later reviewed documentation slice should correct the comment to EvenOdd parity semantics (no behavior change; keep it out of PRA-03 production code per the review scope).

### N4 — P3: pin the identity predicate's "built-in" to the Domain canonical default

- **Evidence:** `SpatialReferenceDefinition.cs:84–127` — the built-in default is uniquely characterized by `SpatialReferenceId = local-cartesian-2d-world-unit-{mapId:N}`, `Dimension = 2`, `PrecisionProfile = null`, `ValidDomainJson = "{}"`, `DefinitionParametersJson = "{\"origin\":\"map-local\"}"` and its fingerprint; the generic validation (`:183`) permits `Dimension = 3` definitions, and a custom LocalCartesian/XY/world-unit/None record would satisfy the four listed predicate facts while not being the built-in.
- **Risk:** the predicate as four facts alone admits a hypothetical non-built-in definition; "built-in" is currently an implicit fifth fact.
- **Suggestion:** state in §2.1/G1 that "built-in" is verified by the Domain's canonical-default identity (canonical id pattern / `ValidateDefaultLocalCartesian`-equivalent checks, including `Dimension = 2`), with exact member names recorded by G0 as already required.

### N5 — P3 (minor): G2 camera-capability wording vs actual transform

- **Evidence:** `ViewportTransform.cs:10–13,42–60` — uniform `Zoom` scalar only; no non-uniform scale, no rotation.
- **Suggestion:** when G0 records camera capability, state precisely: pan + uniform zoom, axis-aligned, inverse supported; "non-uniform scale" in the taskbook's parenthetical is currently unsupported and should not be asserted as existing behavior.

---

## 4. Verdict and gate

- **Conclusion: APPROVED_WITH_FOLLOW_UP.**
- F1–F8: all CLOSED in V0.2, each verified against source at PR HEAD `f255a4a`.
- New findings N1–N5: P3 documentation/wording follow-ups, to be absorbed by the G0 audit (N1, N3, N4, N5) or the next taskbook wording touch (N2, F8 editorial alignment).
- No P0/P1 and no core-correctness P2; therefore approval is not withheld.
- This review does not authorize implementation. Per taskbook §9 and plan.md row 14, production implementation begins only after (1) this follow-up review is accepted, and (2) G0 is completed against then-current master. This review does not merge PR #88 and does not begin PRA-03 production work.

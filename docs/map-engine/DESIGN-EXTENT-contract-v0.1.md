# DESIGN-EXTENT — Map Extent Design Contract V0.1

- Version: 0.1 (revision r2, 2026-11-30 — rebaselined at merged master; numeric open items renamed D1–D6 → **N1–N6** to free the task's D1–D6 numbering for the design decision records in §10; precision fixture plan added as §8)
- Date: 2026-11-30 (r1: 2026-11-29)
- Status: READY FOR INDEPENDENT DESIGN REVIEW — decisions proposed, not yet implemented; numeric gates remain closed until product-owner sign-off
- Work package: DESIGN-EXTENT + DESIGN-SCENE (plan.md §10 execution queue, order #10)
- Baseline: master `be78741f29e7c46ddca1fdc1a19d4ea7b47bb08b` (PR #58 merged at `20d6c81`, head `4d36eea`); all §2 code facts re-verified at this SHA (post-review commits `4d36eea`… touched Desktop orchestration/input only, not Domain/Presentation)
- Depends on: ME-01-04 V0.1; ME-05-04 V0.1; Map Space and Spatial Reference Ownership Contract V1; FOUNDATION-01A/B/C (implemented); ADR-002/003/004/005; ARCH-01 decisions accepted v1.0
- Companion contract: [DESIGN-SCENE-contract-v0.1.md](DESIGN-SCENE-contract-v0.1.md) — Scene Bounds and scene-side consumption of Map Extent are defined there by reference to this document

## 1. Problem statement

The product needs an authoritative, formal notion of "how much of the world this Map covers":

1. WP-30C shipped fit-to-window only for the transient demo fixture; formal maps have no authoritative extent, so the status bar states honestly that map size is unavailable. A formal source of "default view" and "map size" is missing.
2. PRODUCT-01 E2E-02 requires the canvas to render "its defined background and map extent/state"; the smallest correct map extent contract is PRODUCT-01 open question #3.
3. FOUNDATION-01A deliberately shipped a coordinate frame **without** a precision profile and **without** a finite valid extent, and gated both numeric decisions on this work package. The first-slice geometry insertion gate (`FirstSliceGeometryInsertionGate`) requires a precision profile, so formal POI/River/Landmass publication currently fails closed.
4. ME-05-04 §5.1 derives the LocalCartesian precision profile **from the declared world extent and smallest supported feature size** — extent must be decided before precision values can be justified.
5. Map creation and content editing are already formal, revision-tracked operations; an extent design that bypasses that history model would create a second, contradictory edit authority.

This contract defines what Map Extent **is**, where it **lives**, how it is **created, changed and validated**, and which numeric decisions remain open.

## 2. Existing code facts (re-verified at master `be78741`)

1. `MapRecord` (`WorldView.Domain/Maps/MapRecords.cs`; table `core_map`) carries `MapId`, `ProjectId`, `MapSpaceId` (immutable string identity), `SpatialReferenceId` (nullable one-time binding), `MapName`, `LifecycleStatus`, timestamps. **No extent/bounds field exists anywhere in Core Domain.**
2. `SpatialReferenceDefinitionRecord` (`MapSpatialReferenceOwnership` migration, table `core_spatial_reference`) is an immutable, project-scoped definition with `ValidDomainJson` (currently forced to `"{}"` for the built-in default), `WrapBehavior`, optional `CoordinatePrecisionProfileRecord`. Its fingerprint covers the whole definition.
3. `SpatialReferenceRules.ValidateDefaultLocalCartesian` **rejects** any default definition that carries a precision profile or a non-empty valid domain: Map creation requires the canonical 2D Local Cartesian / XY / `world-unit` frame "without an invented precision profile or finite extent".
4. The Spatial Reference ownership contract V1 §2 rule 4 states explicitly: "A Map Space is not a viewport, working scope, Map Extent, zoom level, tile set, or renderer coordinate cache." §3 rule 4 allows **multiple Maps to share one immutable definition** — therefore a per-Map extent cannot be stored inside the shared definition.
5. Map creation (`MapRules.CreateMap`) atomically produces Map + default Spatial Reference + root History + default Calendar + day-zero Configuration + Initial State baseline identity + empty revision zero + active cursor. The revision-zero fingerprint (`MapInitialStateService.EmptySnapshotFingerprint`) is deterministic over an empty member set.
6. The only formal content edit path is `MapInitialStateService` append: an immutable child revision behind expected active-revision/cursor CAS, with v2 content fingerprint and canonical operation payload; Undo/Redo are cursor moves over the revision chain (ADR-003/004; FOUNDATION-01B).
7. `FirstSliceGeometryInsertionGate` (FOUNDATION-01C-R1/R2) requires, at `ObjectCreationService.InsertObject`: Map registration + complete required-geometry membership + Map Spatial Reference **with precision profile** + verified same-Project Asset + persisted envelope evidence whose `axis_order`/`unit` equal the Map Spatial Reference's. Without an adopted profile this gate rejects every first-slice insertion — by design.
8. Geometry positions are parsed from Asset bytes as finite `double X,Y` pairs; the V1 envelope vocabulary is closed: unit `world-unit` only, axis order `XY`/`YX`; geometry families `point`, `line_string`, `polygon`, `multi_point`, `multi_line_string`, `multi_polygon`, `curve`.
9. The identifier `extent` already exists in the Domain as a **Landmass geometry role** (`location`/`centerline`/`extent` CHECK vocabulary in `core_map_initial_state_revision_asset`). This is unrelated to Map Extent; naming in this contract is chosen to avoid collision (§5.9).
10. Presentation: `SceneSnapshot` explicitly documents that it carries no map bounds/extent; `ViewportCamera`/`ViewportTransform` (Desktop, internal) are world/logical-pixel presentation state, never persisted; `ViewportDemoScene` carries fixed demo-extent constants used only by `FitCamera` for the demo fixture.

## 3. Dependency contracts

| Contract | What it fixes for this design |
|---|---|
| ME-01-04 V0.1 §3.2 | Four-way separation: **Map Extent** (formal spatial coverage of the Map) vs Working Scope vs Canvas View vs Export Area; "Extending Map Extent is a formal authoring operation"; analysis must never silently expand it. §17 leaves "maps with intentionally incomplete or unknown outer boundaries" open. |
| ME-05-04 V0.1 §5.1 | Precision is per-reference; LocalCartesian profile is derived from declared world extent + smallest supported feature size; quantization error ≤ 1/10 minimum authoring tolerance (P2-09-25 recommendation); exact values require representative fixtures, never guesses. |
| Spatial Reference Ownership Contract V1 | Map Space identity ≠ Map Extent; valid domain belongs to the immutable Spatial Reference definition; definitions are shareable and immutable; binding is one-time. |
| FOUNDATION-01A | Coordinate frame separated from precision policy; profile adoption path = "appropriate design and migration" once DESIGN-EXTENT/PRA-03 accepted. |
| FOUNDATION-01B | Immutable revision snapshots + single mutable cursor + CAS appends; authoritative reads resolve through revisions. |
| ADR-003 (command playback) | 修改三维独立：execute / existence / warning are independent dimensions; a delete must not resurrect POIs. |
| ADR-004 | Undo/Redo = operation records on strict stack semantics; the revision chain is the authoritative recovery model. |
| ADR-005 | A Branch forks world history at `parent_at`; it does not copy ancestors; a fork is another history, not a version. |
| Renderer Contract & Scene Model V0.1 §4.1/4.3 | `DomainEnvelope`/`MapEnvelope` conceptual wrappers; SceneBounds belongs to the scene snapshot, not to Map Extent. |

## 4. Ownership decisions

### 4.1 What Map Extent is

**Map Extent is the formal, rectangular spatial coverage of one Map in Map Space** — a closed axis-aligned bound `[MinX, MaxX] × [MinY, MaxY]` expressed in the Map's active Spatial Reference (unit, axis order). It answers "what part of the world does this Map formally cover" and is the anchor for default viewport framing, extent-aware diagnostics, and (later) export defaults.

### 4.2 Where it lives (decision)

**Map Extent is time-zero Initial State: a historical fact owned by the Map's root History, carried per Initial State revision, changed only by appending an immutable revision behind the active-revision/cursor CAS.**

Concretely:

- Each `core_map_initial_state_revision` row gains an optional extent fact (`NULL` = undeclared for that revision).
- Revision zero carries **no extent** (undeclared). Map creation invents nothing (FOUNDATION-01A/M1-Profile §5.2 constraint preserved).
- Declaring or changing the extent is a formal Domain operation that appends a child revision; the extent participates in the revision content fingerprint (composition version bump, §6.4).
- The active extent is read by resolving the active revision — the same authoritative read path as members, never a second read model.
- Undo/Redo and redo-branch selection apply to extent changes exactly as to member changes; a Branch forked before an extent declaration inherits the undeclared/ancestor extent by revision resolution, not by copying.

### 4.3 What it is not

- **Not Map Space** (ownership contract V1 rule 4): Map Space is the unbounded continuous domain with stable identity `map_space_id`; the Extent is a formal fact *inside* it and can be absent.
- **Not the Spatial Reference `valid_domain`**: the definition is immutable and shareable across Maps; a per-Map fact would break sharing or force definition-version churn per Map. `valid_domain` remains the reference's own declared interpretation domain and stays `"{}"` in V1.
- **Not a `core_map` column**: a mutable map-level bound outside the revision chain would be a formal fact that Undo cannot revert and Branches cannot fork — a second edit authority contradicting ADR-003/004 (rejected; §7).
- **Not Scene Bounds**: Scene Bounds are derived presentation data (companion DESIGN-SCENE contract §5); Scene Bounds may exceed Map Extent (content outside a declared extent still renders) and must never be written back as formal extent.
- **Not camera/zoom state**: `ViewportCamera` stays Desktop presentation state (WP-30C); extent influences only default framing, never formal geometry.
- **Not the Landmass `extent` geometry role**: same word, different concept; no schema or vocabulary coupling (§5.9).

### 4.4 Relation to Working Scope / Canvas View / Export Area (ME-01-04 §3.2)

| Concept | Nature | Persisted? | Changed by |
|---|---|---|---|
| Map Extent | formal Initial State fact | yes — per revision | formal extent operation (Domain) |
| Working Scope | authoring/analysis context | no (V1: ephemeral) | user navigation/analysis |
| Canvas View | camera + viewport rect | no (Desktop session state) | pan/zoom/resize |
| Export Area | output selection | deferred to Phase 11 layout contract | export workflow |

## 5. Design

### 5.1 Extent value model

```
MapExtent (Domain, immutable value):
  decimal MinX, MinY, MaxX, MaxY     // invariant decimal, mirrors precision-profile storage discipline
```

- Axis order is **not re-stated**: the extent is interpreted under the Map's bound Spatial Reference (`XY` in V1; a `YX` conversion workflow would re-declare the extent as part of that formal conversion).
- `decimal` (persisted as invariant text) is chosen over `double` to match the existing precision-profile storage rule ("Decimal values are used so the profile itself never passes through binary floating-point during validation or persistence") and because extents are hand-declared bounds, not computed geometry. The projection subsystem converts to `double` at scene-assembly time (companion contract §5.2).
- `MinX < MaxX` and `MinY < MaxY` (non-degenerate rectangles); all four values finite. No zero-width/zero-height extents in V1.
- No wrapping semantics in V1 (`WrapBehavior.None` is forced on the built-in reference); a wrap-aware extent needs a separate design and is rejected here.

### 5.2 Initialization

- Revision zero: extent **undeclared** (`NULL`).
- The first extent declaration is an explicit authoring operation (typically the creator's first action after creating a map, or a guided-initialization step — Phase 6/10 workflows may propose a candidate extent, but adoption goes through the same formal operation).
- Until declared: map size is "not declared" — the UI says so (current WP-30C status-bar honesty), fit-to-window falls back to content bounds (companion contract §6.3) or the neutral default camera.

### 5.3 Formal modification path

One new Domain operation (implementation shape deferred to its work package):

```
DeclareMapExtent(projectId, mapId,
                 expectedActiveRevisionId, expectedCursorVersion,
                 extent: MapExtent, nowUtcMs)
  → resolves active revision (fail-closed read)
  → validates extent (§5.4) and target Spatial Reference (declared, unit/axis-compatible)
  → appends immutable child revision (OperationKind = map-extent-declared|map-extent-changed)
  → CAS: mismatched expected revision/cursor ⇒ conflict rejection
```

- Same transaction discipline as member appends: all revision/cursor writes commit atomically; no partial state.
- Extent ops are ordinary revisions: they participate in Undo (cursor to parent), Redo (cursor to child), redo-branch selection, and fingerprint verification on read.
- Re-declaring an identical extent is a no-op rejection (nothing changed) — prevents cursor noise, consistent with deterministic history.

### 5.4 Validation rules

1. Finite, `MinX < MaxX`, `MinY < MaxY` (§5.1).
2. The Map has a bound Spatial Reference (fail-closed otherwise — a Map cannot declare an extent with no coordinate interpretation).
3. Unit/axis compatibility: in V1 the closed envelope vocabulary restricts the default reference to `world-unit`/`XY`; the extent is declared in exactly that unit and axis order. No unit conversion is performed implicitly.
4. **No minimum or maximum map size is adopted by this contract.** Numeric limits are product decisions (§9, open item N1) and remain ungated until sign-off; the validator is structured so a future adopted limit is one bounded rule addition, not a schema change.

### 5.5 Objects outside a declared extent (task item 8)

Per ADR-003's independent dimensions (execution / existence / warning):

- **Existence is independent of extent.** Formal objects outside a declared extent are valid formal content; they render (scene bounds are content-derived, companion contract §5.5). Extent shrink never deletes, clips or rejects existing objects, and no migration- or cascade-style reconciliation runs.
- **Warning dimension:** insertion/geometry publication whose envelope lies entirely outside the declared extent produces a structured, non-blocking diagnostic surfaced through the application layer; partial overlap produces no diagnostic. The warning is advisory state at the application boundary — it is not a Domain rejection and not persisted as formal history.
- **Comparison slack (r2):** the entirely-outside comparison is advisory arithmetic at the application boundary: the `decimal` extent is converted to `double` for the check against the parsed envelope, and the comparison uses the adopted precision profile's maximum quantization error as slack — an envelope within one quantization step of the boundary is not reported. Without an adopted profile the comparison is exact. This keeps quantization-level boundary contact from being flagged as a violation (ties D3's quantization budget to D6's diagnostic); the formal Domain layer performs no extent comparison at all.
- Rationale: ME-01-04 requires boundary assumptions to be *marked*, not enforced silently; hard rejection would make the extent a precondition for content and would convert an advisory world-model fact into an edit blocker. The alternative (hard reject) is recorded in §7 as the rejected option.
- Insertion while **undeclared**: no extent diagnostic is produced (there is nothing to violate); declaring an extent later that leaves existing content outside retroactively surfaces the warning at the declaration review, not retroactively against past operations.

### 5.6 Camera navigation impact (task item 10)

- **No hard clamping in V1.** Panning/zooming beyond the extent is not blocked; the camera remains free presentation state. Clamping policy belongs to ME-06/PRA-03 interaction design and is explicitly deferred.
- **Default behavior changes only in defaults, not in freedom:** when an extent is declared, "fit to map" centers on the extent rect with a margin and derives zoom from it (replacing the current demo-only `FitCamera` for formal maps); when undeclared, the existing fallbacks apply (content bounds → neutral default camera).
- The renderer may optionally draw an extent frame later as a **presentation-only overlay** (explicit `presentation:` provenance per Renderer Contract §4.2); V1 scene content does not include it.

### 5.7 Precision profile adoption path (task items 3–4; the fail-closed gate)

This contract fixes the **mechanism and ownership** of the precision profile but does **not** adopt numeric values (§9, open items N2–N5):

1. Ownership stays where FOUNDATION-01A put it: an immutable, versioned `CoordinatePrecisionProfileRecord` attached to the Spatial Reference definition; all-or-none persistence; fingerprint-covered.
2. Adoption is a formal, provenance-recorded act: a new immutable definition **version** bound to the Map via the existing conversion workflow — never an in-place mutation of a referenced definition (ownership contract V1 §3 rule 6).
3. Derivation input order is fixed: **declared extent first, then smallest supported feature size, then quantization error ≤ 1/10 tolerance** (ME-05-04 §5.1 + P2-09-25). Declaring the extent is therefore the prerequisite for a *justified* profile on a LocalCartesian map; adopting a profile without a declared extent requires the product owner to justify a default extent-independent profile explicitly (recorded as open item N6).
4. Until adoption, `FirstSliceGeometryInsertionGate` keeps failing closed, and Field Revision publication keeps requiring the profile — unchanged behavior, unchanged tests.
5. Numeric profile values are **not set by this document**: they must come from representative World/Region/Locality/Site fixtures and platform tests (ME-05-04 §11 gate 1). Only test-local DB fixtures may install a test profile (plan.md §12), unchanged.

### 5.8 Interaction with map creation and branches

- `MapRules.CreateMap` is **unchanged**: the built-in reference still ships with `ValidDomainJson = "{}"` and no profile; `ValidateDefaultLocalCartesian` keeps rejecting invented profiles/extents **at creation**. This rejection targets creation-time invention, not later formal declaration through §5.3 — no conflict.
- Branches: extent participates in revision resolution, so a branch forked at `parent_at` sees the extent of the ancestor revision at the fork boundary (ADR-005 closed-boundary inheritance); extent changes after the fork are branch-local history. No ancestor copying (ADR-005 rule 3).
- Checkpoint/reconstruction semantics are inherited from the revision model; no extent-specific replay rule is introduced.

### 5.9 Naming

The Domain-side type is `MapExtent`; persistence column `map_extent_json` (canonical JSON object) on the revision table. The existing `geometry_role = 'extent'` CHECK vocabulary is **not** renamed (it is asset-envelope vocabulary frozen by FOUNDATION-01C-R2.2) — the collision is documentation-managed: "Map Extent" always means this contract's concept; bare "extent" in geometry contexts continues to mean the Landmass role.

## 6. Data structures and interfaces

### 6.1 Domain

```csharp
public sealed record MapExtent            // immutable value; decimal MinX/MinY/MaxX/MaxY
public static class MapExtentRules        // Validate(MapExtent), TryParse/ToCanonicalJson
// MapInitialStateService:
public static ... DeclareMapExtent(...expectedActiveRevisionId, expectedCursorVersion, MapExtent, nowUtcMs)
// MapInitialStateRevisionRecord gains:
public string? MapExtentJson { get; }     // NULL = undeclared; canonical JSON when declared
```

### 6.2 Persistence

- `core_map_initial_state_revision.map_extent_json TEXT NULL` + CHECK (canonical object or NULL) — one forward migration plus regenerated model snapshot (EF rule: model change ⇒ migration + snapshot together).
- Fingerprint composition version bump (v2 → v3) so the extent is content-bound; historical v2 revisions keep verifying under their own persisted version (the established per-revision schema-version dispatch pattern).
- No changes to `core_map`, `core_spatial_reference`, or any asset table.

### 6.3 Application / read projection

- The map read model (used by the workspace UI) gains `MapExtent? DeclaredExtent` resolved from the active revision; "undeclared" is a distinct state, not null-as-zero.
- Extent warnings (§5.5) are application-layer evaluation over (declared extent, object envelope) — computed at read/insert-confirmation time, never persisted as formal history.

### 6.4 Presentation consumption

Defined by the companion contract (DESIGN-SCENE §5–6): the scene assembler receives the declared extent (or absence) as assembly input and derives default framing; Scene Bounds remain independent.

## 7. Alternatives considered and rejected

| Option | Why rejected |
|---|---|
| **A. `core_map` extent columns (map-level metadata)** | A formal authoring fact outside the revision chain: Undo cannot revert it; branches cannot fork it; needs its own concurrency mechanism; creates a second content-edit authority contradicting FOUNDATION-01B/ADR-003/004. |
| **B. Spatial Reference `valid_domain`** | Definitions are immutable and shared across Maps (ownership contract V1 §3 rule 4); per-Map extent would force definition-version churn and break sharing. `valid_domain` semantically means "where this reference's interpretation is valid", not "what this Map covers". Also contradicts the explicit ownership-contract statement that Map Space ≠ Map Extent. |
| **C. Default extent at creation (e.g. fixed rectangle)** | Violates FOUNDATION-01A/M1-Profile: "do not invent a frame rectangle"; invents a world fact no creator stated; would also pre-empt the extent→precision derivation with an arbitrary number. |
| **D. Hard-reject objects outside a declared extent** | Converts an advisory boundary into an edit blocker; makes extent a precondition for content; conflicts with ADR-003's independent existence dimension and ME-01-04's mark-don't-silently-enforce philosophy. Kept as a future policy option only if product evidence demands it. |
| **E. Presentation-owned extent (viewport fixture like the demo constants)** | A derived cache would own a formal world fact; renderer reading/writing formal truth violates the architecture boundary (plan.md §2.2). |

## 8. Precision validation fixture plan (proposal)

The numeric decisions N2–N4 may only be adopted from measured evidence, never invented. This section fixes the fixture structure and derivation procedure that must produce that evidence (task §五 items 8–10; ME-05-04 §11 gate 1). It adopts **no numeric values itself**.

### 8.1 Fixture set (aligned with ME-01-04 working scopes)

Four representative fixtures, each a declared extent + smallest supported feature size + minimum authoring tolerance + vertex-spacing profile:

| Fixture | Coverage | Smallest meaningful feature | Notes |
|---|---|---|---|
| F-WORLD | continental/world map | coastline detail / smallest named island | largest magnitude extent; worst-case quantization at extreme coordinates |
| F-REGION | one region | minor tributary / smallest administrative polygon | mid magnitude |
| F-LOCALITY | settlement-scale | block / building group | dense vertex spacing |
| F-SITE | site / building surroundings | doorway / furniture-scale feature | smallest feature scale; drives the tightest quantization bound |

Each fixture pins and records: exact `decimal` extent values, smallest feature size, minimum authoring tolerance, vertex-spacing distribution (minimum/median), and canonical serialized payload size.

### 8.2 Derivation procedure (auditable arithmetic)

For each fixture *i*: the upper bound on quantization error is `q_i = t_i / 10` (P2-09-25). Given the extent magnitude `E_i` and a candidate decimal-places count `p_i`, the worst-case quantization step at the extreme coordinate is `10^-p_i · |E_i|`; adoption requires `10^-p_i · |E_i| ≤ q_i`, giving `p_i ≥ log10(|E_i| / q_i)`. Rounding-mode candidates (half-even vs half-away-from-zero) are compared on decimal round-trip stability and fingerprint stability of the canonical serialization.

**Worked examples (derivation demonstrations only — NOT adopted values):** if a World fixture declares `|E| = 10^6` units with `t = 1` unit, then `q = 0.1` and `p ≥ 7` (step `10^-7·10^6 = 10^-1`). If a Site fixture declares `|E| = 10^3` with `t = 10^-2`, then `p ≥ 5`. These show the method; the actual inputs come from the fixtures, not from this document.

### 8.3 Error budget table (per fixture)

| Component | V1 status |
|---|---|
| Quantization error (storage/canonical form) | bounded by the adopted profile (`≤ q_i`) |
| Domain→map projection error | zero (identity under bound LocalCartesian reference) |
| Render approximation error | zero for V1 content path (no curve flattening; straight segments exact) |
| Advisory out-of-extent comparison slack (§5.5) | = adopted quantization error |
| Total formal error budget | ≤ minimum authoring tolerance `t_i` |

### 8.4 Platform evidence and adoption gate

- Run all fixtures on Windows and macOS, Debug and Release: canonical serialization byte equality (CRS-011), fingerprint stability, and decimal→double boundary round-trip cases (EXT-015/016).
- N2/N3 are submitted for product-owner sign-off **only** with this evidence attached. Test-local profile fixtures continue to follow the existing rule: test databases only, never a production code path (FOUNDATION-01C §4; plan.md §12).

## 9. Open numeric decisions requiring product-owner sign-off (N1–N6)

*(Renamed from D1–D6 in r2: the work-package task statement reserves D1–D6 for the design decision records in §10; these numeric gates were previously at risk of colliding with that numbering.)*

| ID | Decision | Constraint/basis |
|---|---|---|
| N1 | Maximum and minimum map size (extent bounds limits), if any | Must come from representative world-size fixtures; no value is invented here (task constraint) |
| N2 | Precision profile numeric values (quantization error, tolerance, smallest feature size) | ME-05-04 §11 gate 1: derive from World/Region/Locality/Site fixtures + platform tests (§8) |
| N3 | Rounding mode and numeric representation | P2-09-25 recommendation pending fixture evidence (§8.2) |
| N4 | Whether the first adopted profile is extent-derived per map or one project-level default profile | §5.7 rule 3; extent-independent default needs explicit justification |
| N5 | Geographic-reference angular ground-error policy | ME-05-04 §5.1; only relevant if non-LocalCartesian references are adopted (not in V1) |
| N6 | Whether an extent diagnostic (§5.5) should additionally block first-slice publication (currently advisory-only) | Product call after first authoring slices |

## 10. Task design decision records (D1, D2, D3, D6)

The work-package task statement requires decision records D1–D6. D4 and D5 live in the companion scene contract; this section records the four extent-side decisions in the required shape (problem / options / recommendation / rationale / impact / acceptance).

### D1 — Does Map Extent belong to the Initial State revision history?

- **Problem & impact:** a formal "what does this Map cover" fact is required (default framing, map-size status, PRODUCT-01 E2E-02). Placing it outside the revision chain would create a second edit authority that Undo cannot revert and Branches cannot fork, contradicting FOUNDATION-01B/ADR-003/004/005.
- **Options:** (A) `core_map` columns; (B) Spatial Reference `valid_domain`; (C) default extent invented at creation; (D) presentation-owned extent; (E) per-revision Initial State fact (`NULL` = undeclared). A–D are rejected in §7 with reasons.
- **Recommendation:** **E** (§4.2): every revision carries an optional extent; revision zero has none; changes append immutable revisions behind the existing CAS; fingerprint composition v2→v3 binds the extent.
- **Rationale:** exactly reuses the member-revision machinery (CAS, fingerprints, Undo/Redo cursor moves, ADR-005 fork-boundary resolution) with zero new mechanisms; preserves the FOUNDATION-01A/M1-Profile constraint that creation invents nothing; gives ME-01-04 §3.2's "extending Map Extent is a formal authoring operation" its single authoritative home.
- **Impact:** Domain — `MapExtent` value + `MapExtentRules` + `DeclareMapExtent` (§6.1); DB — one forward migration adding a nullable column + CHECK, snapshot regeneration, fingerprint composition bump (§6.2); Renderer — none (read-only consumption via the read projection); no changes to `core_map`, `core_spatial_reference`, or asset tables.
- **Acceptance:** EXT-001…EXT-014 (§13).

### D2 — How is the precision profile defined and validated?

- **Problem & impact:** `FirstSliceGeometryInsertionGate` fails closed for all formal geometry until a profile exists; inventing decimal places or tolerances would be un-justified policy.
- **Options:** (A) one global decimal-place count (forbidden by ME-05-04 §5.1); (B) hard-coded per-Map values; (C) fix the mechanism + adopt values only from representative fixture evidence via product sign-off.
- **Recommendation:** **C** (§5.7, §8): mechanism stays where FOUNDATION-01A put it (immutable versioned `CoordinatePrecisionProfileRecord` on the Spatial Reference definition, all-or-none, fingerprint-covered); derivation order extent → smallest feature → quantization ≤ 1/10 tolerance; adoption via a new immutable definition version through the existing one-time binding replacement rule.
- **Rationale:** separation of frame from policy is the implemented FOUNDATION-01A design; ME-05-04 §5.1 mandates per-reference profiles derived from extent + feature size; the fail-closed gate then converts to passing with **no code change** — adoption is a data-level act.
- **Impact:** no schema change to adopt (profile columns already exist); the gate (`FirstSliceGeometryInsertionGate`, Field Revision gate) is untouched; fixture plan §8 produces the evidence.
- **Acceptance:** §8 fixture evidence + ME-05-04 §11 gate 1; until N2–N4 sign-off the gate keeps failing closed (unchanged behavior and tests).

### D3 — How do coordinate quantization and tolerance coordinate?

- **Problem & impact:** mixing quantization, authoring tolerance, hit-test, snap and render tolerances corrupts each other's semantics (ME-05-04 §5.3 forbids reuse).
- **Options:** (A) one global epsilon; (B) per-purpose tolerance taxonomy + derivation chain.
- **Recommendation:** **B** (§8.3): keep ME-05-04 §5.3's seven categories separate; LocalCartesian quantization error ≤ 1/10 minimum authoring tolerance (P2-09-25); the advisory out-of-extent comparison uses the adopted quantization error as slack (§5.5 r2); rounding mode from fixture evidence (N3).
- **Rationale:** quantization is storage semantics, tolerance is validation semantics — the 1/10 rule keeps storage noise an order below the smallest distinction authoring can express; the slack rule prevents the advisory diagnostic from flagging quantization-level contact.
- **Impact:** no schema effect; gives PRA-03 its tolerance boundary (hit/snap stay logical-pixel, never map-unit); one advisory comparison site in the application layer.
- **Acceptance:** §8 error-budget table; EXT-015/EXT-016; CRS-010.

### D6 — Are out-of-extent objects warned or blocked by default?

- **Problem & impact:** once an extent is declared, the system must decide whether outside content is rejected, silently allowed, or allowed-with-warning; this decides whether the extent becomes a precondition for content.
- **Options:** (A) hard reject / invalidate outside content; (B) no diagnostic at all; (C) structured advisory warning, non-blocking, not persisted as formal history.
- **Recommendation:** **C** (§5.5): existence is independent of extent (ADR-003's independent dimensions); outside objects remain valid formal content and render (scene bounds are content-derived); extent shrink never deletes or clips; insertion entirely outside produces a structured non-blocking diagnostic; partial overlap produces none; undeclared produces none.
- **Rationale:** ME-01-04 requires boundary assumptions to be *marked*, not silently enforced; hard rejection would convert an advisory world-model fact into an edit blocker (rejected option §7-D); whether to additionally block publication is deferred as N6 with a product-evidence gate.
- **Impact:** no Domain rejection path; diagnostics computed at the application boundary at read/insert-confirmation time; Renderer unchanged.
- **Acceptance:** EXT-008, EXT-009, EXT-015, EXT-016; SCN-014 on the scene side.

## 11. Invariants

1. Map Extent exists only as a per-revision Initial State fact; no authoritative extent lives outside the revision chain.
2. Revision zero has no extent; nothing invents one at creation.
3. Every extent change is an immutable revision behind CAS; Undo/Redo/branch semantics are exactly the member semantics.
4. Extent interpretation is bound to the Map's active Spatial Reference (unit/axis); no implicit conversion.
5. Scene Bounds are never written back as Map Extent; camera state is never persisted as extent.
6. Numeric limits (N1) and precision values (N2–N5) remain unset until product-owner adoption; the gate stays fail-closed.
7. Declaring an extent never mutates, deletes or clips existing formal content.

## 12. Error handling

| Condition | Outcome |
|---|---|
| CAS mismatch (stale expected revision/cursor) | typed conflict rejection; caller refreshes and retries — identical to member appends |
| Non-finite / degenerate extent | argument rejection before any write |
| Extent declaration on a Map without Spatial Reference | conflict rejection (fail-closed) |
| Identical-extent re-declaration | conflict rejection (no-op guard) |
| Corrupt `map_extent_json` on read | `CoreDomainDataException` (fail-closed read, same as fingerprint mismatch) |
| Fingerprint mismatch involving extent | read path rejects (fail-closed) — no silent tolerance |

## 13. Test scenarios

| ID | Scenario | Expected |
|---|---|---|
| EXT-001 | Revision zero of a new map | extent undeclared; read model reports "not declared" |
| EXT-002 | Declare extent on empty map | new revision; fingerprint v3 covers extent; cursor advanced |
| EXT-003 | Undo after declaration | active revision reverts to parent; extent undeclared again |
| EXT-004 | Redo / redo-branch selection with extent revisions | deterministic selection identical to member revisions |
| EXT-005 | CAS conflict (stale expected cursor) | typed rejection; no revision appended |
| EXT-006 | Degenerate/NaN/∞ extent | argument rejection, no write |
| EXT-007 | Extent declaration without bound Spatial Reference | conflict rejection |
| EXT-008 | Object outside declared extent | insertion succeeds; structured warning available at application layer; no formal-history record of the warning |
| EXT-009 | Shrink extent past existing objects | objects untouched; warnings recomputed at read time |
| EXT-010 | Branch forked before/after extent revision | fork-boundary extent resolution per ADR-005; no ancestor copy |
| EXT-011 | v2 (legacy) revision read after migration | verifies under persisted v2 composition; untouched |
| EXT-012 | Identical-extent re-declaration | rejected as no-op |
| EXT-013 | Migration: forward-only; snapshot regenerated | pending-model-changes guard passes; migration-count assertions updated |
| EXT-014 | Camera pan/zoom beyond declared extent | free navigation unchanged; only default framing uses extent |
| EXT-015 | Envelope exactly at the extent boundary, or within one quantization step of it | no warning (advisory comparison slack honored; §5.5 r2) |
| EXT-016 | Advisory arithmetic audit | decimal extent → double conversion is application-layer only; no formal-layer extent comparison exists anywhere |

## 14. Non-goals

- No wrap/periodic extents; no multi-polygon or non-rectangular extents (a future extent-shape revision would be a new design).
- No Working Scope, Export Area, or extent-frame overlay persistence.
- No precision-profile numeric adoption; no max/min size adoption.
- No extent-based insertion blocking (§7 D).
- No changes to `valid_domain` semantics or the built-in reference; no Spatial Reference conversion workflow (prerequisite for profile adoption via a new definition version remains the existing one-time binding replacement rule).
- No PRA-03 projection/culling work and no camera clamping.

## 15. Downstream implementation dependencies

1. **WP-40-B1** consumes: the read projection's declared-extent/undeclared state (default framing) and content-derived Scene Bounds; blocked features it must not fake: map-size status item uses extent when declared, content bounds otherwise.
2. **First-slice authoring** (the three geometry types) stays blocked until N2–N4 adopt a profile via a new definition version; test fixtures may install test-local profiles (unchanged rule).
3. **PRA-03** may later use the extent for culling policy; no dependency is created here.
4. **Phase 11 (Export)** will define Export Area; it must reference this contract's Map Extent, not redefine it.
5. Implementation of this contract (migration §6.2, Domain op §6.1, read model §6.3) is its own follow-up work package after product-owner sign-off of the open decisions it needs (N1 is not a prerequisite for the schema; N2–N4 gate profile adoption only). **Sequencing consequence for WP-40-B1:** real formal content can only exist after a profile is adopted (the insertion gate fails closed otherwise), so WP-40-B1 depends on both this contract's implementation package and the N2–N4 adoption — see the companion contract §12.

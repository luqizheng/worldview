# Map Space and Spatial Reference Ownership Contract V1

- Status: Implemented in PR #11: Domain records/rules, SQLite adapter, EF mapping and generated migration; V1 LocalCartesian precision policy is adopted by DESIGN-EXTENT V0.1 r10, while production Profile Adoption remains an implementation gate
- Date: 2026-11-22
- Revised: 2026-12-01 — §4.2 / §7 / §8 / §9: aligns ownership and adoption lifecycle with DESIGN-EXTENT V0.1 r10; adds immutable exact-decimal provenance and canonical-string fingerprint requirements. The existing empty-Map adoption/readoption lifecycle remains unchanged.
- Scope: Map Space identity, Map-to-Spatial-Reference binding, immutable project-scoped Spatial Reference definitions, and Field Revision validation
- Depends on: ME-01-04 V0.1; ME-05-01 V0.5; ME-05-04 V0.1; P2-09-30; P2-09-34

## 1. Purpose

Resolve the ownership boundary needed by Field Revision publication without inventing a separate GIS hierarchy or confusing Map identity, Map Space, and Spatial Reference.

The governing distinctions are:

- Map is the Core Domain aggregate/owner.
- Map Space is the continuous spatial domain belonging to one Map.
- Spatial Reference is the immutable coordinate interpretation definition used by that Map Space.
- Grid and Field Revision are datasets defined inside that Map Space; they do not own or redefine the Map's coordinate reference.

## 2. Map Space ownership

ME-01-04 adopts one continuous Map Space for one Map, with World/Region/Locality/Site treated as working scopes rather than separate spatial databases or independent Map Spaces.

Therefore V1 uses these rules:

1. Each Map has exactly one stable Map Space identity.
2. The Map Space identity is stored as a typed `map_space_id` property on the owning `core_map` row. It is not a separate independently mutable aggregate/table in V1.
3. `map_space_id` is distinct from `map_id`; it is generated once at Map creation and remains immutable.
4. A Map Space is not a viewport, working scope, Map Extent, zoom level, tile set, or renderer coordinate cache.
5. Multiple Field Datasets in one Map share the same Map Space identity but may have different grids, coverage and resolution.
6. A Map Space cannot be shared between Maps in V1. Identical source bytes may be reused, but each Map retains its own Map Space and Field Dataset ownership.
7. Future multi-space Maps require a separate explicit product/domain decision; they are not implied by this V1 contract.

The Map Space ID in a Field Revision manifest must exactly match the owning Map's `map_space_id`.

## 3. Spatial Reference ownership

ME-05-04 defines a Spatial Reference as an immutable, project-scoped definition that remains locally available once referenced. V1 persistence should reflect that:

1. Add a project-scoped `core_spatial_reference` definition record.
2. Each definition has a stable `spatial_reference_id`, owning `project_id`, immutable definition version, reference kind (`Geographic`, `Projected`, or `LocalCartesian`), coordinate unit, axis order, valid domain, wrap/discontinuity behavior, dimensionality, optional vertical-reference identity, coordinate precision-profile identity, definition parameters, provenance and canonical content fingerprint.
3. The typed fields above are queryable and constrained. Projection/datum-specific parameters may use a bounded, versioned JSON extension until their typed vocabulary is justified; the extension must not replace the typed identity, units, axis, domain, version or hash.
4. A project may have multiple Spatial Reference definitions; multiple Maps may reuse the same immutable definition.
5. A Map may exist during initial setup without a Spatial Reference binding. Before any Field Revision can be published, it must have exactly one active binding. The binding is stored on `core_map` as `spatial_reference_id`, with a same-Project restrictive foreign key to `core_spatial_reference`. The column is nullable only for this explicit unconfigured state.
6. Changing a Map's active Spatial Reference is a formal operation, never an in-place edit to the referenced definition. While the Map has no coordinate-bearing content (§7 lifecycle), re-adoption through the atomic `AdoptDefinition` operation creates a new immutable definition and rebinds only that Map. Once coordinate-bearing content exists, the change is a formal conversion/migration operation creating a new identity; existing immutable Assets and Field Revisions retain their original reference identity.
7. Deleting a Spatial Reference that is referenced by a Map or immutable Asset/Revision is prohibited. Definitions are retired, not mutated or hard-deleted.

A Field Revision's `spatial_reference_id` must match its owning Map's active Spatial Reference at publication time. The revision still snapshots the ID so its interpretation remains immutable after a later Map-level conversion.

## 4. Vertical reference and coordinate precision

### 4.1 Vertical reference

ME-05-04 describes an optional vertical reference as part of the Spatial Reference definition; P2-09-30 requires elevation to pin a stable `vertical_reference_id`.

V1 therefore stores the optional vertical-reference identity in the immutable Spatial Reference definition rather than creating an independent global vertical-reference catalog prematurely.

- The identity is stored in the immutable Spatial Reference definition and is validated against the elevation manifest at publication.
- The canonical Field manifest must include `spatial.vertical_reference_id` and it must exactly match the Spatial Reference definition.
- Elevation without a vertical reference is invalid for new formal publication.
- `unit` (m or ft) is the numeric elevation sample unit. It is not a vertical datum/reference and does not replace `vertical_reference_id`.
- Land/water categorical fields omit both elevation unit and vertical reference.
- If a future requirement needs independently shared vertical reference definitions, separate versioned entities may be introduced through an explicit migration/ADR; V1 does not assume that need.

### 4.2 Coordinate precision profile

ME-05-04 states that precision is selected per Spatial Reference and authoring scale.

- The immutable Spatial Reference definition owns the selected `coordinate_precision_profile_id` and its versioned profile values.
- The canonical Field manifest snapshots that ID in `spatial.coordinate_precision_profile_id`.
- The ID in the manifest must match the profile selected by the referenced Spatial Reference definition.
- Coordinate precision is not the same as elevation sample precision or `value_encoding.profile_id`.
- V1 precision policy is normative in `docs/map-engine/DESIGN-EXTENT-contract-v0.1.md` §5.7/§8 (r10): L0 author input, no World/Region/Locality/Site tier table; the author supplies positive `s`, the system derives exact `t=s/2` and `Q=s/20`, adopts `MidpointRounding.ToEven`, computes exact `p*`, and stores `decimal-fixed/<p*>`.
- Profile Adoption requires a declared Extent and the exact capability-coverage gate `t≥10·u·M`, in addition to the existing representability and per-coordinate publication checks. Extent is provenance and capability coverage only, not a geometry legal domain.
- **Immutable adoption provenance.** The existing SpatialReferenceDefinitionRecord.ProvenanceJson carries source Map ID, source Extent revision ID and four Extent edges, author-supplied s and its source, derived t/Q, ToEven, p*, NumericRepresentation, derivation-rule ID and Gate M inputs/result. It is bound to the new immutable definition identity and is never rewritten by later Extent revisions, clear, Undo or Redo. Decimal values are canonical JSON strings using DESIGN-EXTENT §8.1; do not serialize them as JSON numbers.
- **Fingerprint exactness.** DefinitionFingerprint must include all three Profile decimal values and the complete ProvenanceJson. The Profile decimal values are canonical decimal JSON strings in the JCS payload, not JSON numbers, because RFC 8785 canonicalizes JSON numbers through IEEE-754 binary64. JCS canonicalizes the surrounding JSON structure; SHA-256 covers canonical UTF-8 bytes. Distinct System.Decimal values that collapse to one binary64 value must still produce different fingerprints; equivalent decimal lexemes must canonicalize to the same fingerprint.
- **Implementation gate.** The current SpatialReferenceRules.ComputeFingerprint path serializes Profile decimals as JSON numbers before JCS and therefore does not yet satisfy this exactness requirement. Profile Adoption and decimal-exact geometry publication must remain blocked until the implementation uses canonical decimal strings and the collision/equivalent-lexeme tests pass. No legacy fingerprint compatibility is required because no production Profile-bearing data exists.
- These decisions close the numeric policy question; they do not implement the production Profile Adoption workflow or decimal-exact geometry writer. A non-empty profile ID alone still does not prove adequacy.

## 5. Field Revision owner-context validation

For every new formal Field Revision publication, Core Domain must verify in one consistent owner context:

1. The Project and Map exist and the Map belongs to the Project.
2. The Map has a non-empty stable `map_space_id`.
3. The Map's Spatial Reference exists, belongs to the same Project and is immutable/available.
4. Manifest `spatial.map_space_id` equals the Map's `map_space_id`.
5. Manifest `spatial.spatial_reference_id` equals the Map's active `spatial_reference_id`.
6. Manifest `spatial.coordinate_precision_profile_id` equals the profile pinned by that Spatial Reference definition.
7. For elevation, manifest `spatial.vertical_reference_id` equals the optional vertical-reference identity in that Spatial Reference; absence is a validation failure.
8. For elevation, `field.unit` is one of the descriptor-approved units.
9. Grid coordinates, resolution and alignment are validated against the Spatial Reference's coordinate unit, axis order, domain and precision profile. The validation must not silently transform or round coordinates.
10. Existing published revisions are immutable and retain their original snapshot IDs.

The initial release has no historical user data. Every newly published Field Revision must satisfy the complete canonical manifest and owner-context contract. The Domain service and SQLite transaction both validate the Map Space, active Spatial Reference, precision-profile identity and vertical-reference identity.

## 6. Proposed relational shape

The first EF schema iteration should add:

- `core_map.map_space_id`: required unique stable identity.
- `core_map.spatial_reference_id`: nullable only until the initial binding is established; same-Project FK enforcement applies whenever it is non-null.
- `core_spatial_reference`: immutable project-scoped reference definition records, keyed by (project_id, spatial_reference_id), with typed reference/profile fields and a canonical content fingerprint.
- Restrictive FKs from Field Dataset/Revision owner context to Map/Spatial Reference where the exact existing schema permits; keep revision snapshot IDs for immutable interpretation.
- No standalone `core_map_space` table in V1.
- No independent vertical-reference table in V1; its immutable definition is carried by the Spatial Reference record.
- No hard-delete cascade for spatial reference definitions.

Implemented EF migration: `20261122140144_MapSpatialReferenceOwnership`. It was generated by `dotnet ef migrations add MapSpatialReferenceOwnership`; the generated Designer and `CoreDomainDbContextModelSnapshot` were committed by the CLI workflow. Decimal precision-profile values are persisted as invariant text to avoid SQLite binary-float conversion.

## 7. Initial database, Map creation and the binding lifecycle

- New Map creation generates one independent stable Map Space ID.
- The Map is initially spatially unconfigured (`spatial_reference_id = NULL`) until an explicit existing/new project-scoped definition is selected and bound through `MapSpatialReferenceService.BindInitial`.
- **Binding lifecycle (revised 2026-11-30; supersedes the former "one-time binding / no-rebind" rule, per WP-DESIGN-EXTENT-R1-EMPTY-MAP-READOPTION-CLOSURE — the product decision is Plan B of R1 review P1-1):**
  1. **Initial configuration.** An unbound Map may bind one already-registered definition through `MapSpatialReferenceService.BindInitial` / `ICoreDomainDatabase.BindMapSpatialReference` (one-time initial setup; no current binding exists to compare or preserve).
  2. **First adoption and empty-Map readoption.** While the Map has no coordinate-bearing content (clause 4), `MapSpatialReferenceService.AdoptDefinition` / `ICoreDomainDatabase.AdoptMapSpatialReference` atomically creates a **new immutable Map-specific definition** and updates the binding in **one transaction** — Built-in Default → V1, V1 → V2, V2 → V3 and so on. Every adoption creates a new identity; no existing definition is ever modified; no unconditional rebind path exists and the empty-Map checks cannot be bypassed by callers (all preconditions are re-read and enforced inside the committing transaction). `BindInitial` cannot replace a non-default binding.
  3. **Coordinate-frame invariance.** Adoption requires the candidate definition to be coordinate-frame equivalent to the current binding: reference kind, coordinate unit, axis order, dimension, wrap behavior, vertical reference identity, valid domain, definition parameters and measurement capabilities must all match (canonical-JSON fields are compared after canonicalization, so text equality is semantic equality). Only identity, definition version, precision profile, provenance and creation time may differ — the precision profile is exactly what adoption changes. A coordinate-frame change always requires the separately designed coordinate-conversion workflow; if frame equivalence cannot be proven, the operation is rejected (fail-closed).
  4. **Coordinate-bearing content (same predicate in contract, implementation and tests).** A Map has coordinate-bearing content when it has (a) any Map Object registration row, (b) any Initial State revision member that references a coordinate-bearing geometry Asset — persisted evidence: `core_map_initial_state_revision_asset` rows; revision rows are immutable and permanently retained, so members of revisions that are no longer active after Undo still block readoption — or (c) any Field Dataset row. A declared Map Extent (Initial State revision fact) is not coordinate-bearing content. With coordinate-bearing content, any direct binding replacement is rejected (fail-closed); the change must go through the separately designed coordinate-conversion workflow.
  5. **Atomicity.** The definition insert and the binding update are one transaction; any precondition failure or write failure rolls back completely — no unreferenced orphan definition is left behind, and the previous binding and its fingerprint remain unchanged.
  6. **Profile Adoption validation (DESIGN-EXTENT r10).** The Profile Adoption path must capture the current active Extent revision and exact four edges, require a valid non-degenerate rectangle, validate author-supplied positive s, exact t=s/2, Q=t/10, Q1/Q2, ToEven and p*, then apply Gate M using exact integer/rational arithmetic. The immutable adoption provenance and candidate DefinitionFingerprint must be validated before insertion. The committing transaction must re-read the active Extent revision identity and reject if it differs from the provenance snapshot; it must also re-enforce the empty-Map content predicate and coordinate-frame equivalence. No candidate definition is inserted and no binding changes on any failure. BindInitial remains only the initial-configuration path and cannot bypass Profile Adoption validation. Because the current code baseline has no authoritative Map Extent revision state or active-Extent read model, the separate Map Extent schema/operations package defined by DESIGN-EXTENT §15 step 1 is a mandatory predecessor to implementing this Profile Adoption path.
- Field Revision metadata must reference the Map's established Map Space and Spatial Reference definitions at publication.
- Do not infer an EPSG code, Earth datum, unit, vertical datum or precision profile from a Map name, fixture string or filename.
- A Map without a resolvable Spatial Reference definition cannot publish a Field Revision.
- The initial release has no historical user data; no backfill or compatibility dual-read is implemented.

## 8. Acceptance tests

- One Map has exactly one stable Map Space ID; two Maps cannot share it.
- Multiple Field Datasets within one Map share the Map Space ID but retain independent grids/resolution.
- Multiple Maps in one Project may share one immutable Spatial Reference definition.
- Cross-Project Spatial Reference binding is rejected.
- A Map cannot publish a Field Revision whose Map Space or Spatial Reference differs from its owner context.
- Elevation requires a vertical reference that matches the immutable Spatial Reference definition.
- Land/water does not acquire elevation unit/vertical-reference semantics.
- Coordinate precision profile identity must match the Spatial Reference; profile values and adequacy must satisfy DESIGN-EXTENT V0.1 r10, including exact author-input derivation, Gate M, immutable provenance and canonical decimal-string fingerprinting. The current numeric-JSON fingerprint implementation is not sufficient for Profile Adoption.
- The Domain persistence port exposes Spatial Reference definition insert/read only; there is no edit/delete operation. Direct-SQL immutability triggers remain a separate hardening item.
- Binding lifecycle (§7): an unbound Map binds one definition through `BindInitial`; `BindInitial` cannot replace a non-default binding (rejected).
- Empty-Map adoption/readoption: Built-in Default → V1 → V2 → V3 all succeed through the atomic adoption operation while the Map has no coordinate-bearing content; each adoption creates a new immutable definition, leaves every earlier definition unchanged (fingerprints byte-identical), and rebinds only the target Map (other Maps' bindings and definitions untouched).
- Coordinate-frame invariance: a candidate definition that differs from the current binding in any coordinate-frame property (kind, unit, axis order, dimension, wrap behavior, vertical reference, valid domain, parameters, measurement capabilities) is rejected; a candidate that differs only in identity/version/profile/provenance/creation time is accepted.
- Coordinate-bearing content blocks readoption: a Map Object registration, a geometry-bearing Initial State revision member (including members of revisions that are no longer active after Undo), or a Field Dataset each cause rejection with the previous binding and fingerprint unchanged.
- Adoption atomicity on the real SQLite adapter: a failure of the definition insert or of the binding update rolls back the whole transaction; no orphan definition remains; after a failed attempt the same candidate can be adopted successfully (no state consumed).
- Profile Adoption gate: missing/invalid/inverted/degenerate Extent, invalid s, non-exact t, Q1/Q2 failure and Gate M failure reject with fixture-pinned diagnostics before binding; the exact Extent revision is rechecked in the committing transaction.
- Provenance immutability: after adoption, later Extent changes/clear and Undo/Redo do not change ProvenanceJson or DefinitionFingerprint; all source edges and s/t/Q/p*/rounding values round-trip exactly as canonical decimal strings.
- Fingerprint decimal collision: two distinct System.Decimal values that convert to the same binary64 value produce distinct canonical fingerprint payloads and SHA-256 values; equivalent lexemes (1.2300 vs 1.23) normalize to one value and one fingerprint.
- Changing a Map's active Spatial Reference after coordinate-bearing content exists requires a conversion workflow (not implemented; fail-closed) and does not reinterpret old revisions.
- No legacy-data compatibility path or historical-data backfill is required for the initial release.

## 9. Implementation order

1. **Completed with one explicit precision gap:** typed immutable Spatial Reference and Coordinate Precision Profile Domain records and base fingerprint rules. Exact Profile Decimal string encoding in DefinitionFingerprint is still required before Profile Adoption (DESIGN-EXTENT §8.1; §4.2).
2. **Completed:** Map Space identity generation and initial Map binding service. The former one-time/no-rebind rule was superseded by the §7 binding lifecycle: `BindInitial` remains the initial-configuration path; atomic empty-Map adoption/readoption uses `AdoptDefinition` / `AdoptMapSpatialReference` with coordinate-frame equivalence and coordinate-bearing-content checks.
3. **Completed:** SQLite adapter and EF mapping for `core_spatial_reference`, Map Space identity and same-Project Spatial Reference FK.
4. **Completed:** generated migration `20261122140144_MapSpatialReferenceOwnership` and model snapshot.
5. **Completed:** Field Revision owner-context validation in Domain and transaction-level persistence revalidation.
6. **Completed 2026-11-30 (WP-DESIGN-EXTENT-R1-EMPTY-MAP-READOPTION-CLOSURE):** atomic empty-Map adoption/readoption — new port operation `ICoreDomainDatabase.AdoptMapSpatialReference` (single transaction: precondition re-read, coordinate-frame equivalence via `SpatialReferenceRules.ValidateCoordinateFrameEquivalence`, coordinate-bearing-content check, definition insert + binding update), Domain service `MapSpatialReferenceService.AdoptDefinition`, plan record `SpatialReferenceAdoptionPlan`; no schema change; Domain and real-SQLite test suites cover lifecycle and failure rollback.
7. **V1 numeric policy accepted:** DESIGN-EXTENT V0.1 r10 closes N2/N3 using the 46-product-fixture, dual-implementation and four-platform evidence. Geographic ground-error policy remains deferred under N5. Production Profile Adoption validation and the decimal-exact geometry writer are not implemented.
8. **Required predecessor to Profile Adoption:** implement the Map Extent persistence/schema, Domain declare/change/clear operations and active-state read projection defined by DESIGN-EXTENT §§6.1–6.3. The current baseline has no authoritative Extent revision fact or read model; Profile Adoption cannot read, validate or snapshot Gate M inputs until this separate work package is complete.
9. **Required before Profile Adoption ships:** change the three Profile Decimal values in the DefinitionFingerprint payload from JSON numbers to canonical decimal strings, include complete canonical-string ProvenanceJson, and pass the binary64-collision/equivalent-lexeme tests. This is a code-level prerequisite; the present revision records the contract only.
10. **Other outstanding Core Domain persistence work:** typed Field Revision scalar/child metadata persistence, followed by Field Payload BLOB/managed-file storage and package writer fixtures. This work remains separately sequenced and does not waive the Profile Adoption gate before WP-40-B1.

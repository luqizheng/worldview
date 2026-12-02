# WP-40-B1 I1 — Domain Geometry Reader Implementation Report

- Date: 2026-12-02
- Branch: `feat/wp-40-b1-i1-domain-geometry-reader`
- Base: PR #74 head `acf2484428799807681f27fa710c1aece8d89f2c`
- Status: **IMPLEMENTATION SUBMITTED — CI VERIFICATION PENDING**

## Scope

I1 implements the Domain-only geometry and Initial State member validation required before Application source projection.

## Production changes

1. `ExactGeometryEnvelopeReader`
   - Reads first-slice Point, LineString, MultiLineString, Polygon and MultiPolygon.
   - Returns typed immutable read-only geometry payloads.
   - Retains `decimal` coordinates from original JSON number tokens; no double/float parsing is used.
   - Reuses `GeometryAssetEnvelope.ValidateAndDescribe` for envelope structure, exact B3/B4′ coordinate checks and polygon closure.
   - Binds manifest family/dimension/SpatialReferenceId to the validated envelope and active immutable Spatial Reference, axis/unit and precision profile. Manifest GeometrySchemaVersion remains a distinct version domain; the envelope format version is independently validated by GeometryAssetEnvelope.
   - Applies the existing first-slice required-role-only descriptor rules before returning geometry.

2. `InitialStateGeometryMemberValidator`
   - Requires an active Object identity.
   - Validates the stored Object Type schema/semantics pin against the stable type key.
   - Parses the complete geometry manifest collection.
   - Applies first-slice required-role-only rules for POI/River/Landmass; other types with manifests use their own descriptor roles.
   - Does not read mutable Object Definition payloads, Object Type display names, persistence handles or write-side evidence.

## Tests added

- Exact Decimal values survive typed projection.
- Point, LineString, MultiLineString, Polygon and MultiPolygon are represented by their matching typed payloads.
- Missing precision profile, manifest/envelope Spatial Reference mismatch, precision profile mismatch and schema mismatch fail closed.
- Non-required River role, noncanonical type key and unsupported first-slice family fail closed. Manifest GeometrySchemaVersion is not conflated with envelope format_version; unsupported envelope format versions fail closed.
- Object pin mismatch, unknown/noncanonical type key, non-active Object identity and malformed membership fail closed.

## Scope exclusions

- No Application, Infrastructure, Presentation or Desktop code changes.
- No database, schema, migration, project/assembly, CI workflow or script changes.
- No side-effecting integrity/evidence use case is called.
- No concurrent work lanes, worker pools, distributed locks or multi-user architecture.
- No claim that tests/builds or CI have passed until GitHub reports results for this exact PR head.

## Verification

Pending Windows Debug and Release CI. macOS Debug/Release results are informational and non-blocking. I1 is not complete until required CI checks pass and any findings are resolved.

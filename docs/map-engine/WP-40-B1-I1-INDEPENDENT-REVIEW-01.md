# WP-40-B1 I1 — Independent Technical Review 01

- Date: 2026-12-02
- Repository: `luqizheng/worldview`
- Implementation PR: #75
- Reviewed implementation HEAD: `1c10f0595ca132bcd67b8aafe4cecb96688c4aae`
- Review scope: I1 Domain geometry reader and Initial State member validation only
- Disposition: **ACCEPTED — I1 DOMAIN READER ONLY**
- Review route: product-owner-authorized technical review in this conversation; not a GitHub APPROVE state (the authenticated account is the PR author)

---

## 1. Conclusion

I1 is accepted for its bounded scope. No P0/P1/P2 defect was identified in the reviewed source/test diff.

The implementation reuses the existing Domain authorities rather than duplicating geometry policy:
- `GeometryAssetEnvelope.ValidateAndDescribe` performs envelope structure, exact B3/B4′ coordinate validation and exact polygon-ring closure.
- `ExactGeometryCoordinates.TryParseNumberToken` constructs Decimal from the raw JSON number token without binary64 or `decimal.TryParse` rounding.
- `SpatialReferenceRules.Validate` verifies the immutable active definition and its canonical fingerprint.
- `FirstSliceGeometryRoles` and the Object Type registry enforce the first-slice required-role/family rules.
- `ObjectRules.ValidateUsableForMapPresence` and `ObjectRules.ValidateKnownPin` reject non-active identities and unsupported/mismatched Object Type pins.

The returned nested coordinate collections are privately created and exposed through read-only wrappers. The reader performs no persistence writes, Asset integrity-state changes or evidence writes.

## 2. Reviewed changes

1. `ExactGeometryEnvelopeReader`
   - Supports exactly the typed Point, LineString, MultiLineString, Polygon and MultiPolygon payload shapes needed by the first-slice POI/River/Landmass manifests.
   - Retains exact Decimal coordinates from JSON number tokens.
   - Requires a valid immutable Spatial Reference with a precision profile.
   - Checks manifest/envelope/active-definition agreement for SpatialReferenceId, geometry family, dimension, axis order, coordinate unit and precision-profile identity.
   - Rejects unsupported geometry families and malformed typed bodies.

2. `InitialStateGeometryMemberValidator`
   - Requires an active Object identity.
   - Validates the stored schema/semantics pin against the stable type key before descriptor use.
   - Parses and validates the complete membership manifest collection.
   - Applies first-slice required-role-only validation for POI/River/Landmass.
   - Does not consume mutable Object Definition payloads, Object Type display names or persistence handles.

3. Tests
   - Cover all five admitted typed geometry shapes and exact Decimal retention.
   - Cover missing/mismatched precision profile and Spatial Reference, unsupported envelope format, unsupported family/role, noncanonical type key, malformed membership, unknown/mismatched type pin and non-active Object identity.
   - Keep manifest GeometrySchemaVersion distinct from envelope format_version.

## 3. CI evidence

PR #75's stacked documentation base is excluded by the repository's existing workflow branch filters. A temporary verification-only mirror PR #78 was therefore used.

- Workflow run: `46826547084` (run #902)
- Tested mirror HEAD: `4f618a67ffe985d91e1166fcd951d853732883b2`
- Windows Debug: **success**
- Windows Release: **success**
- macOS Debug: **success** (informational)
- macOS Release: **success** (informational)

The three source/test file blob SHAs on PR #75 were fetched and compared with PR #78. All three are byte-identical:
- `ExactGeometryEnvelopeReader.cs`: `20c91a4939cf0963462b4ac792976d624143c9b4`
- `ExactGeometryEnvelopeReaderTests.cs`: `7628ce53e178b770264baa38eeb546a058296a38`
- `InitialStateGeometryMemberValidatorTests.cs`: `a90fbb3e272593ce59ba37ab858bc99ecce75ab5`

PR #78 was closed after recording the result. It is verification-only and must never be merged.

## 4. Non-blocking boundary note

The member validator can validate manifests for non-first-slice Object Types using their own descriptors. This is acceptable for a reusable Domain membership validator; the later I4 content projection/assembler must still enforce DESIGN-SCENE r14's closed POI/River/Landmass scene-admission whitelist. This is a downstream contract requirement, not an I1 defect.

## 5. Final disposition

**I1 Domain reader: ACCEPTED.**

This does not accept the full WP-40-B1 package, authorize merge of PR #75 or its dependency chain, or authorize starting I2 before I1 is integrated. No production source/test change was made after the reviewed HEAD; the follow-up status/report updates are documentation-only.

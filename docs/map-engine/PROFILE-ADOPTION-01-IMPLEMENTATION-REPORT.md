# PROFILE-ADOPTION-01 — Implementation Report (PA-01…PA-06)

- Date: 2026-12-02
- Status: **IMPLEMENTATION COMPLETE — READY FOR INDEPENDENT REVIEW** (not independent-review accepted; not mergeable)
- Repository: `https://github.com/luqizheng/worldview`
- Branch: `feat/profile-adoption-01` · PR: [#68](https://github.com/luqizheng/worldview/pull/68) (**Draft, unmerged**)
- Implementation baseline (PA-02 review HEAD): `acfe6d5bfb05d5e8fae2bcecc85a0dd2a6e4237b`
- Final HEAD: `56c753a` (branch tip pushed to PR #68)
- Normative baselines: DESIGN-EXTENT r12 (`docs/map-engine/DESIGN-EXTENT-contract-v0.1.md` §§8/§§23–24), Spatial Reference Ownership V1 (`docs/architecture/core-domain/map-spatial-reference-ownership-contract-v1.md` §§7/§§10–12), accepted taskbook `docs/map-engine/PROFILE-ADOPTION-01-IMPLEMENTATION-TASKBOOK.md`
- Root `plan.md`: **not modified by this package** (unauthorized); suggested update text is in this report for the product owner.

---

## 1. Execution summary

| Item | Value |
|---|---|
| Start HEAD | `acfe6d5bfb05d5e8fae2bcecc85a0dd2a6e4237b` (PA-02 accepted baseline) |
| Final HEAD | `56c753a` |
| PR | #68 (Draft; not merged; not review-approved) |
| Commits | `9114828` PA-03, `9321f33` PA-04 evidence, `39ef12e` PA-05, `56c753a` PA-06 identity-read hardening |
| CI (Windows Debug/Release mandatory) | run `46726830896` on exact HEAD `56c753a` — see §7 |
| Local tests | Debug 1,501 / Release 1,497 pass (five projects; per-project counts in §6) |

## 2. Phase results

### PA-03 — Domain service & persistence port (commit `9114828`)
- **Fingerprint exactness (§23.4 prerequisite gate)**: `SpatialReferenceRules.ComputeFingerprint` now encodes the three profile decimals as canonical decimal JSON **strings** (`ExactDecimalText.Format`); the provenance object was already carried as a parsed element whose decimals are strings. Profile-free payload shape unchanged → built-in default fingerprints stable. Vectors added: binary64 collision (`1` vs `1.0000000000000001`), equivalent lexemes (`1.2300`/`1.23`), mutation of every profile decimal and of provenance.
- **Request/Plan**: `MapSpatialReferenceAdoptionRequest` (Project, Map, author `s`, time only) and `SpatialReferenceAdoptionPlan` (expected current SR id, active revision id, cursor version, all four exact Extent edges, `s`, validator-derived candidate, time). Callers cannot author `t`/`Q`/`p*`/profile/provenance/candidate identity.
- **Service**: `MapSpatialReferenceService.AdoptDefinition` — the single adoption entry: reads binding + fail-closed active state, early-validates via `ProfileAdoptionValidator`, emits the plan, calls the sole port operation. Typed rejections surface as `CoreDomainConflictException` messages embedding the `ProfileAdoptionRejection` code (the sealed conflict type is the established authority; `ProfileAdoptionRejections.ToConflict` centralizes formatting).
- **Port**: `ICoreDomainDatabase.AdoptMapSpatialReference(plan)` added (returns rebound `MapRecord`).
- **Closed entries** (Ownership V1 §§10–12, DESIGN-EXTENT §24): `RegisterDefinition` and `InsertSpatialReferenceDefinition` reject profile-bearing candidates; `BindInitial`/`BindMapSpatialReference` are NULL-binding-only and profile-free-only, rejecting every already-bound Map including same-ID; the pre-r10 built-in-default replacement path is withdrawn. SQLite invariant TEXT for profile decimals now uses the shared exact formatter (§4.5 single decimal-text authority; read path stays `decimal.TryParse`, itself exact).
- **Tests**: Domain service/port matrix (`MapSpatialReferenceAdoptionTests`, 12 cases) incl. normal request, invalid `s`, missing map/cross-project, unbound map, missing extent, corrupted current definition, profile-bearing Register/Insert/Bind rejections (fixture seeding via the fake's public collection = test-only), same-ID rebind rejection, direct-port stale-plan rejections (binding/revision/cursor/extent), direct-port success parity.

### PA-04 — SQLite atomic transaction (commit `9321f33` + implementation in `9114828`)
The port's transactional backing is in `SqliteCoreDomainDatabase.SpatialReferences.cs` (included with the interface change so every commit compiles; its dedicated test evidence is the PA-04 commit).
- **In-transaction authoritative re-read**: Project/Map, current binding (must equal plan), current definition, cursor (active revision id + cursor version), active revision + exact four Extent edges (`ReadRevisionExtent`).
- **Same validator with transaction-read facts**: `ProfileAdoptionValidator.Validate` re-derives the candidate from transaction facts + plan `s`; the plan candidate is compared field-by-field (identity, version, provenance, T/Q/M/p*, whole profile). No second arithmetic exists in Infrastructure (verified: no `BigInteger`/`Pow`/`Log10` in the Infrastructure tree).
- **Independent transaction constraints**: candidate identity uniqueness; deterministic version progression (`current+1`); Empty-Map Predicate — no `core_map_object_ref` rows, **no `core_map_initial_state_revision_asset` rows for the Map across all revisions (inactive/undone retained links block)**, no Field Dataset rows. Declared Extent alone does not block; bare Initial State members without asset links do not block.
- **Atomic commit**: insert new immutable definition → switch binding, two `SaveChanges` inside one explicit SQLite transaction; any failure rolls back everything.
- **Tests** (`ProfileAdoptionPersistenceTests`, 16 real-SQLite cases): first/repeated adoption with deterministic v2/v3 progression and byte-identical prior definitions; candidate-id conflict; stale binding/revision/cursor; each of the four extent edges changed; tampered candidate vs transaction-derived candidate; Object-registration blocking; inactive-revision asset-link blocking (post-Undo retained link); Field Dataset blocking; declared-Extent-only map adopts; injected failure at definition insert and at binding update each prove **no orphan definition, binding unchanged, original definition content+fingerprint unchanged, cursor unchanged**, and that a failed attempt consumes no state (immediate retry succeeds); direct-port rejections; adoption survives close/reopen on a file-backed store.
- **Test-only fixture exception (Ownership V1 §11.1(5)/§24(5))**: `SpatialReferenceFixtureSeed` writes profile-bearing definition/binding rows via raw SQL against isolated test databases only; no production port/runtime API exposes it, and fixture rows still cannot bind through `BindMapSpatialReference`. All historical `RegisterDefinition`+`BindInitial` fixture wiring across Foundation01C/Field tests routes through it, with fixture profiles reshaped to r10 (`decimal-fixed/2`).

### PA-05 — Exact geometry serialization & validation evidence (commit `39ef12e`)
- **Exact numeric core** (`ExactGeometryCoordinates`): strict JSON number-token reader (optional minus, JSON integer rules, no exponent, no `double`; >28 significant digits / scale >28 rejected); `decimal-fixed/<p*>` parsing fail-closed on every other shape; **B3** (on-grid + scaled coefficient ≤ 2^96−1); **B4′** (exact integer comparison `|nX|·10^(p−sX)·10^sQ ≤ nQ·2^53·10^p`, equality accepts, one quantum beyond rejects; `Q·2^53` never materialized).
- **Envelope traversal**: `GeometryAssetEnvelope.ValidateAndDescribe(json, profile)` — structural facts plus exact per-coordinate validation (B3+B4′ every coordinate, including curve control points) and **exact decimal ring closure** (binary64 collision vector: `450359962737049.61` vs `.62` — same double, different decimals, ring correctly open).
- **Writer**: `ExactGeometryEnvelopeWriter` — typed, deterministic, canonical fixed-point number tokens from Decimal via the shared formatter; never routes through `double` or generic serializers; round-trip vectors for scale 0…28; negative zero emits `0`.
- **Trusted evidence generator**: `GeometryEnvelopeValidator.Validate(bytes, profile)` — single entry; a missing profile is a fail-closed rejection (no v1 downgrade). `AssetEnvelopeValidationRules.ValidatorVersion` = **v2**; `LegacyValidatorVersionV1` joins the persisted closed vocabulary.
- **UseCase** (`ValidateGeometryAssetEnvelopeUseCase`): after byte-hash verification, reads envelope **identity facts only** (`ReadEnvelopeIdentity`, PA-06 — no body access), resolves the envelope's Spatial Reference within the same Project, requires an adopted profile, requires exact profile-ID match, then passes the trusted profile into exact validation before recording evidence. `AuthorFirstSliceGeometryUseCase` passes its Map-resolved profile likewise. Clients cannot self-declare B3/B4′; header-only validation is impossible.
- **Evidence version identity**: `core_asset_geometry_validation` re-keyed to `(project_id, asset_id, validator_version)`:
  - forward migration `20261201190728_AssetGeometryValidationEvidenceVersion` — explicit table rebuild preserving every existing row verbatim, recreating the index and both immutability triggers, freezing the v1+v2 version CHECK (shared `GeometryEnvelopeVocabularySql.ValidatorVersionCheck` projection; EF model, fresh-install DDL and migration use the same values);
  - fresh-install DDL updated to the same shape; EF model + regenerated snapshot in the same commit (EF rule honored);
  - current reads select only the supported validator version — the port read, the Domain publication gate's evidence fetch and the SQLite publication transaction's re-read are all version-filtered, so **v1 evidence can never authorize publication**;
  - same-version replay is idempotent (identical revalidation OK, differing content rejected); v1 and v2 rows for one Asset coexist immutably (UPDATE/DELETE triggers proven in tests).
  - Migration count assertions moved 11 → 12; `PendingModelChangesWarning` guard stays intact (model+migration+snapshot together).
- **Tests**: Domain `ExactGeometryCoordinatesTests` (≈49 cases: token acceptance/rejection incl. exponent forms, p* parsing, B3 grid/coefficient bounds incl. `decimal.MaxValue` = 2^96−1 boundary and one-unit-beyond, B4′ boundary equality/one-quantum-beyond/per-coordinate independence, out-of-any-Extent legality, exact ring closure, writer round-trips and collision fingerprints) and Infrastructure `ProfileAdoptionGeometryEvidenceTests` (9 cases: unknown SR, profile-free SR, forged profile id, corrupting byte store, off-grid coordinate, v1+v2 coexistence/immutable rows, v2 revalidation idempotency, v1-only evidence cannot authorize, migration rebuild preservation executed from the migration's own SQL operations).

### PA-06 — Integration & acceptance (commit `56c753a` + this report)
- `ReadEnvelopeIdentity` hardening: the Application use-case path now contains **zero binary64 coordinate validation**; remaining `GetDouble` uses in the Domain are confined to (a) the `policy is null` v1 structural branch retained for v1-history semantics — never on the evidence path, and (b) `GeometryComponentCollectionCanonicalization`, which canonicalizes *membership payloads* (component identities/roles — no coordinates ever flow through it).
- Full solution Debug **1,501** and Release **1,497** tests pass locally on the final HEAD; no skipped tests; no assertions weakened; the deliberately superseded pre-r10 test expectations (built-in-default replacement via `BindInitial`, seeded-profile registration, no-membership revision numbering) are updated to the accepted r10 contract with rationale comments — all other scenarios retained.
- Windows/macOS CI on the exact final HEAD: §7. **plan.md untouched.**

## 3. Key architecture verification (task §7.2)

1. **Single profile-installation path** — exactly three writers of `core_spatial_reference` exist: Map creation (profile-free built-in default), `InsertSpatialReferenceDefinition` (rejects profile-bearing), and the `AdoptMapSpatialReference` transaction (full r10 gate). `RegisterDefinition`/`BindInitial`/`BindMapSpatialReference` all reject profile-bearing candidates; no feature flag or staged bypass exists; the fixture exception is test-assembly-internal raw SQL against isolated databases.
2. **Domain validator is the sole numeric/provenance authority** — both the Domain service (early) and the SQLite transaction (commit-time) call the same pure `ProfileAdoptionValidator`; Infrastructure contains no arithmetic re-implementation (grep-verified).
3. **Transaction re-reads all authoritative state** — Map/binding/definition/cursor/active revision/four exact edges plus the three empty-map tables are read inside the transaction; plan-vs-state mismatches (binding, revision id, cursor version, each edge, candidate identity/version/provenance/profile/derived values) reject before any durable write.
4. **Atomic insert+rebind** — definition insert and binding update share one explicit transaction; failure injection at both steps proves complete rollback with no orphan definition, unchanged binding, and unchanged fingerprints.
5. **Empty-Map Predicate matches the taskbook** — three persisted-state conditions (object refs; revision asset links across *all* revisions including inactive/undone; field datasets); Declared Extent does not block; "any member" is *not* used as a substitute condition (member-only revision states do not block).
6. **All geometry coordinates go through exact decimals** — the trusted v2 validator parses raw tokens into `System.Decimal` (no `GetDouble`, no exponent forms) and applies B3/B4′ per coordinate; the canonical writer emits formatter-identical tokens.
7. **B3/B4′ per coordinate** — position arrays, line strings, polygon rings, multi-* members and curve segments/control points all traverse the same exact validator; ring closure uses exact decimal equality (collision vector test).
8. **Evidence binds hash, schema, validator version and SR profile** — evidence rows bind content hash + byte length + schema id/version + validator version + SR id/profile id; `RequirePublicationReady` re-checks all of them against the live Asset row and Map SR in both the Domain gate and the SQLite publication transaction.
9. **Old validation results cannot authorize new rules** — the evidence identity is version-keyed and every current read is version-filtered; v1 rows survive as immutable non-authorizing history and are exercised by dedicated tests.
10. **Fail-closed rejections** — every rejection path is typed (`ProfileAdoptionRejection` codes, `CoreDomainDataException` for corruption), leaves no definition row, no binding change, no fingerprint change; a failed adoption attempt consumes no state (retry succeeds) — proven at both Domain and real-SQLite layers.

## 4. Database changes

| Item | Change |
|---|---|
| Migration | `20261201190728_AssetGeometryValidationEvidenceVersion` (12th migration; forward-only `Down`) |
| Table | `core_asset_geometry_validation`: PK `(project_id, asset_id)` → `(project_id, asset_id, validator_version)`; validator-version CHECK now the closed v1+v2 set |
| Rebuild strategy | new table → verbatim `INSERT…SELECT` of all rows → `DROP` old (drops its triggers) → `RENAME` → index + both immutability triggers recreated with identical texts |
| Fresh installs | `CoreDomainInitialSql.CoreAssetGeometryValidationTableSql` updated to the same PK/CHECK via the shared vocabulary projection |
| No other schema change | no Spatial Reference/Profile columns added or altered (contract non-goal); migration-count assertions updated 11→12; dev/test data protected (v1 evidence rows preserved, all fixture seeding isolated) |

## 5. Commits

| Commit | Content |
|---|---|
| `9114828` | PA-03: request/plan/service/port contract, fingerprint exactness, entry closures, SQLite transactional backing, Domain tests |
| `9321f33` | PA-04: real-SQLite adoption transaction test evidence + `SpatialReferenceFixtureSeed` + remediated Infra fixtures |
| `39ef12e` | PA-05: exact coordinates, writer, v2 validator, evidence re-key migration, UseCase defenses, Domain+Infra suites |
| `56c753a` | PA-06: `ReadEnvelopeIdentity` (binary64-free Application path) |

## 6. Test results (local Windows, exact final HEAD `56c753a`)

| Project | Debug | Release |
|---|---|---|
| WorldView.Domain.Tests | 616/616 | 616/616 |
| WorldView.Application.Tests | 190/190 | 190/190 |
| WorldView.Infrastructure.Tests | 402/402 | 402/402 |
| WorldView.Presentation.Tests | 111/111 | 111/111 |
| WorldView.Desktop.Tests | 182/182 | 178/178 (4 DEBUG-only fault-injection tests excluded by design, unchanged) |
| **Solution total** | **1,501 pass / 0 fail** | **1,497 pass / 0 fail** |

Baseline for coverage comparison (branch start `acfe6d5`): 1,427 Debug. Net +74 tests, zero deletions of unrelated scenarios; superseded pre-r10 expectations updated deliberately (documented in §2/§3 and in test comments).

## 7. CI results

- **Implementation HEAD `56c753a`** — run `46726830896`: **all four jobs SUCCESS** (Windows Debug, Windows Release, macOS Debug, macOS Release). Windows Debug + Windows Release are the mandatory gates (product-owner decision 2026-12-01) and both passed; macOS is informational and also green.
- **Final HEAD (this report, docs-only commit)** — CI re-runs on the exact branch tip; the final four-job result is recorded on PR #68 for that SHA. CI evidence is only valid for the exact head SHA it ran on; PR #68 checks are the authoritative record.

## 8. DESIGN-EXTENT §§23–24 conformance

| Requirement | Evidence |
|---|---|
| §23.1 profile-bearing fail-closed everywhere | §3 item 1; Ownership §12 matrix tests (Domain + direct port + real SQLite) |
| §23.2 canonical decimal text | single `ExactDecimalText` formatter for provenance, fingerprint payload strings, SQLite TEXT, geometry tokens |
| §23.3 provenance schema | PA-02 validator (accepted) builds and strictly re-validates `profile-adoption/v1`; transaction re-run compares provenance byte-identically |
| §23.4 fingerprint payload | canonical decimal JSON strings + complete provenance; collision/equivalent-lexeme/mutation vectors pass; profile-free fingerprints stable |
| §23.5 fail-closed tests | all public Domain and port paths covered at both layers; provenance/plan/extent tampering rejects atomically; direct calls identical to service calls |
| §24.1 registration never adopts | `RegisterDefinition`/`InsertSpatialReferenceDefinition` reject profiles unconditionally |
| §24.2 initial binding NULL-only + profile-free | Domain service and committing transaction both enforce; same-ID rebind rejected |
| §24.3 adoption is the only installer | single `AdoptDefinition`/`AdoptMapSpatialReference`; transaction re-reads facts and re-invokes the same validator |
| §24.4 no bypass through public ports | direct-port stale/tampered/failure-injection tests; identical accept/reject as service path |
| §24.5 fixture exception | `SpatialReferenceFixtureSeed` (test-assembly-internal, isolated DBs, non-production) |
| §24.6 required direct-port tests | (a)–(f) covered in `ProfileAdoptionPersistenceTests` |

## 9. Ownership V1 §§10–12 conformance

- §10.1 normal creation atomically binds the profile-free built-in definition (unchanged; tests confirm non-NULL binding).
- §10.2 `BindInitial` strictly unbound-only, rejects same-ID and every bound Map; deliberately-unbound fixture path tests the success case.
- §10.3 existing-binding changes only via `AdoptDefinition`; frame equivalence enforced by the validator (`FindCoordinateFrameMismatch`) against transaction-read current definition; declared Extent is preserved frame-equivalently (Gate M input only).
- §11 profile fail-closed gate + §11.1 persistence-port enforcement + §11.2 transaction validator ownership: implemented as described; §11.1(5) fixture exception isolated.
- §12 acceptance matrix: each bullet maps to named tests in §2/§3; the "after a failed attempt the same candidate can be adopted" and reopen cases are explicitly tested.

## 10. Known limitations & notes

1. **macOS evidence is informational** per product-owner decision; no macOS-specific code paths were introduced (Domain/Infrastructure are platform-neutral; no Windows-only APIs touched).
2. **`FirstSliceGeometryInsertionGateTests`/Foundation01C fixtures** now obtain their profile through the real adoption gate; the "m-unit SR" fixture is no longer reachable (r10: declared Extent requires a world-unit frame, adoption is frame-equivalent), so the SR-unit authorization comparison is exercised via a hand-crafted evidence row with a non-vocabulary unit, which the read boundary rejects as data corruption — the comparison branch itself is unreachable while the V1 unit vocabulary has a single value (defense in depth retained).
3. **Empty-map predicate ordering**: the Object-registration check runs before the revision-asset check, so in the post-Undo fixture the rejection message names the registration while the retained inactive-revision asset link is present in the same state; both queries are exercised and the predicate as a whole is proven blocking. Production check order was not altered for testability.
4. **`GeometryComponentCollectionCanonicalization`** canonicalizes membership payloads (component identity/role facts) through the legacy number path; no coordinates flow through membership payloads. The legacy `WriteCanonicalValue` there is pre-existing FOUNDATION-01C behavior, untouched by this package.
5. **v1 structural envelope branch** (`ValidateAndDescribe(json)` without profile) is retained solely for structural identity reads and v1-era test semantics; it is not on any evidence-generation or publication path.
6. **Read-side decimal parsing of persisted profile TEXT** remains `decimal.TryParse(NumberStyles.Float)` — exact for `System.Decimal` (no binary64 involved) and keeps pre-existing fixture rows readable; writes are strictly canonical.

## 11. Suggested `plan.md` update (NOT applied — owner decision)

Suggested wording for §10 queue row 12 and a new §10.13, after the owner's independent review and acceptance, with exact SHAs/runs verified at merge time:

> **§10.13 PROFILE-ADOPTION-01 implementation (2026-12-02).** PA-01…PA-06 implemented on `feat/profile-adoption-01`; PR #68 (Draft) final head `56c753a`; Windows Debug/Release CI green on the exact head (run `46726830896`), macOS informational. Fingerprint exactness, single adoption path with transaction-time recheck, Empty-Map Predicate, evidence re-keyed by validator version (migration 12), exact-decimal geometry writer/reader with B3/B4′. Status: IMPLEMENTED — READY FOR INDEPENDENT REVIEW; do not merge before independent review acceptance. WP-40-B1 remains gated on integration + the M1 Profile §3.2 amendment; Theme System remains deferred.

## 12. Independent review scope suggestion

Review the exact diff `acfe6d5..56c753a` against §§23–24 / §§10–12 with focus on: the adoption transaction's plan-vs-fact comparisons and rollback proofs; the evidence re-key migration's row preservation and trigger recreation; the exact-path token grammar vs the V1 contract ("exponent or unsupported lexical forms rejected"); and the closure completeness of every public entry (Domain service, port, SQLite transaction, Application use-cases, test fixtures).

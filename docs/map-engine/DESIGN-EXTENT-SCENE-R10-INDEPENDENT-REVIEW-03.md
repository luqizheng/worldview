# DESIGN-EXTENT-SCENE-R10-FIX-02 — Independent Review 03

**Result: ACCEPTED — no blocking findings**  
**Reviewed branch:** `docs/extent-n2-n3-contracts-consolidated`  
**Reviewed HEAD:** `bf84ee09b02144fa5442039e8148db196802c721`  
**Master baseline:** `be78741f29e7c46ddca1fdc1a19d4ea7b47bb08b`

## 1. Review scope

This review independently re-read the final DESIGN-EXTENT r12, DESIGN-SCENE r12, Spatial Reference Ownership V1 amendments, FIX-02 taskbook/report and root `plan.md`. It rechecked the closure of RV2-01…RV2-04 and the inherited RV-01…RV-05 decisions.

The source boundary for RV2-01 was checked against the master Map creation path and the r9 product implementation branch:
- `MapRules.CreateMap` and `SpatialReferenceRules.CreateDefaultLocalCartesian`;
- `SpatialReferenceService.RegisterDefinition`;
- `MapSpatialReferenceService.BindInitial` and `AdoptDefinition`;
- public `ICoreDomainDatabase` methods;
- SQLite `InsertSpatialReferenceDefinition`, `BindMapSpatialReference` and `AdoptMapSpatialReference`.

The branch is 31 commits ahead of master and 0 behind. GitHub compare shows 12 changed paths, all documentation and plan records; no production source, tests, migrations, database files, fixtures or workflows are included.

This review did not run a local build, tests, SQLite verification or platform CI. It accepts the design contract only, not an implementation.

## 2. Finding verification

| Finding | Previous severity | Review 03 result | Evidence |
|---|---:|---|---|
| RV-01 — normal Map initial binding | P1 | ACCEPTED | Ownership V1 §10.1 agrees with master MapRules.CreateMap: creation atomically creates and binds the profile-free Map-local LocalCartesian definition |
| RV-02 — BindInitial frame/Extent bypass | P1 | ACCEPTED | Ownership V1 §§10.2–10.3 and §11.1 make BindInitial/BindMapSpatialReference NULL-only; any existing binding change uses frame-equivalent adoption; Extent-only state cannot be reinterpreted |
| RV-03 — profile-bearing adoption bypass | P1 | ACCEPTED | Ownership V1 §§11.1–11.2 and DESIGN-EXTENT §§23.1/23.5/24 close Domain and direct persistence-port paths |
| RV-04 — provenance schema | P2 | ACCEPTED | DESIGN-EXTENT §23 pins exact `profile-adoption/v1` keys/types/vocabularies, canonical decimals, active revision identity, Gate M and cross-field checks |
| RV-05 — neutral Scene style | P2 | ACCEPTED | DESIGN-SCENE §21 fixes per-kind values; all dimensions are exact binary64 dyadic values |
| RV2-01 — persistence-port bypass | P1 | ACCEPTED | `InsertSpatialReferenceDefinition` is always profile-free-only; `BindMapSpatialReference` is NULL-only/profile-free; only `AdoptMapSpatialReference` may install a profile after transaction-time validation |
| RV2-02 — Polygon width representation | P2 | ACCEPTED | Polygon StrokeWidth is 0.25 in both table and construction rules; 0.25 is exactly representable in binary64 |
| RV2-03 — Provenance Q/q naming | P2 | ACCEPTED | Schema key is `derivation.maximumAbsoluteQuantizationError`; uppercase Q is the profile error bound and lowercase q is only `10^-p*` |
| RV2-04 — revision metadata | P2 | ACCEPTED | DESIGN-EXTENT r12 and DESIGN-SCENE r12 headers have current status, branch and revision dates; historical r10 sign-off remains intact |

No new P1 or P2 findings were identified.

## 3. Persistence boundary — accepted

The FIX-02 amendment closes the exact bypass identified in review 02:

1. `RegisterDefinition` and `InsertSpatialReferenceDefinition` cannot register profile-bearing definitions, even after the adoption gate is enabled.
2. `BindInitial` and `BindMapSpatialReference` accept only a NULL-bound Map and a profile-free target. The transaction rejects already-bound Maps, including same-ID attempts, and rejects profile-bearing fixture-seeded definitions.
3. `AdoptDefinition` and `AdoptMapSpatialReference` reject profile-bearing candidates until the full gate is enabled.
4. After enablement, the SQLite transaction re-reads the owning Map and active Extent revision/edges, invokes the same deterministic Domain validator with those persisted facts, re-enforces frame equivalence and the empty-Map predicate, then inserts and rebinds atomically.
5. Fixture seeding is internal-only and isolated; it is not a production persistence-port path.

This correctly preserves one numeric validator while keeping transaction-read state and atomicity authoritative at the persistence boundary.

## 4. Numeric and Scene boundary — accepted

- The provenance schema now names the profile error field `maximumAbsoluteQuantizationError`, avoiding the established `Q` / `q` collision.
- Lowercase `q` is derived from `decimalPlaces` as `10^-p*` and is not duplicated in Provenance V1.
- The Scene palette's only nonzero dimensions are 0.25 and 1.0; both are exact binary64 values.
- SceneStyle shape, SceneContentFingerprint encoding, SceneItem schema, bounds, layer order and Theme boundary are unchanged.

## 5. Plan and dependency acceptance

The root `plan.md` retains the serial work-package rule and records the three review stages. The accepted dependency order remains:

1. Integrate the accepted Extent / Scene / Ownership design contracts.
2. MAP-EXTENT-01 — authoritative Initial State Extent persistence and Domain operations.
3. PROFILE-ADOPTION-01 — exact r10 validator, provenance and transaction gate.
4. M1 Profile §3.2 amendment.
5. Only then admit WP-40-B1.
6. PRA-03 follows its documented dependencies.

Theme System remains deferred until the Extent/Scene and WP-40-B1/PRA-03 consumption boundary is stable. No old mixed source branch is merged or deleted by this review.

## 6. Remaining limitations

- The review accepts the design, not the r9 implementation branch. The source-level persistence bypasses identified in review 02 remain unimplemented until the later MAP-EXTENT-01 / PROFILE-ADOPTION-01 implementation work.
- No local `git diff --check`, build, unit test, real-SQLite test or Windows/macOS CI is claimed.
- N2/N3 SIGNOFF-01 fixture and platform evidence remains inherited and was not rerun.

**Final result: ACCEPTED — no blocking design findings.** The accepted contract baseline is ready for documentation PR integration. MAP-EXTENT-01 may start only after this accepted contract baseline is integrated into master.

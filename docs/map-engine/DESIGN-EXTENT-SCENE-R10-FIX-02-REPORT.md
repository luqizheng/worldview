# DESIGN-EXTENT-SCENE-R10-FIX-02 — Delivery Report

**Status: READY FOR THIRD INDEPENDENT DESIGN REVIEW**  
**Review 02 findings:** 1 P1 + 3 P2 — all four have normative closure text; independent acceptance is pending.

## 1. Objective and execution boundary

This serial documentation package closes RV2-01…RV2-04 from `DESIGN-EXTENT-SCENE-R10-INDEPENDENT-REVIEW-02.md`. It preserves the accepted N2/N3 numeric policy and the FIX-01 lifecycle decisions.

This package changes contracts and planning records only. It does not change production source, tests, database schema, EF migrations, fixture data, verifiers or workflows. It does not implement Profile Adoption or Map Extent.

No PR was created, no branch was merged or deleted, and master was not modified.

## 2. Branch and baseline

| Item | Value |
|---|---|
| Repository | `luqizheng/worldview` |
| Work branch | `docs/extent-n2-n3-contracts-consolidated` |
| Master baseline | `be78741f29e7c46ddca1fdc1a19d4ea7b47bb08b` |
| Review-02 baseline HEAD | `a413c521bc954f6d6a56816903a006ba66432d54` |
| FIX-02 taskbook commit | `1e313fdd228e0489b2e9f4bc500603d02529c75f` |
| FIX-02 plan commit | `0e61406f94257c113b439f341eca2c1cc05c8673` |
| Final delivery commit | This report's creation commit; verify branch HEAD after report creation |
| Master comparison | 15 commits ahead, 0 behind before FIX-02 report creation |

The package stayed on the existing consolidated branch. No parallel worktree or implementation branch was created.

## 3. Finding disposition

| Finding | Severity | Normative correction | Result |
|---|---:|---|---|
| RV2-01 — persistence-port bypass | P1 | Ownership V1 §§11.1–11.2 and DESIGN-EXTENT §§23.1/23.5/24 now require direct public port and SQLite transaction enforcement | CLOSED IN DESIGN |
| RV2-02 — non-exact Polygon style width | P2 | DESIGN-SCENE §21 uses Polygon StrokeWidth 0.25, exactly representable in binary64 | CLOSED IN DESIGN |
| RV2-03 — Provenance Q/q naming collision | P2 | DESIGN-EXTENT §23 uses `derivation.maximumAbsoluteQuantizationError` for Q; lowercase q remains the grid quantum `10^-p*` | CLOSED IN DESIGN |
| RV2-04 — stale DESIGN-EXTENT header | P2 | DESIGN-EXTENT header is revision r12, identifies the consolidated branch and third-review state; §22 historical r10 evidence remains intact | CLOSED IN DESIGN |

“Closed in design” does not mean the code paths are implemented or tested. Review 03 must verify these contract corrections against the exact final branch HEAD.

## 4. Persistence-port / SQLite gate correction

Ownership V1 §§11.1–11.2 now define the public persistence port as an authoritative boundary. The new rules are:

1. `InsertSpatialReferenceDefinition` always rejects profile-bearing definitions. It remains profile-free-only even after Profile Adoption is enabled.
2. `BindMapSpatialReference` is strictly NULL-binding-only and accepts only a profile-free target definition. It rejects already-bound Maps even when the requested definition ID is identical.
3. `AdoptMapSpatialReference` is the only production operation that may insert a profile-bearing definition. Before gate enablement it rejects all profile-bearing candidates. After enablement, the SQLite transaction re-reads the owning Map and active Extent revision/edges, invokes the same deterministic Domain validator against those transaction-read facts, re-enforces coordinate-frame equivalence and the empty-Map predicate, and inserts/rebinds atomically.
4. Direct calls to persistence-port methods must have the same accept/reject result as Domain-service calls.
5. Test fixture seeding is isolated behind an internal test-only helper and cannot be used to bind a fixture profile through production operations.

DESIGN-EXTENT §§23.1/23.5 and new §24 mirror these rules and add direct-port acceptance cases. The design deliberately does not duplicate the arithmetic implementation in SQLite: the pure Domain validator is shared; SQLite owns transaction-read facts, commit-time rechecks and atomicity.

## 5. Numeric and Scene corrections

### 5.1 Provenance Q/q

The numeric vocabulary remains:
- `Q` = MaximumAbsoluteQuantizationError = `t/10`;
- `q` = decimal grid quantum = `10^-p*`.

The Provenance JSON key is now `derivation.maximumAbsoluteQuantizationError`. It records Q as a canonical decimal string. The grid quantum q is derived from `decimalPlaces` and is not duplicated in Provenance V1. All schema and cross-field references in DESIGN-EXTENT §23 were updated.

### 5.2 Neutral Scene style

The Polygon row now uses StrokeWidth 0.25. The complete baseline dimensions are 0.25 and 1.0, all exactly representable in IEEE-754 binary64. Point/Line/Polygon style mapping otherwise remains unchanged. SceneItem schema, SceneContentFingerprint encoding, bounds and Theme boundary are unchanged.

## 6. Files changed by FIX-02

| File | Change |
|---|---|
| `docs/architecture/core-domain/map-spatial-reference-ownership-contract-v1.md` | Added explicit public persistence-port and SQLite transaction enforcement; expanded direct-port acceptance matrix |
| `docs/map-engine/DESIGN-EXTENT-contract-v0.1.md` | Revision r12; corrected Provenance Q field; added §24 transaction-boundary amendment; refreshed header metadata |
| `docs/map-engine/DESIGN-SCENE-contract-v0.1.md` | Revision r12; Polygon StrokeWidth changed to exact binary64 value 0.25 and construction rule aligned |
| `docs/map-engine/DESIGN-EXTENT-SCENE-R10-FIX-02.md` | New governing taskbook |
| `plan.md` | Review-02 disposition recorded; FIX-02 closed in design; immediate action advanced to independent review 03 |
| `docs/map-engine/DESIGN-EXTENT-SCENE-R10-FIX-02-REPORT.md` | This report |

## 7. Verification evidence and limitations

- Review-02 findings were mapped one-to-one to the amended contract sections.
- The persistence API names were checked against the r9 Domain service, public `ICoreDomainDatabase` interface and SQLite adapter source paths cited by review 02.
- The final contract text was checked for the renamed Provenance key, the Polygon table/rule value and the current DESIGN-EXTENT header metadata.
- No local checkout was available; `git diff --check` is not claimed as run.
- No build, unit test, real-SQLite test or Windows/macOS CI was run.
- The current r9 source branch remains unchanged. The FIX-02 contract now defines the required implementation gate; it does not claim the existing r9 code has been fixed.
- Existing N2/N3 SIGNOFF-01 fixtures and four-platform evidence remain inherited; they were not rerun.

## 8. Plan and dependency state

The root `plan.md` records:
1. Review 01: CHANGES REQUESTED (3 P1 + 2 P2).
2. Review 02: CHANGES REQUESTED (1 P1 + 3 P2).
3. FIX-02: documentation correction complete; READY FOR THIRD INDEPENDENT DESIGN REVIEW.
4. No merge and no MAP-EXTENT-01 before review 03 acceptance.
5. After acceptance: MAP-EXTENT-01 → PROFILE-ADOPTION-01 → M1 Profile §3.2 amendment → WP-40-B1.
6. Theme remains deferred until the Extent/Scene and WP-40-B1/PRA-03 consumption boundary is stable.

## 9. Explicit remaining gates

- Independent review 03 must accept RV2-01…RV2-04 against the exact final branch HEAD.
- Profile Adoption remains fail-closed and unimplemented.
- MAP-EXTENT-01 is not started.
- M1 Profile §3.2 amendment remains a later prerequisite.
- WP-40-B1 remains unauthorized.
- Theme System remains deferred.
- No PR, merge or branch deletion is part of this delivery.

**Final status: READY FOR THIRD INDEPENDENT DESIGN REVIEW.**

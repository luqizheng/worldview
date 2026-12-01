# DESIGN-EXTENT-SCENE-R10-FIX-02 — Contract Closure Taskbook

**Status:** READY FOR THIRD INDEPENDENT DESIGN REVIEW  
**Branch:** `docs/extent-n2-n3-contracts-consolidated`  
**Scope:** Documentation-only closure of RV2-01…RV2-04 from Independent Review 02  
**Execution rule:** one serial work package; no parallel implementation lanes

## 1. Governing baseline

- Project execution authority: root `plan.md`.
- Review 01: `DESIGN-EXTENT-SCENE-R10-INDEPENDENT-REVIEW-01.md` — CHANGES REQUESTED (3 P1 + 2 P2).
- Review 02: `DESIGN-EXTENT-SCENE-R10-INDEPENDENT-REVIEW-02.md` — CHANGES REQUESTED (1 P1 + 3 P2).
- Contract baseline: DESIGN-EXTENT r11, DESIGN-SCENE r11 and Ownership V1 after FIX-01.
- No production implementation is authorized by this taskbook.

## 2. Required dispositions

| Finding | Required normative correction | Delivery location | Status |
|---|---|---|---|
| RV2-01 P1 | Close every public persistence-port bypass: profile definitions cannot be registered through Insert; BindMapSpatialReference is NULL-only and profile-free; AdoptMapSpatialReference is the only profile insertion path and validates transaction-read facts with the shared Domain validator | Ownership V1 §§11.1–11.2 and acceptance matrix; DESIGN-EXTENT §§23.1/23.5/24 | CLOSED IN DESIGN |
| RV2-02 P2 | Replace Polygon width 0.20 with exactly binary64-representable 0.25 and keep SceneStyle/fingerprint values aligned | DESIGN-SCENE §21.2–§21.3 | CLOSED IN DESIGN |
| RV2-03 P2 | Rename Provenance `derivation.q` to `derivation.maximumAbsoluteQuantizationError`; reserve lowercase q for quantum `10^-p*` | DESIGN-EXTENT §23.3–§23.5 | CLOSED IN DESIGN |
| RV2-04 P2 | Correct DESIGN-EXTENT r12 current status and branch/work-package metadata; preserve r10 sign-off history | DESIGN-EXTENT header | CLOSED IN DESIGN |

## 3. Binding and persistence decisions

1. `RegisterDefinition` and `InsertSpatialReferenceDefinition` always reject profile-bearing definitions. They are not profile-adoption paths, even after the gate is enabled.
2. `BindInitial` and `BindMapSpatialReference` are NULL-binding-only and profile-free. The SQLite transaction re-reads the Map and target definition and rejects direct persistence-port calls that violate either condition.
3. `AdoptDefinition` / `AdoptMapSpatialReference` are the only production profile installation path. Before gate enablement they reject every profile-bearing candidate. After enablement, the SQLite transaction re-reads the active Extent revision/edges and invokes the same pure Domain validator with those transaction-read facts before any insert/rebind.
4. Coordinate-frame equivalence, empty-Map predicate, identity uniqueness and transaction rollback remain independently re-enforced in the SQLite transaction.
5. Test fixtures may seed profile-bearing rows only through an internal helper in isolated test databases; the production persistence port has no fixture bypass.

## 4. Numeric and Scene corrections

### 4.1 Provenance Q/q vocabulary

- `Q` is MaximumAbsoluteQuantizationError = `t/10`.
- `q` is the decimal grid quantum = `10^-p*`.
- The JSON key is now `derivation.maximumAbsoluteQuantizationError`; it is the canonical decimal string for Q.
- q is derived from `decimalPlaces` and is not duplicated in Provenance V1.

### 4.2 Neutral Scene style

Polygon StrokeWidth is now 0.25, matching the exact dyadic value used by Point/Line. All style dimensions in the neutral baseline (0.25 and 1.0) are exactly representable in IEEE-754 binary64. Existing SceneStyle shape and SceneContentFingerprint encoding remain unchanged.

## 5. Verification and limitations

The third independent reviewer must verify:

1. Direct persistence-port methods are explicitly covered and cannot bypass Domain checks.
2. `InsertSpatialReferenceDefinition` remains profile-free-only even after gate enablement; only the atomic adoption transaction can insert a profile-bearing definition.
3. `BindMapSpatialReference` rejects any non-NULL binding and any profile-bearing target, including direct calls and fixture-seeded rows.
4. `AdoptMapSpatialReference` re-reads active Extent revision/edges in its transaction and invokes the shared Domain validator before writes.
5. Direct-port and service-mediated acceptance cases are identical; test fixture exception is internal-only.
6. Provenance Q naming is consistent with §8.1–§8.3 and all cross-field checks.
7. Polygon 0.25 is reflected in the table, construction rules and fingerprint input semantics.
8. DESIGN-EXTENT header is current; §22 remains a historical r10 sign-off record.
9. No Scene schema, fingerprint encoding, bounds, layer order or Theme C-13 semantics changed.
10. `plan.md` retains one active work package and Theme remains deferred.
11. Run `git diff --check` in a local checkout if available. The remote authoring workflow does not claim local git commands.
12. Verify exact changed paths and branch ancestry.

This package changes contracts and planning records only. It does not change source code, tests, database schema, migrations, fixtures, verifier or workflows. No local build, SQLite test or platform CI is claimed.

## 6. Explicit non-goals

- No production source or tests are changed.
- No database schema or migration is changed.
- No Profile Adoption implementation begins.
- No MAP-EXTENT-01 implementation begins.
- No WP-40-B1 implementation begins.
- No Theme work begins; Theme C-13 remains a separate admission gate.
- No PR, merge or branch deletion is part of this delivery.

**Final status: READY FOR THIRD INDEPENDENT DESIGN REVIEW.**

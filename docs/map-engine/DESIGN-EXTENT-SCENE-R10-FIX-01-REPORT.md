# DESIGN-EXTENT-SCENE-R10-FIX-01 — Delivery Report

**Status: READY FOR SECOND INDEPENDENT DESIGN REVIEW**  
**Review 01 findings:** 3 P1 + 2 P2 — all five have normative closure text; independent acceptance is pending.

## 1. Objective and execution boundary

This serial documentation package closes RV-01…RV-05 from `DESIGN-EXTENT-SCENE-R10-INDEPENDENT-REVIEW-01.md`. It preserves the signed-off N2/N3 numeric policy and does not implement Map Extent, Profile Adoption, Scene projection or Theme.

No production source, tests, database, EF migration, research fixture, verifier or CI workflow was changed. No PR was created, no branch was merged or deleted, and master was not modified.

## 2. Branch and commit state

| Item | Value |
|---|---|
| Repository | `luqizheng/worldview` |
| Work branch | `docs/extent-n2-n3-contracts-consolidated` |
| Branch HEAD before this fix | `0bf198d2f63cd3645026897b423805eb188f2c93` |
| Master baseline | `be78741f29e7c46ddca1fdc1a19d4ea7b47bb08b` |
| Last contract/plan commit before this report | `865023cc342b89b3e81d236ac226c5c69bb9d71a` |
| Final delivery commit | This report's creation commit; see branch HEAD after report creation |
| Compare to master before report creation | 14 commits ahead, 0 behind |
| Compare to pre-fix branch head | 7 commits ahead, 0 behind |

The work remained on the existing consolidated branch. No second implementation branch or worktree was created.

## 3. Finding disposition

| Finding | Severity | Normative closure | Result |
|---|---:|---|---|
| RV-01 — initial Map binding contradiction | P1 | Ownership V1 §10.1: normal Map creation atomically binds profile-free built-in LocalCartesian / XY / world-unit; NULL is reserved for explicit unconfigured state; BindInitial is not creation | CLOSED IN DESIGN |
| RV-02 — BindInitial frame/Extent bypass | P1 | Ownership V1 §§10.2–10.3 and §12: BindInitial is NULL-only; all existing-binding changes use atomic frame-equivalent adoption; Extent-only state cannot be reinterpreted | CLOSED IN DESIGN |
| RV-03 — profile-bearing AdoptDefinition bypass | P1 | Ownership V1 §11–12 and DESIGN-EXTENT §§23.1/23.5: RegisterDefinition, BindInitial and AdoptDefinition all reject production profile-bearing candidates until full r10 gate exists | CLOSED IN DESIGN |
| RV-04 — provenance lacks pinned schema | P2 | DESIGN-EXTENT §§23.2–23.4: exact `profile-adoption/v1` schema, fixed keys/types/vocabularies, canonical decimals, unknown/duplicate-key rejection, cross-field checks and Gate M evidence | CLOSED IN DESIGN |
| RV-05 — neutral Scene style unspecified | P2 | DESIGN-SCENE §21: fixed Point/Line/Polygon RGBA, stroke widths and marker radius; Theme-independent and fingerprint-deterministic | CLOSED IN DESIGN |

“Closed in design” is not a claim that the corresponding code or tests exist. The second independent review must verify each closure against source and the full contracts.

## 4. Files changed by this package

The following paths were modified relative to the pre-fix branch head:

| File | Change |
|---|---|
| `docs/architecture/core-domain/map-spatial-reference-ownership-contract-v1.md` | Added §§10–12; corrected lifecycle and acceptance gates |
| `docs/map-engine/DESIGN-EXTENT-contract-v0.1.md` | Revision r11; added §23 provenance/fail-closed amendment |
| `docs/map-engine/DESIGN-SCENE-contract-v0.1.md` | Revision r11; added §21 neutral style baseline |
| `docs/map-engine/DESIGN-EXTENT-SCENE-R10-FIX-01.md` | New governing taskbook |
| `plan.md` | Updated queue status and immediate next action to second independent review |
| `docs/map-engine/DESIGN-EXTENT-SCENE-R10-FIX-01-REPORT.md` | This report |

GitHub compare against pre-fix HEAD `0bf198d` reported:
- Ownership V1: +57 / −0
- DESIGN-EXTENT: +133 / −2
- DESIGN-SCENE: +36 / −1
- Taskbook: +74 / −0
- plan.md: +4 / −4

The delivery report is created after that compare and is therefore not included in those per-file counts.

## 5. Binding lifecycle decision

Normal Map creation follows the existing FOUNDATION-01A source behavior: Map + built-in LocalCartesian definition + binding are committed atomically. The definition has dimension 2, XY axis order, world-unit, no wrap, empty valid domain and no precision profile. A successfully created normal Map has a non-NULL `spatial_reference_id`.

`BindInitial` is now strictly NULL → bound. It rejects the built-in-default replacement path and every other already-bound Map. It also rejects profile-bearing candidates. Any change to an existing binding is an adoption operation and must prove coordinate-frame equivalence.

The coordinate-bearing-content predicate remains unchanged. A declared Extent is not reclassified as a geometry Asset, but it is protected by the mandatory coordinate-frame equivalence rule. A frame-changing replacement is rejected even if Extent is the only coordinate interpretation fact on the Map. Any future frame conversion must explicitly convert/re-declare Extent in a separately designed atomic workflow.

## 6. Profile-bearing fail-closed behavior

Until the complete r10 validator and active-Extent transaction recheck are implemented and independently accepted:
- production RegisterDefinition rejects a non-null profile;
- BindInitial rejects a profile-bearing candidate;
- AdoptDefinition rejects every profile-bearing candidate;
- no public production path can install a profile;
- test-local fixtures remain isolated to test databases.

After enablement, one atomic Profile Adoption path must validate the numeric derivation, schema, exact Extent revision, frame equivalence and empty-Map predicate before definition insertion and binding update. Domain and SQLite must both enforce the preconditions. Rejection leaves no orphan definition and does not alter the old binding/fingerprint.

## 7. Provenance and exact decimal requirements

The new `profile-adoption/v1` schema fixes:
- lowercase canonical GUID-D Map and Extent revision identities;
- exact four Extent edges;
- positive author-supplied `s` with closed source enum `user_input`;
- derivation rule `local-cartesian-l0/v1`, exact `t`, `q`, `ToEven`, integer `p*` and exact `decimal-fixed/<p*>`;
- Gate M `m`, rational `u=1/2^53`, multiplier 10, comparison and accepted result;
- required keys, JSON types, no nulls, no duplicate or unknown keys, and cross-field recomputation.

All Decimal values in provenance, Profile fingerprint fields and SQLite TEXT use one exact canonical decimal text representation: no exponent, plus sign, redundant zeros or negative zero. JCS canonicalizes surrounding JSON strings/keys; it does not process Decimal values as JSON numbers. Fingerprint collision and equivalent-lexeme vectors remain mandatory implementation gates.

## 8. Neutral Scene style baseline

DESIGN-SCENE §21 pins:
- Point: fill (226,232,240,255), stroke (51,65,85,255), width 0.25, marker radius 1.0.
- Line: no fill, stroke (71,85,105,255), width 0.25, marker radius 0.
- Polygon: fill (226,232,240,255), stroke (100,116,139,255), width 0.20, marker radius 0.

All values are literal sRGB byte tuples and exactly representable binary64 dimensions. Existing SceneStyle fields and fingerprint encoding remain unchanged. BlankBackgroundItem remains governed by its existing token and SCN-V2 vector. Theme may later replace the style source but cannot change Scene schema or fingerprint semantics; Theme V0.3/C-13 remains deferred.

## 9. Plan and dependency state

The root `plan.md` now records:
1. Review 01 = CHANGES REQUESTED.
2. R10-FIX-01 = completed as a documentation fix and READY FOR SECOND INDEPENDENT DESIGN REVIEW.
3. Second independent review is the immediate next action.
4. No master merge and no MAP-EXTENT-01 before review acceptance.
5. After acceptance: MAP-EXTENT-01 → PROFILE-ADOPTION-01 → M1 Profile §3.2 amendment → WP-40-B1.
6. Theme remains deferred until the Extent/Scene and WP-40-B1/PRA-03 consumption boundary is stable.

## 10. Verification evidence and limitations

- The original review findings were re-read and mapped one-to-one to normative amendments.
- The existing N2/N3 decision and SIGNOFF-01 evidence were preserved; the 46 product fixtures, 71 research fixtures, 23 mutation checks and four-platform run `46560692847` were **not rerun**.
- This package changes contracts and plan only. No build, unit test, SQLite test or platform run was performed.
- The remote GitHub authoring workflow does not execute a local checkout, therefore `git diff --check` is **not claimed as run**. The second reviewer must run it in a checkout and inspect the exact diff.
- GitHub compare was used to verify branch ancestry and the listed path scope. No production source, database, migration, research fixture, verifier or workflow path appears in the fix diff.

## 11. Explicit remaining gates

- Second independent review must accept RV-01…RV-05 against the exact final branch HEAD.
- Profile Adoption remains fail-closed and unimplemented.
- MAP-EXTENT-01 is not started.
- M1 Profile §3.2 amendment remains a later prerequisite.
- WP-40-B1 remains unauthorized.
- Theme System remains deferred.
- No PR, merge or branch deletion is part of this delivery.

**Final status: READY FOR SECOND INDEPENDENT DESIGN REVIEW.**

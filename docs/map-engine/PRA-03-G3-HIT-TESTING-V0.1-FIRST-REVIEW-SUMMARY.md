# PRA-03 G3 Design V0.1 — First Independent Design Review: Canonical Archival Summary

- Archived: 2026-12-16, by the V0.3 docs-only correction task, closing finding **R2-05 (P3)** of the second independent review (`PRA-03-G3-HIT-TESTING-V0.2-INDEPENDENT-REVIEW-RESULT.md` §7/§10).
- Status: **historical record — superseded review round.** The first review's verdict was **CHANGES REQUIRED**; all six findings were closed by V0.2 and re-verified closed by the second review. This file changes no disposition and authorizes nothing.

## Provenance and integrity note

- The first independent design review was executed against branch HEAD `995427f8f4b5c839bfa195b7080d15b5e4385fd0` (design branch `design/pra-03-g3-hit-testing-contract`, baseline `master` @ `fdb4d6bc12141d3ac15066f2e250c644952748aa`) and returned **CHANGES REQUIRED** with six findings.
- **The original reviewer-authored report text was never committed to the repository.** Verified at archival time against the full branch/commit history (`git log --all` file search): no first-round G3 review artifact exists anywhere in the repository. The second review records the same fact and filed it as R2-05.
- This document is therefore a **canonical summary compiled from the authoritative disposition records — it is not the reviewer's original text and must not be quoted as such.** Sources, in order of authority:
  1. Taskbook V0.8 §4.2 (finding table with severities and required corrections);
  2. plan.md §10.79 (delivery record with per-finding disposition);
  3. `PRA-03-G3-DESIGN-REVIEW-FIX-01-REPORT.md` §2 (per-finding FIX-01…FIX-06 dispositions and the verdict flow).
- The second review (RV2 §3) re-verified each disposition against the V0.2 text and the actual renderer/geometry/index source at head `eba78b5c…` and found every finding **CLOSED — PASS**. The finding IDs below use the FIX-01…FIX-06 names of the original delivery; the second review's cross-mapping to P1-01…P2-03 is shown for traceability.

## Review identity

| Field | Value |
|---|---|
| Reviewed object | `docs/map-engine/PRA-03-G3-HIT-TESTING-DESIGN-v0.1.md` |
| Reviewed HEAD | `995427f8f4b5c839bfa195b7080d15b5e4385fd0` |
| Verdict | **CHANGES REQUIRED** (six findings; no P0) |
| Disposition delivery | V0.2 correction layer (commit `8f94fa09`), Taskbook V0.8 (`c980fa9a`), plan.md §10.79 (`16454293`), FIX-01 report (`eba78b5c` committed the report; enrichment `ec9f7daa`) |
| Closure verification | Second independent review (RV2, 2026-12-16): all six **CLOSED — PASS** |

## Findings and authoritative dispositions

| Original ID | RV2 mapping | Required correction (from Taskbook V0.8 §4.2 / plan §10.79) | Authoritative disposition |
|---|---|---|---|
| FIX-01 | P1-01 | Polygon Near distance measured from the true stroke-extended footprint; outside-footprint distance `max(0, d_ring − w/2)` when stroked, `d_ring` fill-only; Near iff ≤ tolerance | V0.2 §2.3; enrichment §10.5 fixtures |
| FIX-02 | P1-02 | One candidate per `SceneContentItem`; per-element/per-part evidence retained; deterministic representative evidence; strict item-level total ordering | V0.2 §§2.4, 3; strictness proof §10.3 |
| FIX-03 | P1-03 | Scale-normalized distance/predicate evaluation; ambiguous/unrepresentable arithmetic ⇒ query Indeterminate; no third-party numerical dependency | V0.2 §4; concrete instantiation §10.2 |
| FIX-04 | P1-04 | Withdraw the "one render tick" bound; no compositor-presentation guarantee from event-time capture | V0.2 §5 |
| FIX-05 | P2-01 | Point Near distance measured from the true outer radius (`r+w/2` when stroked, otherwise `r`) | V0.2 §2.1 |
| FIX-06 | P2-02 / P2-03 | (a) Any potentially relevant candidate evaluation failure ⇒ whole-query Indeterminate; no masking, no partial results, no false NoHit; (b) AA coverage, coordinate narrowing, stroke-width narrowing and hairline behavior are separate obligations; no universal 1-device-px claim | V0.2 §4.3 and §6; quantified bounds §10.4 |

Note on the FIX-06 cross-mapping: the original delivery recorded FIX-06 as the AA-guard/float-narrowing separation; the RV2 §3 disposition table splits its propagation-adjacent and separation obligations across P2-02/P2-03. The second review's mapping is authoritative for the finding identity; this summary preserves the original single-ID record.

## Archival decision (R2-05)

The second review recommended: "archive the first-round report (or its canonical summary) in `docs/map-engine/`" for audit symmetry with every prior gate. Because the original text was never committed, the canonical summary above is the archived artifact, with its provenance and the absence of the original recorded. If the original reviewer-authored text surfaces later, it supersedes this summary as the historical artifact and this file remains the disposition index.

---

*End of archival summary. Historical record only; the V0.3 contract is the current normative design.*

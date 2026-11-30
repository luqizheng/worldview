# N2/N3 Fixture Verification Report

- Tool: extent-n2-n3-research (exact BigInteger; no floating point in decisions; FIX1 failure propagation + segmented R5 law)
- Environment: .NET 11.0.0 | Microsoft Windows 10.0.26300 | 64-bit=True
- Corpus: fixtures/derivation-fixtures.json (71 fixtures, schema v2 — WP-DESIGN-EXTENT-N2-N3-FIX1)
- Result: **PASS 71 / FAIL 0 / contract-vector failures 0** (exit 0)
- Independent Python re-derivation (tools/cross-check-python, FIX1 v2): 89 comparisons + 6930-case segmented-law sweep, 0 disagreements
- B3 validator negative self-test (tools/negative-selftest.py): 3 deliberate mutations → validator exit 2 each, FAIL attributed to the mutated fixture; pristine corpus 71/71 exit 0; official fixtures never modified
- Reproduction evidence (pre-fix tool, WP-DESIGN-EXTENT-N2-N3-FIX1): counterexamples REPRO-A (t=decimal.MaxValue: Q leading digit 7, both p* 0) / REPRO-B (t=50: Q=5, both p* 0) vs the unsegmented law; false-positive corpus REPRO-FP-PROBE/REPRO-FP-MMAX passed with exit 0 pre-fix, FAIL with exit 1 post-fix

| category | fixtures | pass | fail |
|---|---|---|---|
| contract-vector | 14 | 14 | 0 |
| contract-vector-synthetic | 1 | 1 | 0 |
| normal-input | 6 | 6 | 0 |
| minimal-input | 4 | 4 | 0 |
| maximal-input | 3 | 3 | 0 |
| threshold-bracket | 5 | 5 | 0 |
| non-square | 1 | 1 | 0 |
| extreme-ratio | 4 | 4 | 0 |
| precision-boundary | 7 | 7 | 0 |
| degenerate | 10 | 10 | 0 |
| stability | 1 | 1 | 0 |
| monotonicity | 2 | 2 | 0 |
| rounding-law-boundary | 7 | 7 | 0 |
| level-candidate | 6 | 6 | 0 |

| fixture | kind | category | result |
|---|---|---|---|
| CV-01 | derivation | contract-vector | PASS |
| CV-02 | derivation | contract-vector | PASS |
| CV-03 | derivation | contract-vector | PASS |
| CV-04 | derivation | contract-vector | PASS |
| CV-05 | derivation | contract-vector | PASS |
| CV-06 | derivation | contract-vector | PASS |
| CV-07 | derivation | contract-vector | PASS |
| CV-08 | derivation | contract-vector | PASS |
| CV-09 | derivation | contract-vector | PASS |
| CV-10 | derivation | contract-vector | PASS |
| CV-11 | derivation | contract-vector | PASS |
| CV-12 | derivation | contract-vector-synthetic | PASS |
| CV-13 | b4-probe | contract-vector | PASS |
| CV-14 | b3-probe | contract-vector | PASS |
| CV-15 | b3-probe | contract-vector | PASS |
| N2-G-101 | derivation | normal-input | PASS |
| N2-G-102 | derivation | normal-input | PASS |
| N2-G-103 | derivation | normal-input | PASS |
| N2-G-104 | derivation | normal-input | PASS |
| N2-G-105 | derivation | normal-input | PASS |
| N2-G-106 | derivation | normal-input | PASS |
| N2-M-201 | derivation | minimal-input | PASS |
| N2-M-202 | extent-validity | minimal-input | PASS |
| N2-M-203 | derivation | minimal-input | PASS |
| N2-M-204 | derivation | minimal-input | PASS |
| N2-X-301 | derivation | maximal-input | PASS |
| N2-X-302 | extent-validity | maximal-input | PASS |
| N2-X-303 | extent-validity | maximal-input | PASS |
| N2-B-401 | derivation | threshold-bracket | PASS |
| N2-B-402 | derivation | threshold-bracket | PASS |
| N2-B-403 | derivation | threshold-bracket | PASS |
| N2-B-404 | derivation | threshold-bracket | PASS |
| N2-B-405 | derivation | threshold-bracket | PASS |
| N2-R-501 | derivation | non-square | PASS |
| N2-R-502 | derivation | extreme-ratio | PASS |
| N2-R-503 | derivation | extreme-ratio | PASS |
| N2-R-504 | derivation | extreme-ratio | PASS |
| N2-R-505 | level-classification | extreme-ratio | PASS |
| N2-P-601 | derivation | precision-boundary | PASS |
| N2-P-602 | derivation | precision-boundary | PASS |
| N2-P-603 | derivation | precision-boundary | PASS |
| N2-P-604 | derivation | precision-boundary | PASS |
| N2-P-605 | derivation | precision-boundary | PASS |
| N2-P-606 | scale-invariance | precision-boundary | PASS |
| N2-P-607 | extent-validity | precision-boundary | PASS |
| N2-D-701 | extent-validity | degenerate | PASS |
| N2-D-702 | extent-validity | degenerate | PASS |
| N2-D-703 | extent-validity | degenerate | PASS |
| N2-D-704 | extent-validity | degenerate | PASS |
| N2-D-705 | derivation | degenerate | PASS |
| N2-D-706 | derivation | degenerate | PASS |
| N2-D-707 | derivation | degenerate | PASS |
| N2-D-708 | extent-validity | degenerate | PASS |
| N2-D-709 | derivation | degenerate | PASS |
| N2-D-710 | derivation | degenerate | PASS |
| N3-S-801 | stability | stability | PASS |
| N3-M-802 | sweep-monotonicity | monotonicity | PASS |
| N3-M-803 | leading-digit-law | monotonicity | PASS |
| N3-R-901 | derivation | rounding-law-boundary | PASS |
| N3-R-902 | derivation | rounding-law-boundary | PASS |
| N3-R-903 | derivation | rounding-law-boundary | PASS |
| N3-R-904 | derivation | rounding-law-boundary | PASS |
| N3-R-905 | derivation | rounding-law-boundary | PASS |
| N3-R-906 | derivation | rounding-law-boundary | PASS |
| N3-R-907 | derivation | rounding-law-boundary | PASS |
| N2-L-901 | level-classification | level-candidate | PASS |
| N2-L-902 | level-classification | level-candidate | PASS |
| N2-L-903 | level-classification | level-candidate | PASS |
| N2-L-904 | level-classification | level-candidate | PASS |
| N2-L-905 | level-classification | level-candidate | PASS |
| N2-L-906 | level-classification | level-candidate | PASS |

Per-fixture computed values (Q text, p* both modes, B1 flags, leading digit, r5_relation, feasibility, B3, probe/M_max result vectors):
see verification-results.json (full machine-readable snapshot committed alongside).

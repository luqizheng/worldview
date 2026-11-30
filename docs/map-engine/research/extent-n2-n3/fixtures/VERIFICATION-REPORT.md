# N2/N3 Fixture Verification Report

- Tool: extent-n2-n3-research (exact BigInteger; no floating point in decisions)
- Environment: .NET 11.0.0 | Microsoft Windows 10.0.26300 | 64-bit=True
- Corpus: fixtures/derivation-fixtures.json (64 fixtures)
- Result: **PASS 64 / FAIL 0 / contract-vector failures 0** (exit 0)
- Independent Python re-derivation (tools/cross-check-python): 39 comparisons, 0 disagreements

| category | fixtures | pass | fail |
|---|---|---|---|
| contract-vector | 14 | 14 | 0 |
| contract-vector-synthetic | 1 | 1 | 0 |
| degenerate | 10 | 10 | 0 |
| extreme-ratio | 4 | 4 | 0 |
| level-candidate | 6 | 6 | 0 |
| maximal-input | 3 | 3 | 0 |
| minimal-input | 4 | 4 | 0 |
| monotonicity | 2 | 2 | 0 |
| non-square | 1 | 1 | 0 |
| normal-input | 6 | 6 | 0 |
| precision-boundary | 7 | 7 | 0 |
| stability | 1 | 1 | 0 |
| threshold-bracket | 5 | 5 | 0 |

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
| N2-L-901 | level-classification | level-candidate | PASS |
| N2-L-902 | level-classification | level-candidate | PASS |
| N2-L-903 | level-classification | level-candidate | PASS |
| N2-L-904 | level-classification | level-candidate | PASS |
| N2-L-905 | level-classification | level-candidate | PASS |
| N2-L-906 | level-classification | level-candidate | PASS |

Per-fixture computed values (Q text, p* both modes, B1 flags, leading digit, feasibility, B3):
see verification-results.json (full machine-readable snapshot committed alongside).


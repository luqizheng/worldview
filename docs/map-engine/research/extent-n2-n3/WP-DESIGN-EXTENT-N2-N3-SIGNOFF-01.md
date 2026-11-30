# WP-DESIGN-EXTENT-N2-N3-SIGNOFF-01 — Numeric Profile Sign-off Evidence

- Work package: `WP-DESIGN-EXTENT-N2-N3-SIGNOFF-01`
- Parent design lane: `DESIGN-EXTENT + DESIGN-SCENE`, `plan.md` §10 item 10
- Branch baseline: `design/extent-n2-n3-product-decisions`
- Research baseline: `research/extent-n2-n3-fix1` at `1c4901338945632b4168b07bef1660f464b74245`
- Decision register: `EXTENT-N2-N3-OPEN-DECISIONS.md`, revision `PRODUCT-DECISIONS-01`
- Status: **READY FOR IMPLEMENTATION**
- Work type: research-fixture + verification + contract-sign-off evidence; no production feature implementation
- Execution policy: one work package at a time; single-machine product; no multi-agent/concurrent execution requirement

## 1. Objective

Turn the already-recorded N2/N3 product decisions into independently reproducible numeric evidence sufficient for formal sign-off under DESIGN-EXTENT r9 §8.6–§8.7.

This package must prove the author-input derivation path, exact decimal carrier gates, Extent/Profile adoption capability gate, and the selected rounding/representation behavior. It must also close the macOS evidence gap with the same verification commands used on Windows.

**This package does not authorize WP-40-B1, geometry rendering, Profile Adoption production implementation, database/schema changes, or a rewrite of the existing research model.** The current research tools remain isolated from the production solution.

## 2. Binding product decisions

Implement and test these decisions as the expected product behavior:

1. **No scale levels (OD-N2-1 L0).** V1 has no World/Region/Locality/Site scale-level entity or Extent-to-level classification. Extent does not derive precision parameters.
2. **Author input.** The author supplies a positive `s` (smallest meaningful feature size), expressed in the Map Spatial Reference coordinate unit.
3. **Fixed relation (OD-N2-3).** Derive `t = s / 2` exactly. No per-level coefficient table and no Extent-dependent coefficient.
4. **Quantization bound.** Derive `Q = t / 10 = s / 20` as an exact rational pair. Do not assume Q is representable by System.Decimal.
5. **Rounding (OD-N3-1).** Use nearest rounding with ties-to-even (`MidpointRounding.ToEven`). Derive the unique `p*` with the existing §8.3 exact integer algorithm and Gate Q1/Q2. The representation token is exactly `decimal-fixed/<p*>`.
6. **Exact input/carrier rules (OD-N3-3).** `s` must be positive and exactly representable as System.Decimal. `t=s/2` must also be exactly representable as System.Decimal; no rounding, truncation, saturation or silent normalization that changes value. After exact rational derivation and canonical normalization, Q must pass Gate Q1: scale ≤ 28 and coefficient magnitude ≤ `2^96−1`. Gate Q2 remains defensive: `p* ≤ 28`.
7. **Extent capability gate (OD-N2-4 A).** At Profile Adoption, calculate `M = max(|MinX|, |MaxX|, |MinY|, |MaxY|)` from the declared Extent snapshot and check exactly:
   `t ≥ 10 · u · M`, where `u = 2^-53`.
   Equality accepts. A value below the threshold rejects adoption with a typed diagnostic. Use exact integer/rational arithmetic; no floating point and no intermediate System.Decimal multiplication for `10·u·M`.
8. **Extent is not a geometry domain.** This adoption check proves numeric coverage of the declared Extent rectangle only. It must not require geometry to remain inside Extent. Coordinates outside Extent continue to be judged independently by B3/B4′ at publication.
9. **Failure is fail-closed.** A rejected parameter or Extent gate must not create/bind a candidate Spatial Reference definition. No silent fallback to a different `s`, `t`, `Q`, `p*` or rounding mode.

## 3. Important distinction from the existing research baseline

The existing FIX1 research tool implements the r9 research model where `s` is recorded but does not participate in deriving `p*`; this is correct for the pre-sign-off research model.

Do not silently change the meaning of the existing 71 research fixtures or their expected values. Add a **separate product-decision fixture group/schema** for the new author-input path. Keep the existing research fixture suite green and unchanged except for strictly necessary schema/tool extension that preserves all existing expectations.

The product fixture path must explicitly derive `t` from `s` before reusing the exact `Q` / `p*` algorithm. The expected results must be hand-derived independently and reviewed before being encoded.

## 4. Required fixture matrix

All fixtures must carry stable IDs, exact decimal-text inputs, normalized integer-pair forms, hand-derived expected outputs, actual outputs, and a clear failure reason where applicable. Never use a tool's computed output as its own expected value.

### 4.1 Positive derivation cases

Use nearest/ToEven throughout.

| Fixture | s | Expected t | Expected Q | Expected p* | Expected token | Extent M |
|---|---:|---:|---:|---:|---|---:|
| SIGN-001 | 100 | 50 | 5 | 0 | decimal-fixed/0 | 1,000,000 |
| SIGN-002 | 10 | 5 | 0.5 | 0 | decimal-fixed/0 | 1,000,000 |
| SIGN-003 | 1 | 0.5 | 0.05 | 1 | decimal-fixed/1 | 1,000,000 |
| SIGN-004 | 0.1 | 0.05 | 0.005 | 2 | decimal-fixed/2 | 1,000,000 |
| SIGN-005 | 0.01 | 0.005 | 0.0005 | 3 | decimal-fixed/3 | 1,000,000 |
| SIGN-006 | 2×10^-27 | 1×10^-27 | 1×10^-28 | 28 | decimal-fixed/28 | 1×10^-13 |

For each Extent M, use a valid symmetric rectangle such as `[-M,+M] × [-M,+M]`. Confirm the adoption gate passes exactly. These values are selected to stay inside the numeric capability bound; the fixture must calculate the exact inequality rather than rely on the table's visual magnitudes.

### 4.2 Half-quantum / Decimal carrier rejection cases

| Fixture | Input | Expected result | Reason |
|---|---|---|---|
| SIGN-NEG-001 | `s=0` | reject | s must be strictly positive |
| SIGN-NEG-002 | `s<0` | reject | s must be strictly positive |
| SIGN-NEG-003 | `s=1×10^-28` | reject | exact `s/2=5×10^-29` is not representable by System.Decimal |
| SIGN-NEG-004 | `s=decimal.MaxValue` | reject | exact half is not representable as a System.Decimal value; do not accept a rounded division result |
| SIGN-NEG-005 | `s=1×10^-27` | reject | `t=5×10^-28` is representable, but `Q=5×10^-29` normalizes to scale 29 and fails Gate Q1 |
| SIGN-NEG-006 | `s=3×10^-27` | reject | `t=1.5×10^-27` is representable, but `Q=1.5×10^-28` normalizes to scale 29 and fails Gate Q1 |
| SIGN-NEG-007 | malformed / non-finite / missing s | reject | invalid decimal input; stable typed parse/validation error |

### 4.3 Exact minimum legal boundary

`SIGN-006` is the minimum legal derived boundary for this relation:

- `s=2×10^-27`
- `t=1×10^-27`
- `Q=1×10^-28` (Gate Q1 scale 28 accepts)
- nearest `p*=28` (Gate Q2 accepts)
- `decimal-fixed/28`

Add adjacent rejected cases on both sides where the input is a legal System.Decimal but the derived Q fails Gate Q1. The fixture must prove the carrier boundary, not merely compare the numeric magnitude against `10^-27`.

### 4.4 Extent adoption gate boundary

Use the already contract-pinned legal profile case `s=2, t=1, Q=0.1, p*=1` and the exact B4′ boundary:

| Fixture | Extent M | Expected |
|---|---:|---|
| SIGN-EXT-001 | 900719925474099.2 | accept; `10·u·M = t` exactly |
| SIGN-EXT-002 | 900719925474099.3 | reject; strictly exceeds the capability threshold |
| SIGN-EXT-003 | 900719925474099.1 | accept; strictly inside the threshold |

Also cover:
- asymmetric Extent bounds, proving M is the maximum absolute value of all four edges rather than width, height, area or diagonal;
- negative-only and mixed-sign Extents;
- zero-containing Extent;
- a large but System.Decimal-representable Extent that fails the adoption gate;
- exact equality and one-representable-decimal-step beyond equality;
- Extent values outside the numeric capability gate are rejected for adoption, but a geometry coordinate outside Extent and inside B3/B4′ remains publishable (the latter remains a separate publication fixture/test and must not be converted into an Extent containment rule).

### 4.5 Rounding and representation boundary

- Pin nearest/ToEven as the only V1 product mode for this adoption path.
- Reuse existing exact p* fixtures for B1/B2 and R5-F1 boundaries; add at least one product-path fixture proving the selected `s → t → Q → p* → token` chain reaches the same exact result.
- Verify ties-to-even at actual coordinate quantization boundaries (even and odd retained integer cases), not merely the p* derivation.
- Verify output token grammar is exactly `decimal-fixed/0` through `decimal-fixed/28`; reject other rounding names and token forms at the product validator boundary.

## 5. Independent implementations and expected-value discipline

1. C# remains the primary research executable, using `BigInteger` integer/rational pairs for all decisions.
2. Python remains a genuinely independent second implementation. It must parse original fixture inputs and derive `t`, `Q`, `p*`, the Extent gate and token itself; it must not read C# computed values as its expected results.
3. Both implementations compare against hand-authored expected values in the fixture source and then compare their outputs against each other.
4. No binary floating point, `Math.Log10`, `double`, `float`, or approximate epsilon is allowed in any decision path.
5. System.Decimal may be used only for explicit carrier representability/cross-check behavior, not as an intermediate arithmetic engine for the rational comparisons.
6. A mismatch in any derived field, rejection category, reason code, gate equality result or output token must fail the fixture and return a non-zero process exit code.

## 6. Negative self-tests

Extend the existing temporary-copy mutation self-test. Do not mutate the official fixtures.

Required mutations:
- change an expected `t`;
- change an expected `Q`;
- change an expected `p*` or representation token;
- flip an Extent equality fixture from accept to reject (and vice versa);
- mutate an expected typed rejection code;
- mutate the Extent M_max source value or one of its four source edges;
- break the selected ToEven rounding expectation.

Each mutation must:
1. run against a temporary copy of the fixture corpus;
2. be detected by the real executable;
3. fail the intended fixture (not merely any unrelated assertion);
4. return non-zero;
5. leave the official fixture corpus byte-for-byte unchanged.

A final clean run must pass all original research fixtures and all new product fixtures.

## 7. macOS CI evidence

Add or extend a focused GitHub Actions workflow for this research package only. It must not add the research project to the production solution or production build graph.

Required matrix:
- `windows-latest` × `Debug`
- `windows-latest` × `Release`
- `macos-latest` × `Debug`
- `macos-latest` × `Release`

Each matrix cell must:
1. install/use the repository-pinned .NET SDK version and Python version policy (do not silently use a different SDK);
2. build the C# research tool with warnings as errors;
3. run the original 71-fixture research suite;
4. run the new product-decision fixture suite;
5. run the Python independent cross-check;
6. run the negative self-test against the matching Debug/Release executable;
7. upload machine-readable result JSON and human-readable logs/reports as CI artifacts, including OS, architecture, SDK/runtime, Python version, configuration, commit SHA and test counts.

If the repository already has a reusable workflow convention, follow it. Do not duplicate a generic build workflow or add unrelated full-solution jobs. CI must be deterministic and must not depend on external services beyond normal SDK/package restore.

## 8. Documentation outputs

Update only the research/sign-off documents in this package until all evidence passes:

- `EXTENT-N2-N3-OPEN-DECISIONS.md`: update OD-N3-2 status only after the fixture and independent verification evidence is complete; keep OD-N3-4 open until macOS Debug/Release artifacts are inspected and accepted.
- Add a concise sign-off report with exact commit SHA, commands, environment, counts, fixture inventory, negative-test mutation inventory, Windows/macOS matrix artifact references and known limitations.
- Update research tool READMEs with the new product fixture commands and CI invocation.
- Do not edit `DESIGN-EXTENT-contract-v0.1.md` or the Spatial Reference ownership contract in this work package. Contract synchronization is a separate, explicit final review step after independent acceptance, so the current r9 baseline remains an honest record until then.

## 9. Out of scope

- WP-40-B1 and all formal geometry rendering/projection.
- Production Profile Adoption implementation or changes to `MapSpatialReferenceService`.
- Database schema, migrations, persisted profile fields or Core Domain production code.
- Introducing scale-level entities or Extent-to-profile auto-selection.
- Changing existing FIX1 expected results or treating illustrative research bands as adopted product semantics.
- Post-content Spatial Reference conversion.
- Any distributed, multi-user, multi-process coordination or concurrency infrastructure.

## 10. Acceptance criteria

The package is **READY FOR INDEPENDENT REVIEW** only when all are true:

- [ ] Original FIX1 research suite remains unchanged in meaning and passes.
- [ ] Every required product fixture has independently hand-derived expected values.
- [ ] C# and Python each derive the full chain independently and have zero disagreements.
- [ ] Exact equality accepts and one-step-beyond rejects for the Extent gate.
- [ ] Exact half derivation, Gate Q1, Gate Q2 and System.Decimal carrier failures are typed and fail-closed.
- [ ] Extent remains distinct from geometry content legality; outside-Extent but B3/B4′-valid content is not rejected by this gate.
- [ ] Every negative mutation is detected at the intended fixture with non-zero exit; clean corpus remains unchanged and passes.
- [ ] Windows/macOS × Debug/Release matrix is green and artifacts are retained.
- [ ] Reports record exact source SHA and reproducible commands.
- [ ] No production source, schema, formal contract or WP-40-B1 code was changed.

**Independent review is mandatory.** The reviewer must inspect the fixture source, C# implementation, Python implementation, workflow, artifacts and diff against the declared baseline. A green CI badge alone is insufficient.

## 11. Handoff instructions

Deliver:
1. implementation branch and PR targeting `design/extent-n2-n3-product-decisions`;
2. commit/parent SHAs and exact changed-file inventory;
3. fixture expected-value derivation notes;
4. Windows/macOS matrix run URLs and uploaded artifacts;
5. negative-selftest report;
6. explicit statement that no production code/contracts/schema were changed.

Do not merge the PR, update `master`, synchronize formal contracts, or start WP-40-B1. Stop at **READY FOR INDEPENDENT REVIEW**.

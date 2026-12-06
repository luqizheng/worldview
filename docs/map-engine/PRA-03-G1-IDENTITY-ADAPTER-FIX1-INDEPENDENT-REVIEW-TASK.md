# PRA-03 G1 Identity Adapter FIX1 — Independent Fresh-Clone Review Task

- Date: 2026-12-06
- Review type: independent, read-only source and test review; fresh clone required
- Implementation PR: [#113](https://github.com/luqizheng/worldview/pull/113) — merged by `e59848269d107eff25e5fd7ab93f5ccf69b33ff9`.
- Exact implementation/test HEAD: `d59167d1586d9f828a7b8ce143f7edce4430ff2e`
- Base: `792423c558dd95106b7fdff2a2655c84b5867844`
- Exact-head Windows CI: [Run 47624653816](https://github.com/luqizheng/worldview/actions/runs/47624653816) — PR #113 HEAD `d59167d1586d9f828a7b8ce143f7edce4430ff2e`; Debug **1,796 passed / 0 failed / 0 skipped**, Release **1,792 passed / 0 failed / 0 skipped**.
- Scope: G1 Identity Adapter FIX1 only. Do not start or infer authorization for G2–G5.

## 1. Independence and evidence rules

1. Use a new temporary directory and a fresh clone of `https://github.com/luqizheng/worldview.git`; do not rely on an existing checkout, cached worktree, previous review report, or implementation-author conclusions.
2. Fetch and read root `plan.md` first, then the PRA-03 V0.5 Taskbook and applicable G1 predicate / identity-adapter contract material before inspecting implementation code.
3. Check out the exact target SHA in detached-HEAD mode and verify the worktree is clean. Record `git rev-parse HEAD`, base relationship, OS, SDK/runtime versions and commands.
4. Review the complete PR diff and the integrated call graph around each changed method. Do not limit review to the changed lines; search for alternate conversion/narrowing paths and all call sites.
5. Run focused regression tests and the full Windows Debug and Release test suites from the fresh clone. Re-query exact-head CI Run 47624653816 and verify that its commit SHA is exactly the target SHA. Do not transfer evidence from any other SHA.
6. Do not modify production source, tests, the target branch or PR #113 (now merged). Deliver the report as a new file on a separate review branch/PR. State any unavailable execution capability explicitly; never describe static inspection as a fresh-clone review or claim tests that were not run.
7. Disclose the reviewer identity and whether identity independence from the implementation author is established. Procedural independence and identity independence must not be conflated.

## 2. Findings to re-verify separately

### F1 — Inverse Domain Decimal representability

Target:
- `WorldView/src/WorldView.Presentation/Projection/IdentityProjectionAdapter.cs`
- `WorldView/tests/WorldView.Presentation.Tests/Projection/IdentityProjectionAdapterTests.cs`

Verify that:
- successful `decimal.TryParse` is not treated as proof of exact representability;
- the candidate `DomainCoordinate` is passed through the same approved Forward adapter;
- both original Map-coordinate X/Y binary64 bit patterns are compared exactly (not with tolerance or decimal equality);
- any lossy axis, invalid forward result, unsupported source, range issue or unexpected condition fails closed with no Domain coordinate returned;
- the comparison cannot be bypassed by another inverse caller or alternate conversion path;
- tests cover both signs, values just outside Decimal's exact scale/precision, exactly representable minimum scale, Decimal range boundaries, large finite values, exponent forms and mixed-axis cases as appropriate.

Specifically challenge whether the Forward check proves the intended contract for every accepted input, including signed zero, subnormal values, Decimal maximum/minimum boundaries, and values that parse after rounding. Distinguish a real defect from a deliberately rejected value.

### F2 — Map length to Skia device-float boundary

Targets:
- `WorldView/src/WorldView.Desktop/Rendering/DevicePixel.cs`
- `WorldView/src/WorldView.Desktop/Rendering/MapSceneRenderer.cs`
- `WorldView/tests/WorldView.Desktop.Tests/Presentation/ViewportTransformTests.cs`

Verify that:
- map length is finite and non-negative;
- zoom and render scaling are finite and strictly positive;
- each intermediate multiplication is checked for non-finite overflow;
- the final value is within finite `float` range before narrowing;
- no NaN or Infinity can reach Skia through stroke widths, marker radii, or another map-length path;
- exceptions/failure semantics are deterministic and consistent with renderer lifecycle expectations;
- tests exercise ordinary values, invalid inputs, double intermediate overflow and float-range overflow.

Challenge boundary cases including zero, negative zero, subnormal/underflow, exact `float.MaxValue`, values just above it, and extreme finite zoom/scaling combinations. Determine whether any underflow/rounding behavior violates the actual rendering contract.

## 3. Broader G1 regression and architecture checks

- Confirm the approved dual-branch Spatial Reference predicate remains the sole admission authority; the adapter does not reimplement or bypass it.
- Confirm accepted branch evidence is the one carried by the authoritative immutable source snapshot and cannot be substituted by caller-provided labels or defaults.
- Confirm `ProjectionDefinition.NotConfigured` remains unchanged and no synthetic Configured identity is created.
- Confirm all exact Domain geometry → Map conversions use the approved adapter.
- Confirm camera pan/zoom math remains separate from Domain→Map identity projection.
- Confirm binary64 is retained through Map→logical conversion and float narrowing occurs only at explicit device boundaries.
- Search for any additional unchecked map-length/device-float casts or inverse Decimal conversions outside the changed call sites.
- Review failure-path behavior, nullability, exception handling, and test quality. Report newly discovered P0/P1/P2/P3 findings separately; do not force every observation into F1/F2.

## 4. Required execution record

Include:
- fresh-clone commands and clean-worktree proof;
- exact target SHA and base SHA;
- `dotnet --info` (or equivalent SDK/runtime inventory);
- focused test commands and exact results;
- full Debug and Release restore/build/test commands and per-project totals;
- exact-head CI re-query and matching SHA evidence;
- source files and call paths inspected;
- any test/tooling limitations and any unexecuted requirement.

## 5. Required verdict format

Provide an explicit verdict for each item:
- F1: PASS / FAIL / BLOCKED
- F2: PASS / FAIL / BLOCKED
- G1 overall adapter implementation: APPROVED / APPROVED_WITH_FOLLOW_UP / CHANGES_REQUIRED / BLOCKED

For each FAIL or BLOCKED item, give a reproducible minimal case, exact file/line, impact, and required correction. For each PASS, cite the source path, test(s), and execution evidence. Do not close a finding solely because CI passed.

The report must state whether G1 can be accepted. Product-owner acceptance remains a separate decision. Until that acceptance is recorded, G1 is not complete and G2–G5 remain BLOCKED / NOT AUTHORIZED.

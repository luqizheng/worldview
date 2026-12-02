# WP-40-B1 I6 Independent Technical Review 01

Date: 2026-12-02  
PR: https://github.com/luqizheng/worldview/pull/83  
Branch: `feat/wp-40-b1-i6-desktop-renderer`  
Reviewed implementation and test HEAD: `e26c9ab6f5497636c66236d44c2011864a0036a9`  
Base: `2282474082da76ce9d16ebd17a50ce14e1936e94`

## Review status and correction history

The earlier review text at implementation HEAD `eca2e8cf59354673ac542216ddae50bbbc808aac` is superseded. It claimed that the identity-mismatch and neutral-camera fallback paths had regression coverage, but the test file at that HEAD did not contain those focused tests. The earlier ACCEPTED disposition must not be used as acceptance evidence.

This replacement review evaluates the implementation and focused regression tests at `e26c9ab6f5497636c66236d44c2011864a0036a9`, including the additional isolated identity-mismatch cases.

## Review scope

Reviewed against WP-40-B1 Taskbook R13 §§5.8, 8.4 and 9, DESIGN-SCENE r14 §5.7, the I5 source/publication boundary, and the complete PR patch:

1. Rendering only the authoritative `SceneLayerIds.MapGeometry` content layer.
2. Deterministic global draw order: Landmass polygons → River lines → POI points.
3. STYLE-01 fill/stroke colors, alpha, map-space stroke widths and marker radii.
4. Binary64 map-to-logical-viewport transformation followed by DPI scaling and only then narrowing to Skia device coordinates.
5. Default camera source identity validation, RenderBounds fallback and neutral default fallback.
6. Last-known-good snapshot behavior during source refresh, preservation of explicitly user-adjusted camera state, UI-thread-only camera application and one atomic snapshot read per captured frame.
7. Separation of `ViewportDemoScene` from formal Presentation SceneItems.
8. Scope boundaries: no hit testing, selection, editing, labels, culling, spatial index, LOD, schema/migration changes, new projects/assemblies or generalized/distributed concurrency infrastructure.

## Focused fallback test evidence

The regression file `WorldView/tests/WorldView.Desktop.Tests/Presentation/MapViewportBindingDefaultCameraFallbackTests.cs` now covers:

- `Binding_DeclaredExtentWithEitherMismatchedSnapshotIdentity_FitsSnapshotRenderBounds` as two theory cases: Map Initial State identity mismatch while Spatial Reference matches, and Spatial Reference identity mismatch while Map Initial State matches. Both assert that the camera is fitted to the published snapshot point at (100, 200), not the stale declared extent around (10,000–20,000).
- `Binding_MismatchedExtentAndEmptyRenderBounds_UsesNeutralDefaultCamera`: publishes a real SCID/2 snapshot with empty content bounds, supplies mismatched declared source identities, and asserts exact equality with `ViewportCamera.Default`.

The tests construct complete typed identities and publish actual snapshots; they do not rely on null snapshots or absent identity metadata. Both independent mismatch cases and the empty-bounds fallback executed successfully in CI.

The implementation guard requires both typed identities to match before a declared extent can be used with a published snapshot. A mismatch proceeds to the snapshot's RenderBounds. If those bounds are empty, or cannot be fitted because the computed dimensions/zoom are non-finite or non-positive, the binding applies `ViewportCamera.Default`. The dedicated regression test exercises the empty-bounds path; invalid numeric bounds are guarded in implementation but are not separately represented by a dedicated test in this review.

## Findings

| Severity | Findings |
|---|---|
| P0 | None |
| P1 | None |
| P2 | None |

No remaining blocking or non-blocking findings were identified in the reviewed I6 scope. The earlier test-evidence defect is corrected by this replacement report and the isolated tests above.

## Exact-head CI

Workflow run #1070 (`46914780485`) on reviewed HEAD `e26c9ab6f5497636c66236d44c2011864a0036a9`:

| Configuration | Restore | Build | Test |
|---|---|---|---|
| Windows Debug | PASS | PASS | PASS — Desktop.Tests 195/195 |
| Windows Release | PASS | PASS | PASS — Desktop.Tests 191/191 |

Both new identity-mismatch theory cases, the empty-bounds fallback test, and the existing Desktop renderer test suite passed. The run completed successfully in both configurations. Existing xUnit1051 warnings were emitted from `DesktopPresentationR1RemediationTests.cs`; the new fallback test file did not emit those warnings.

macOS CI remains temporarily disabled by explicit product-owner decision. macOS is still a supported target platform and is not claimed validated by this review.

## Disposition

**I6 implementation, focused fallback regression coverage and exact-head Windows Debug/Release CI are ACCEPTED at HEAD `e26c9ab6f5497636c66236d44c2011864a0036a9`. No P0/P1/P2 findings remain.** PR #83 was subsequently merged into `master` after explicit product-owner authorization (merge commit `8ff698abc9aa58647d3c903612e05ce9a8968767`). I6 is integrated; I7 may proceed as the next serial slice after reviewing the integrated master baseline.

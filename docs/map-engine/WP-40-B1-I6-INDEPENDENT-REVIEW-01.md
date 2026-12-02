# WP-40-B1 I6 Independent Technical Review 01

Date: 2026-12-02  
PR: https://github.com/luqizheng/worldview/pull/83  
Branch: `feat/wp-40-b1-i6-desktop-renderer`  
Reviewed implementation HEAD: `eca2e8cf59354673ac542216ddae50bbbc808aac`  
Base: `2282474082da76ce9d16ebd17a50ce14e1936e94`

## Review scope

A separate second-pass audit was performed against WP-40-B1 Taskbook R13 §§5.8, 8.4 and 9, DESIGN-SCENE r14 §5.7, the I5 source/publication boundary, and the complete PR patch.

The review covered:

1. Rendering only the authoritative `SceneLayerIds.MapGeometry` content layer.
2. Deterministic global draw order: Landmass polygons → River lines → POI points.
3. STYLE-01 fill/stroke colors, alpha, map-space stroke widths and marker radii.
4. Binary64 map-to-logical-viewport transformation followed by DPI scaling and only then narrowing to Skia device coordinates.
5. Declared Map Extent default framing, exact Map Initial State / Spatial Reference identity matching, RenderBounds fallback, and neutral default fallback.
6. Last-known-good snapshot behavior during source refresh, preservation of explicitly user-adjusted camera state, UI-thread-only camera application, and one atomic snapshot read per captured frame.
7. Separation of `ViewportDemoScene` from formal Presentation SceneItems.
8. Scope boundaries: no hit testing, selection, editing, labels, culling, spatial index, LOD, schema/migration changes, new projects/assemblies, or generalized/distributed concurrency infrastructure.

## Findings

| Severity | Findings |
|---|---|
| P0 | None |
| P1 | None |
| P2 | None |

The declared extent is carried as immutable source metadata on the preparation plan and remains outside `SceneSnapshot`. The Desktop binding associates it with both authoritative source identities. While a last-known-good snapshot is still published, a new extent is used only when its Map Initial State and Spatial Reference identities match that snapshot; otherwise the current snapshot's RenderBounds remains the framing fallback until the replacement is published. Camera mutation is deferred to UI-thread frame capture, which reads the published snapshot exactly once.

The renderer consumes only the map geometry layer and preserves the binary64 transform boundary. The demo fixture remains an independent Desktop-only path.

## Exact-head CI

Workflow run #1063 (`46890116571`) on reviewed HEAD `eca2e8cf59354673ac542216ddae50bbbc808aac`:

| Configuration | Restore | Build | Test |
|---|---|---|---|
| Windows Debug | PASS | PASS | PASS — Desktop.Tests 192/192 |
| Windows Release | PASS | PASS | PASS — Desktop.Tests 188/188 |

The complete solution test run passed in both configurations. macOS CI remains temporarily disabled by explicit product-owner decision; macOS is still a supported target platform and is not claimed validated by this review.

## Disposition

**I6 implementation and regression coverage are ACCEPTED. No P0/P1/P2 findings remain.** The PR is ready for integration after product-owner authorization.

# PRA-04 — Text Shaping and Viewport-wide Label Layout Source Audit V0.1

- Date: 2026-12-17
- Baseline: `master` @ `dd958a1979887854a981c62e468e606fe49d104d`
- Status: **SOURCE AUDIT COMPLETE — DESIGN DRAFT; NO IMPLEMENTATION AUTHORIZATION**
- Scope: Presentation text pipeline, formal scene projection, Desktop renderer, font/shaping dependency evidence.

## 1. Executive result

PRA-04 is not a renderer-only text-drawing task. The current formal scene pipeline has no semantic label content, no shaped-text representation, no viewport-wide layout stage and no glyph-run renderer. The demo renderer calls Skia `DrawText` directly for grid coordinates, landmass names, river names and POI names; that code is not a production label system.

The design must add a complete, immutable path:

`authoritative semantic label source → renderer-neutral label candidate → shaped text run → viewport placement → collision/decluttering decision → glyph rendering`.

The semantic source must be explicit and identity-bearing. The current projection member snapshot contains object identity/type/schema and geometry asset descriptors, but no display name, localized name, label policy or priority. P0 follow-up against the current Domain registry resolved the canonical object-name source: the current Object Definition's `canonical_name` field. No display string may be fabricated from a GUID or inferred from geometry.

## 2. Verified repository facts

### 2.1 Scene model and ownership

- `WorldView.Presentation` is intentionally renderer-host independent: its project references Application only and must not acquire Avalonia, SkiaSharp, database/ORM or UI dependencies.
- `SceneContentModel.cs` currently defines map-space binary64 points/bounds, geometry containers, `SceneStyle`, `SceneItemSource`, and geometry-only `ScenePointItem`, `SceneLineItem`, `ScenePolygonItem` content.
- `SceneContentFingerprint` hashes geometry/style renderable content. Label text, language, font and label policy are not currently represented.
- `SceneSnapshot` is immutable and published as a complete frame input. It owns immutable layers and, after G5, one eagerly built immutable spatial index.
- `SceneAssembler` currently assembles Background and MapGeometry plus optional layers. It has no dedicated label payload or label layer contract.
- `MapSceneContentProjector` projects the closed M1 set: POI/Point, River/Line and Landmass/Polygon. It deterministically orders geometry items but does not project semantic names.
- `MapSceneProjectionMemberSnapshot` carries ObjectIdentityId, TypeKey, ObjectTypeSemanticsId, ObjectTypeSchemaVersion and GeometryAssets. It does not carry label text or localization metadata.

### 2.2 Desktop renderer and viewport

- `MapSceneRenderer.DrawSnapshotContent` currently renders Polygon → Line → Point, filtering the original ordered geometry stream through the snapshot-owned G5 broad-phase index.
- The formal path has no label render pass.
- The demo-only path uses `SKPaint` + `SKCanvas.DrawText` for coordinate ticks, landmass names, river names and POI names. It is deliberately isolated from formal content.
- `ViewportFrameInput` captures immutable snapshot, logical viewport width/height, RenderScaling, camera center, zoom and viewport generation.
- `ViewportTransform` supplies pure world↔logical-pixel transforms. Logical pixels and device pixels are distinct; RenderScaling is applied only at the device boundary.
- Avalonia 12.1.6 and `Avalonia.Fonts.Inter` 12.1.6 are referenced by Desktop. Inter is not a complete multilingual fallback solution, especially for CJK.
- Desktop project does not directly declare `SkiaSharp.HarfBuzz` or a HarfBuzz shaping package in its project file. Repository code search for HarfBuzz returned no matches; the result was marked incomplete by GitHub, so this is evidence of no visible direct use, not proof that no transitive native component exists.
- No repository-owned font asset manifest or explicit font fallback policy was found in the inspected source tree.

### 2.3 Semantic label source follow-up (P0)

- `ICoreDomainDatabase.ReadObjectDefinition(projectId, objectIdentityId)` is the Domain-owned read port for the current authoritative `ObjectDefinitionRecord`; its contract requires payload/hash verification and returns null when no definition exists.
- The current built-in Object Type descriptor registry declares `canonical_name` for all ten base types. It is required for eight types and optional for `terrain_region` and `road`. The adopted Building and Cave typed aggregate schemas also define `canonical_name` as the root object name.
- `ObjectTypeRecord.DisplayName` is the display name of the Object Type category (for example, “River”), not the name of an individual River object. It must never be substituted for `canonical_name`.
- `MapSceneProjectionMemberSnapshot` currently omits the current Definition payload/name, and `ReadMapSceneProjectionSourceUseCase` currently does not call `ReadObjectDefinition`; this is the precise missing Application projection input.
- P0 conclusion: use the current Definition's validated `canonical_name` as the V1 semantic label text. Keep `ObjectIdentityId` as stable label source identity. Do not add a second name store or a Domain schema/migration. Optional/missing/blank `canonical_name` means that object produces no label (with a diagnostic), not a synthesized fallback. Localization variants are not currently represented by the verified source contract and are deferred; do not invent localized variants.
- Because the shared Definition is explicitly a current-definition authority (not revisioned), a Definition edit must refresh/re-publish the affected scene source snapshot and invalidate label/layout content keyed by its source identity/content revision. It must not pretend the name is historical or time-zero state.

### 2.4 Test infrastructure

- Presentation tests already cover immutable scene content, scene assembly, fingerprints, publication freshness and deterministic geometry identity.
- Desktop tests include CPU pixel-oracle tests for renderer equivalence, hit-pixel cross-checks and end-to-end real map content.
- PRA-04 can extend the existing split: pure shaping/layout tests in a renderer-neutral testable layer; backend glyph raster and pixel-oracle tests in Desktop tests.
- Current project targets .NET 11.0 and Avalonia 12.1.6. Any native shaping package must be proven against the actual resolved SkiaSharp/Avalonia dependency graph before adoption.

## 3. Gaps and design implications

| Gap | Consequence | Required design response |
|---|---|---|
| No semantic label source | No valid text to render | Define an explicit label source contract; do not derive names from IDs |
| No label candidate model | Geometry and semantic text are coupled or lost | Add immutable label candidates with stable identity and anchor/path |
| No shaping representation | UTF-16 character count cannot measure visual text | Shape Unicode runs and preserve glyph IDs, advances, offsets, clusters and font identity |
| No paragraph bidi/fallback contract | Mixed-script labels can render in wrong order or missing glyphs | Explicit bidi resolution, script/language segmentation and deterministic font fallback |
| No viewport layout | Anchored labels overlap unpredictably | Generate viewport candidates, collision-test final logical-pixel bounds, select deterministically |
| No temporal stability | Labels flicker/reorder on tiny pans | Stable tie-breaks and bounded hysteresis policy; never let prior frame become authority |
| No cache keys | Stale glyph/layout output can leak across contexts | Separate shaped-run and viewport-layout cache identities/invalidation |
| No glyph renderer | DrawText shortcut bypasses shaping | Render shaped glyph runs at device-pixel boundary |

## 4. Dependency and font proof status

**Not yet proven.** The repository does not directly reference a HarfBuzz package in the inspected Desktop project. Avalonia's font/text stack and Skia's rendering stack are present, but it is not yet established that an Avalonia text-layout object can be transferred to the current SKCanvas pipeline without losing glyph shaping, bidi, fallback or pixel control.

Before implementation authorization, a bounded technology spike must compare:
1. Avalonia text layout/renderer integration with the existing Skia draw operation;
2. SkiaSharp.HarfBuzz / HarfBuzzSharp shaping plus an explicit paragraph bidi and font fallback strategy.

The spike must report exact resolved package/native versions, Windows runtime behavior, CJK + Latin + Arabic mixed-direction shaping, font fallback, glyph metrics, CPU pixel output, packaging footprint and licensing. Do not add a shaping package or font payload to production until the spike proves the complete path.

## 5. Source audit conclusion

PRA-04 design is ready to specify as a new Presentation-owned text/label subsystem with a Desktop glyph backend. It must not put Avalonia/Skia types into Presentation or Domain. P0 is resolved without Domain schema changes: Application must project the validated current Definition `canonical_name` alongside each member's stable identity. Localization remains deferred until an authoritative localized-name model exists.

No production source, tests, package references, font assets, database objects or UI were changed during this audit.


## 6. P0 resolution addendum — 2026-12-17

P0 is **RESOLVED**. The source is the current Domain `ObjectDefinitionRecord` read through `ICoreDomainDatabase.ReadObjectDefinition`; the semantic field is `canonical_name`. The source is current shared/current Definition state, not a revisioned or time-zero name. The Application projection is missing this field today and must add it when implementation is separately authorized. Missing/blank optional names omit that label; no type-name/ID/geometry fallback is permitted. Localization is deferred.

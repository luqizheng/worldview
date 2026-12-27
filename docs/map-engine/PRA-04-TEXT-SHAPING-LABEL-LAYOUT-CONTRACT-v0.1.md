# PRA-04 — Text Shaping and Viewport-wide Label Layout Contract V0.1

- Date: 2026-12-17
- Status: **ACCEPTED WITH CONDITIONS — P2 design work authorized; implementation not authorized**
- Planning authority: repository-root `plan.md`, Phase 6 and §10.110
- Source baseline: `master` @ `dd958a1979887854a981c62e468e606fe49d104d`
- Depends on: PRA-01 immutable scene publication, PRA-02 viewport lifecycle/transform, PRA-03 projection/spatial index/renderer culling (G5 integrated).
- Downstream consumer: PRA-05 batching, Spatial Chunks and LOD.

## 1. Goal

Deliver a correct, multilingual, deterministic, viewport-wide label pipeline for the production 2D map renderer. Text is shaped before placement; placement is resolved across the entire viewport; glyphs are rendered from shaped glyph runs. The pipeline is presentation-only and consumes immutable semantic inputs and one captured viewport frame.

## 2. Non-goals

- No Domain schema, persistence, migration or authoritative business-data changes in this package.
- No label editing UI, authoring tools, localization management UI or map decoration editor.
- No automatic generation of semantic names from IDs, geometry coordinates or type keys.
- No curved-path labels in V1 unless a separately justified acceptance fixture proves they are essential; straight horizontal labels first.
- No GPU text stack, global mutable font registry or mandatory background worker/concurrency framework.
- No PRA-05 chunk/LOD implementation; only define stable integration points.
- No macOS V1 validation. Windows is the V1 platform; keep abstractions portable so macOS can follow later.

## 3. Layering and authority

1. **Semantic label source**: an explicit immutable source contract supplies stable label identity, text/localization candidates, language/script hint where known, priority class, visibility/scale policy, anchor or path reference, and source revision/context identity. It is authoritative input; Presentation does not invent names.
2. **Presentation label candidate**: renderer-neutral immutable value in map coordinates. It carries source identity, selected text and language metadata, anchor/path, placement alternatives, style token, priority and deterministic tie-break identity.
3. **Text shaping**: converts Unicode text into one or more immutable shaped runs. A run records resolved typeface identity/version, glyph IDs, advances, offsets, source clusters, script, language, direction and metrics. UTF-16 length or character count is never used as visual width.
4. **Viewport layout**: transforms candidate anchors/paths using the captured `ViewportFrameInput`, creates logical-pixel placement alternatives and collision bounds, and selects a deterministic non-overlapping subset.
5. **Glyph backend**: Desktop-only adapter consumes shaped runs and resolved placements and emits glyphs to the current Skia surface. Avalonia/Skia objects must not cross into Presentation.

### 3.1 V1 semantic source binding (P0 resolved)

- The authoritative V1 object label text is the current Object Definition field `canonical_name`, read through the Domain-owned `ICoreDomainDatabase.ReadObjectDefinition(projectId, objectIdentityId)` port. Application validates/obtains the current definition; Presentation receives only an immutable copied string and source identity.
- Stable label source identity is `ObjectIdentityId` (scoped by Project/Map context as needed). Do not use `ObjectTypeRecord.DisplayName`: it names the type category, not an individual object.
- The current descriptor registry declares `canonical_name` for all ten base Object Types (required except optional on `terrain_region` and `road`); adopted Building/Cave aggregate schemas also declare the root `canonical_name`.
- If the current Definition is absent, or an optional `canonical_name` is absent/blank, emit no label and record a source diagnostic. Never synthesize text from ID, TypeKey, geometry or demo content.
- This is a **current-definition** source, not historical/time-zero text. A Definition edit changes the scene's semantic label snapshot and invalidates dependent layout output. It must not be presented as a historical name.
- The existing `SceneContentIdentity` SCID/2 encodes Map Initial State revision + Spatial Reference identity + presentation context; it does **not** encode current Object Definition. Existing `SceneContentFingerprint` encodes geometry/style only. Do not pretend either existing identity changes when `canonical_name` changes.
- Add a separate deterministic `LabelSourceFingerprint` / label-content identity. Its canonical input must include the stable Object identity and exact selected canonical text for every eligible member (plus any future label-affecting semantic policy/version), ordered by stable identity. Keep this identity distinct from geometry item fingerprints.
- The completed scene publication/snapshot key and label/layout cache key must include this label-content identity. Otherwise a current Definition rename could leave an old label visible while geometry SCID/2 remains unchanged. The existing SCID/2 geometry identity contract need not be overloaded or silently redefined.
- Application source capture must carry each current Definition's validated `DefinitionHash` with the copied canonical name and verify that the set of Definition hashes remained stable for the complete source read (via a coherent read transaction or a deterministic final re-read). The existing final Map/Initial State cursor check alone does not detect a concurrent current-Definition edit.
- Localization alternatives/language metadata are not present in the verified V1 source model. V1 uses the canonical name as authored; localization is deferred until a separate authoritative localization model is accepted.

## 4. Text correctness

- Unicode input is valid scalar text; malformed surrogate sequences are rejected or replaced by a documented U+FFFD policy at the source boundary, never silently truncated.
- Support complex shaping rather than per-character drawing: combining marks, ligatures, contextual forms, kerning, script-specific substitutions, grapheme clusters, mixed scripts and bidirectional text.
- V1 acceptance corpus must include Simplified Chinese, Latin with diacritics, Arabic mixed with Latin/digits, combining marks, punctuation, and fallback-font boundaries.
- Paragraph bidi resolution and script/language run segmentation are explicit steps; HarfBuzz shaping alone must not be assumed to implement the complete paragraph bidi algorithm.
- Font fallback must be deterministic within the supported Windows V1 environment. The chosen font files, family/style identity and versions must be explicit and reproducible. OS-dependent implicit fallback is not an acceptable basis for deterministic pixel-oracle tests.
- Font fallback may split a label into multiple shaped runs; shaping and collision measurement must use the same resolved font runs as glyph rendering.
- Missing-glyph behavior is explicit and testable; no invisible text caused by zero-advance fallback.

## 5. Coordinate and measurement contract

- Map anchors and paths remain binary64 in map coordinates until transformed by the captured `ViewportTransform`.
- Shaping produces font-space metrics. Layout converts these to logical-pixel extents using the captured zoom/font-size policy; RenderScaling is applied only by the Desktop glyph backend at the device-pixel boundary.
- Collision detection and placement are performed in logical pixels, not map units or device pixels. This makes label readability and collision semantics stable across DPI settings.
- Every candidate's final collision bounds include the full shaped run extents, offsets, bearings, configured padding and halo/stroke extents.
- Non-finite values, overflow, invalid font metrics or unrepresentable transforms fail closed for that label candidate (skip it with diagnostics), never corrupt the frame or suppress unrelated labels.

## 6. Candidate generation and placement

- Initial V1 placement is horizontal, anchor-based, with a small fixed set of deterministic alternatives (e.g. above/right/below/left as defined by style). Do not use randomized placement.
- Candidate ordering is a stable lexicographic policy: visibility tier/priority class, explicit source priority, scale suitability, then canonical stable label identity. A single opaque weighted score must not hide policy precedence.
- Collision test uses conservative axis-aligned logical-pixel bounds. Touching bounds count as collision; padding is part of the bound.
- Accepted labels are placed in deterministic order. A label is either fully accepted or rejected; no partial glyph clipping as a collision workaround.
- Label-to-label collisions are prohibited by default. Label-vs-feature collision policy is separately configurable by label class; V1 defaults to avoiding point markers and important line strokes while allowing low-priority background geometry beneath labels.
- Labels are clipped to the viewport with a documented edge margin; candidate bounds outside the allowed region are rejected or use another declared alternative.
- Repeated labels for the same source identity are deduplicated within one viewport result.
- The same immutable inputs and viewport values must yield byte-equivalent placement decisions regardless of input enumeration order.

## 7. Stability during pan/zoom

- Layout is recomputed when viewport generation, camera, zoom, viewport dimensions, RenderScaling policy, selected semantic text, style, font resolution or source context changes.
- Small pans may use prior placements as a bounded stability preference only after the deterministic fresh-layout result is computed. Prior-frame state is never authoritative and may not cause stale labels to survive invalidation.
- Hysteresis must be bounded, explicit and testable; it may not override higher-priority labels or create collisions.
- No temporal smoothing is required for V1 if deterministic stateless layout meets readability and flicker fixtures. Prefer stateless correctness over speculative complexity.

## 8. Caching and invalidation

Separate disposable caches:
- **Shaped-run cache** key includes exact text, language/script/direction, resolved font identities/versions, shaping features and shaping-engine version.
- **Viewport-layout cache** key includes source/context identity, selected label content and priorities, style version, font metrics identity, viewport dimensions, camera/zoom, and layout algorithm version.
- Glyph raster cache, if used, additionally includes device scale, glyph ID, font identity, paint/halo parameters and raster format.
- Cache entries are immutable and disposable. No cache becomes an authority or crosses project/context identity.
- Pan invalidates viewport placement, not reusable shaped runs. Font/text/style changes invalidate affected shaping/layout/raster entries. RenderScaling changes invalidate device raster output but not logical-pixel placement unless a documented pixel-snapping policy requires otherwise.

## 9. PRA-03 and PRA-05 integration

- PRA-03 G5 geometry culling remains a geometry broad phase; it must not cull labels by reusing geometry item membership.
- Label candidate extraction has its own conservative viewport query using anchor/label bounds and the same fail-open principle: uncertain candidate selection renders all eligible labels rather than silently omitting them.
- Label placement is viewport-wide before chunk-local glyph batching. A label must have one stable identity and one placement owner across chunk boundaries; neighboring chunks must not independently emit duplicate labels.
- PRA-05 consumes stable label IDs, shaped-run references and final placement ownership. It must not reshape the same unchanged text independently per chunk.
- No change to G5 geometry draw ordering is implied. Labels remain a later presentation pass.

## 10. Diagnostics and observability

Per completed layout, expose diagnostic counts/timings without changing semantic identity:
- source candidates, shaped runs, fallback runs, rejected/missing glyph counts;
- collision rejects, viewport rejects, accepted labels;
- shaping duration, layout duration, glyph submission duration;
- shaped-run and layout cache hit/miss counts;
- font resolution identity/version summary.
Diagnostics are not part of authoritative fingerprints.

## 11. Required acceptance evidence

### 11.1 Shaping correctness
- Golden shaped-run fixtures for Chinese, Latin diacritics, Arabic bidi/mixed text, combining marks, ligatures and font fallback.
- Verify glyph IDs, cluster mapping, direction, advances, offsets and final measured extents.
- Verify missing-font/missing-glyph behavior and deterministic font selection.

### 11.2 Layout correctness
- Exact deterministic result for permuted input enumeration.
- Collision fixtures: touching, one-pixel gap, overlapping bounds, priority replacement, edge margin, duplicate source identity, same-anchor alternatives.
- Dense viewport fixtures with known accepted/rejected label identities.
- Pan/zoom/resize/DPI invalidation and bounded stability tests.
- Chunk-boundary fixture proves one label is emitted once even when anchor/bounds intersect adjacent chunks.

### 11.3 Rendering correctness
- CPU pixel oracle for shaped glyph output, including mixed-script and fallback cases.
- Same logical layout at different RenderScaling values; pixel output may differ by rasterization but placement/collision decisions must remain identical.
- No regression to existing geometry pixel-equivalence tests.
- Fail-open candidate extraction and per-label invalid metric behavior.

### 11.4 Performance evidence
- Measure shaping cold/warm cost, layout cost, retained cache memory and glyph rendering for empty, sparse, dense and mixed-script viewports.
- Record representative map fixtures and counts; do not claim universal speedup.
- No per-frame reshaping for unchanged text/font inputs.
- Report cache bounds/eviction behavior; caches must be bounded and disposable.

## 12. Technology decision gate

No shaping or font package is selected by this contract. The preliminary source-based spike (`PRA-04-TEXT-SHAPING-TECHNOLOGY-SPIKE-v0.1.md`) recommends Avalonia `TextLayout` + `GlyphRun` as the first executable candidate; it is not a technology decision. A Windows pre-implementation spike must:
1. Capture exact resolved Avalonia/SkiaSharp/HarfBuzz managed and native package versions from `project.assets.json` and `dotnet list package --include-transitive`.
2. Prove Avalonia `TextLayout` can expose all required neutral glyph/run metrics and that output can be rendered in the same frame through the existing leased `SKCanvas` or a deterministic Avalonia glyph overlay.
3. Compare direct `SkiaSharp.HarfBuzz` only with an exact version set compatible with Avalonia 12.1.6; do not blindly adopt its latest major version.
4. Prove paragraph bidi, CJK, font fallback, glyph metrics and pixel output on Windows. HarfBuzz alone is not a paragraph bidi algorithm.
5. Prove Windows native asset packaging and license/redistribution for all font and native assets.
6. Record package size, runtime footprint, cold/warm shaping performance and maintenance status.

If neither path meets the full corpus, revise the design before implementation; do not fall back to `SKCanvas.DrawText` as a production substitute.

Executed spike outcome (2026-12-17): the Windows spike required above was completed outside the repository and archived (`PRA-04-P1-WINDOWS-SPIKE-RESULT-v0.1.md`, evidence in `PRA-04-P1-WINDOWS-SPIKE-EVIDENCE-v0.1/`). Items 1–6 are satisfied for the Avalonia `TextLayout` + `GlyphRun` path: exact resolved graph captured; neutral glyph/run metrics through public APIs; same-frame rendering proven for both the leased `SKCanvas` (via public `SKTextBlobBuilder`) and the `DrawGlyphRun` overlay; paragraph bidi, CJK, deterministic pinned-font fallback, CPU pixel output and exactly-once device scaling proven; native packaging, OFL licenses, size and performance recorded. Direct `SkiaSharp.HarfBuzz` was tested with an exact compatible set (`SkiaSharp.HarfBuzz 3.119.4` + `HarfBuzzSharp 8.3.1.5` patch bump) and rejected for the current baseline (extra production dependency, no paragraph bidi, no capability gain). This evidence supported the product-owner's 2026-12-17 acceptance of this contract WITH CONDITIONS. P2 design is authorized under C1–C6; production implementation remains separately gated.

## 13. Scope and authorization gate

This V0.1 document is accepted as a design contract WITH CONDITIONS C1–C6 recorded in §14 and the P2 Taskbook. Acceptance does not authorize:
- production code or test changes;
- NuGet/package/native dependency changes;
- font asset additions;
- Domain/Application projection changes;
- persistence/schema/migration changes;
- UI/editor work;
- PRA-05 implementation.

Production implementation still requires a separate explicit product-owner authorization for the relevant phase. P0 semantic source authority is resolved by §3.1; P1 is executed PASS; C4 production font selection is mandatory before P3.


## 14. Product-owner acceptance and binding conditions — 2026-12-17

The product owner accepts Contract V0.1 **ACCEPT WITH CONDITIONS** and authorizes P2 design only. The P2 contract/taskbook are the normative elaboration of the conditions; where the documents appear inconsistent, the stricter boundary applies until reviewed.

- **C1:** explicit script/language per run and exact source ranges propagated from segmentation/layout; no `IndexOf` reconstruction.
- **C2:** bounded shaped-run, viewport-layout and glyph-raster caches with explicit capacity/eviction; P6 must prove accounting and disposal.
- **C3:** one production glyph path, Option B on the leased `SKCanvas`; pixel oracle must test this path.
- **C4:** production font package decision before P3, including exact identity/version/hash/license/redistribution/coverage/size.
- **C5:** real-window compositor remains NOT-VERIFIED until P5/P7; liga toggle remains NOT-VERIFIED unless needed, then probe at P3; InvariantCulture is the Windows V1 policy; cache/disposal ownership is specified; Definition-read coherence is resolved at its authorized Application implementation phase.
- **C6:** P2 is design-only. No production/test source, package/native dependency, font asset, Domain/Application projection, persistence/schema/migration, UI/editor, PRA-05 or PR #133 merge is authorized.

P2 status was **DELIVERED / READY FOR REVIEW** at initial delivery; this is superseded by §15: **REVISED / REVIEW PENDING; NOT ACCEPTED**. P2 production implementation and P3–P7 remain **NOT AUTHORIZED**. macOS remains deferred until after V1.0.



## 15. P2 review remediation clarification — 2026-12-18

The P2 model's review-remediation addendum is the normative elaboration of C1–C3. It does not waive or change the parent acceptance conditions:

- C1 is not considered closed merely because Script/LanguageTag fields exist. Avalonia 12.1.6 has no public Script/LanguageTag TextShaperOptions inputs; Script is versioned segmentation metadata, V1 language is "und" absent an authoritative source, InvariantCulture is the actual shaping culture, and Avalonia owns paragraph bidi. Exact source ranges must be propagated from segmentation and validated against the public TextLine/TextRunBounds source-position seam; ambiguous fallback-run association fails closed. Cluster coordinate semantics are pinned to the Avalonia 12.1.6 run-relative UTF-16 model and require supplementary-plane/RTL/fallback tests.
- C2 byte budgets are logical payload caps paired with hard entry caps and bounded indexes, not a claim of total process retained-memory bounds. P6 must report managed/native overhead separately.
- C3 Option B remains the sole production glyph path. The DTO is horizontal-only and raster keys include all bitmap-affecting inputs.

P2 design status is **REVISED / REVIEW PENDING; NOT ACCEPTED** until the above is reviewed. C4 remains OPEN before P3; C5 NOT-VERIFIED carry-over and C6's design-only authority boundary remain binding. No implementation, test-source, dependency, font, UI, PRA-05 or merge authorization is added.

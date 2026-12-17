# PRA-04 P2 — Renderer-neutral Shaped-run Model and Contract V0.1

- Date: 2026-12-17
- Status: **DESIGN DRAFT — P2 DELIVERABLE / READY FOR REVIEW**
- Parent design: `PRA-04-TEXT-SHAPING-LABEL-LAYOUT-CONTRACT-v0.1.md`, accepted **WITH CONDITIONS** by product-owner decision on 2026-12-17.
- P1 evidence: `PRA-04-P1-WINDOWS-SPIKE-RESULT-v0.1.md` (P1 PASS; evidence archive remains the authority for executed measurements).
- Scope: renderer-neutral immutable shaped-run value model, source mapping, cache/lifetime contract, and test specification only.
- Explicitly not authorized: production/test source edits, package/font changes, Domain/Application projection implementation, UI, PRA-05, or merge of PR #133.

## 1. Purpose and design boundary

P2 closes the renderer-neutral value contract consumed by viewport layout and the Desktop glyph backend. It turns the P1 spike's transient Avalonia-shaped data into a stable Presentation-owned data model without allowing Avalonia, SkiaSharp, HarfBuzzSharp, native handles, streams, mutable font objects, or backend-owned layout objects to cross the Presentation boundary.

The model is presentation data, not semantic authority. It preserves the exact source text identity and source ranges needed to relate shaped glyphs back to the label candidate. It does not perform paragraph bidi, script segmentation, shaping, font fallback, collision layout, rasterization, or Domain reads.

The pipeline remains:

1. Immutable label candidate with exact source text and language policy.
2. Explicit paragraph bidi + script/language segmentation inputs.
3. Avalonia TextLayout/GlyphRun shaping on the selected Windows V1 path.
4. Copy into immutable Presentation DTOs.
5. Viewport layout measures and collides using those exact DTO metrics.
6. Desktop Option B reconstructs glyph output from the DTO on the leased `SKCanvas` using public `SKTextBlobBuilder`.
7. RenderScaling is applied exactly once at the device-pixel boundary.

Presentation remains free of Avalonia/Skia dependencies. No second production shaping engine is introduced.

## 2. Normative terminology and indexing

- **Source string**: the exact immutable .NET string carried by one label candidate. It is not normalized or rewritten by shaping.
- **UTF-16 code-unit offset**: zero-based offset into that exact source string, matching .NET string indexing and the source coordinate system exposed by the Avalonia 12.1.6 shaping seam.
- **Source range**: a half-open interval `[start, end)` in UTF-16 code units, relative to the candidate's exact source string.
- **Glyph cluster**: the shaping engine's source-cluster value copied without reinterpretation. It is not assumed to be a Unicode scalar index, grapheme index, glyph index, or UTF-8 byte offset.
- **Run source range**: the exact contiguous source interval supplied to the shaping operation that produced the run. It is captured at segmentation/layout time and propagated through the shaping adapter. It MUST NOT be reconstructed later with `IndexOf`, substring searching, glyph text reconstruction, or cluster min/max heuristics.
- **Script**: ISO 15924 four-letter script code (e.g. `Latn`, `Arab`, `Hani`, `Zyyy`).
- **Language**: canonical BCP 47 language tag (e.g. `en`, `zh-Hans`, `ar`). Unknown language is represented explicitly as `und`, not null or an inferred locale.
- **Direction**: explicit resolved run direction `LeftToRight` or `RightToLeft`. Paragraph base direction is a separate input and is not inferred from the first run.

The adapter MUST validate source-range bounds and preserve the exact original source string. If a backend cannot provide a reliable range, the adapter must obtain the range from the upstream segmentation/layout input. If it cannot, that label is rejected with a diagnostic; it must not guess.

## 3. Value model

The following is the normative conceptual model. Concrete C# syntax and namespace placement are implementation details for a separately authorized implementation phase.

### 3.1 Typeface identity

Each run carries a value-only `TypefaceIdentity`:

- stable family name and typographic family name;
- weight, style and stretch as closed, backend-neutral values;
- font content SHA-256 (lowercase hexadecimal, exactly 64 characters);
- declared font version/name-table version when available;
- deterministic resolver key identifying the pinned font asset and fallback slot.

The SHA-256 is over the exact resolved font bytes, not a file path or OS family lookup. Paths, Avalonia Typeface/GlyphTypeface, streams and platform typeface instances are forbidden in the DTO. Font identity equality includes the byte hash and resolver key; display names alone are insufficient.

### 3.2 Shaped glyph

Each `ShapedGlyph` carries:

- glyph ID as unsigned 16-bit integer (the P1 API's GlyphIndex width);
- source cluster as signed 32-bit integer, copied exactly;
- advance X/Y and offset X/Y as finite binary64 font-space values;
- any additional baseline-relative position needed by the selected backend, also finite binary64;
- no Unicode character, text substring, font object, paint, or raster handle.

Glyph array order is the shaping engine's output order and MUST be preserved. Do not sort glyphs by cluster or code point: RTL and reordered clusters make that lossy. Glyph IDs are font-specific and are meaningful only with the run's TypefaceIdentity.

### 3.3 Shaped run

Each immutable `ShapedRun` carries:

- `SourceRange` (half-open UTF-16 range);
- `ScriptCode` (ISO 15924);
- `LanguageTag` (canonical BCP 47, including explicit `und`);
- resolved `Direction` and numeric bidi level;
- `TypefaceIdentity`;
- shaping-engine identity/version and shaping-feature identity;
- font rendering em size;
- baseline origin and conservative run metrics required by layout;
- immutable ordered `ShapedGlyph[]`.

The run source range is supplied by the segmentation/layout stage, not derived from glyph clusters. Multiple runs may cover adjacent source ranges; fallback can create multiple runs over a single logical label. The contract does not require ranges to be disjoint in visual order; it requires each range to accurately identify the input span for that run. Runs are stored in the shaping result's logical source sequence with an explicit visual-order index where needed; glyph order within each run remains unchanged.

### 3.4 Shaped label result

`ShapedLabel` carries:

- stable label/source identity and exact source-content fingerprint;
- exact source UTF-16 length (not a copied mutable string when the owning candidate already retains it);
- paragraph base direction;
- explicit per-label culture policy;
- immutable ordered runs;
- aggregate conservative font-space extents and baseline/line metrics;
- a deterministic shaping-result fingerprint/version.

A label with empty text, invalid Unicode scalar sequence under the selected boundary policy, missing glyphs, invalid/non-finite metrics, or any run whose source range cannot be proven is not silently partially shaped. It returns a typed failure/diagnostic and is omitted from layout. Unrelated labels continue.

## 4. Script, language, bidi and culture responsibility

1. Paragraph bidi resolution is explicit and precedes per-run shaping. HarfBuzz shaping is not the paragraph bidi algorithm.
2. Script segmentation is explicit. Each shaping request receives one script code and one language tag; mixed-script labels produce multiple runs.
3. The P1 Avalonia TextLayout path remains the shaping engine. The adapter may use TextLayout's run segmentation as input only if it can reliably associate each run with its exact source range and explicit script/language. Otherwise an upstream segmentation step must supply those facts.
4. Script/language are first-class fields in every emitted run. They may not be inferred after shaping from glyph IDs or Unicode clusters.
5. Per-label culture is pinned to `CultureInfo.InvariantCulture` for Windows V1 deterministic shaping, matching the P1 spike. It is an explicit label-level shaping input and part of the shaped-run cache key. A future culture-sensitive policy requires a new reviewed contract version.
6. Bidi level and direction are both preserved. Direction is derived from the resolved bidi level, not guessed from script.
7. The shaping adapter must preserve source range mapping through fallback-run splitting. Duplicate substrings are a mandatory negative fixture; no `IndexOf` reconstruction is permitted.

## 5. Metrics and coordinate semantics

- Glyph advances, offsets, baseline and run extents are font-space binary64 values copied from the shaping result.
- Layout converts the aggregate conservative extents into logical pixels using the captured font-size/zoom policy.
- RenderScaling is not included in shaping metrics, run bounds, cache keys for shaping, or logical collision bounds.
- The same immutable shaped-run metrics used for collision measurement MUST be the metrics used by the selected glyph raster path. A separate measurement-only shaping/drawing path is prohibited.
- Bounds include conservative ink extents and the documented baseline/offset contribution; invalid, non-finite or unrepresentable metrics reject only the affected label with a diagnostic.
- No metric may be recomputed from UTF-16 length, code-point count, glyph count, or an unrelated font API.

## 6. Cache and lifetime contract (C2)

All caches are disposable, bounded, single-process presentation/backend resources. No cache is authoritative, persisted, global across process restarts, or shared across project/context identity.

### 6.1 Shaped-run cache

- Key: exact source text; source-content fingerprint; script; language; resolved direction/bidi level; paragraph base direction; invariant culture policy; exact font identities and fallback resolver version; em size; shaping features; shaping-engine identity/version; DTO schema version.
- Capacity: at most **4,096 entries and 16 MiB accounted payload**, whichever is reached first.
- Eviction: least-recently-used (LRU); deterministic tie-break by insertion sequence. Cache hits update recency. An entry larger than the entire byte budget is returned to the caller but not cached.
- Accounting: include all cache-owned UTF-16 source storage, run/glyph arrays and variable-length identity strings; exclude shared immutable font bytes owned by the font resolver. Use checked arithmetic; accounting overflow bypasses cache insertion.
- Lifetime: cache owns immutable DTOs only. No Avalonia TextLayout/GlyphRun or stream is retained. Eviction releases references; there is no native disposal obligation in this cache.

### 6.2 Viewport-layout cache

- Key: label-content/source identity, shaped-result fingerprint, source/context identity, priorities, style/layout algorithm versions, font metrics identity, viewport logical dimensions, camera/zoom and viewport generation policy.
- Capacity: at most **8 entries and 8 MiB accounted payload**, whichever is reached first.
- Eviction: LRU with deterministic insertion-sequence tie-break; oversized results bypass insertion.
- Accounting: include cache-owned placement records, collision bounds, stable IDs and index structures. Use checked arithmetic; overflow bypasses insertion.
- Pan/zoom/resize/source/style changes invalidate affected layout entries. Pan never invalidates shaped runs. RenderScaling does not change logical placement; it invalidates only device raster output.

### 6.3 Glyph-raster cache

- Owner: Desktop glyph backend only; never Presentation.
- Key: exact TypefaceIdentity/font hash, glyph ID, device scale, raster format, paint/halo/stroke parameters and rasterizer/backend version.
- Capacity: at most **8,192 entries and 32 MiB bitmap payload**, whichever is reached first.
- Eviction: LRU with deterministic insertion-sequence tie-break. Oversized glyphs bypass insertion.
- Accounting: exact bitmap byte length plus bounded per-entry metadata allowance of 128 bytes; checked arithmetic; overflow bypasses insertion.
- Eviction/disposal releases every owned bitmap/native resource exactly once. Backend shutdown drains the cache and disposes all remaining resources.
- A raster cache miss must render through the same production Option B path; it must not fall back to Option A or per-character DrawText.

### 6.4 Cache isolation and failure

- Cache keys include the schema/algorithm versions required to prevent stale interpretation.
- No unbounded secondary dictionaries, unbounded negative caches or retained references outside the stated capacities.
- Cache operations are synchronous and confined to the owning presentation/backend execution context; no worker pool or generalized concurrency framework is introduced. Existing UI/render lifecycle rules still require safe disposal.
- If cache admission/accounting fails, bypass caching and continue with the freshly computed immutable result; correctness must not depend on a cache hit.
- P6 must prove capacity ceilings, LRU ordering, oversized-entry bypass, accounting overflow behavior, invalidation, disposal and retained-memory bounds.

## 7. Glyph rasterization path (C3)

**Selected production path for the design: Option B.**

- Avalonia TextLayout/GlyphRun → renderer-neutral immutable shaped DTO → public SkiaSharp `SKTextBlobBuilder` → `SKTextBlob` → leased `SKCanvas`.
- Rebuild text blobs from DTOs; do not retain Avalonia GlyphRun or internal Avalonia text-blob objects in Presentation or in long-lived cache entries.
- Use the same resolved TypefaceIdentity/font bytes and the same glyph positions/advances used for measurement.
- The leased canvas is the only production glyph target in the current map renderer. The Option A DrawGlyphRun overlay remains spike evidence only and is not a second production path.
- RenderScaling is applied exactly once at the Desktop device boundary. Layout/collision decisions remain identical across RenderScaling 1.0, 1.25, 1.5 and 2.0.
- CPU pixel-oracle fixtures must target this exact Option B path. Measurement-vs-raster alignment and mixed-script/fallback output are mandatory.
- This decision does not select a new package: the P1 baseline's public SkiaSharp APIs are used; direct SkiaSharp.HarfBuzz remains rejected for this baseline.

## 8. Deterministic source mapping and ordering

- Every run has an exact source range supplied at segmentation time.
- Every glyph cluster is preserved verbatim in the shaping engine's documented source coordinate system; adapter metadata records that coordinate system/version.
- The adapter preserves both logical source order and the shaping engine's within-run visual glyph order. A separate visual-order index is explicit; no sorting by cluster.
- Duplicate text segments, repeated labels, combining marks, ligatures, RTL visual reordering, and fallback splitting must all preserve the source mapping.
- Mapping failures are typed and fail closed for that label.
- A shaped label's deterministic fingerprint canonically encodes source fingerprint, run source ranges, script/language/direction/bidi level, typeface hash/version, shaping features/engine version, metrics and ordered glyph tuples. No timestamps, object hash codes, runtime-specific type names or unordered dictionary enumeration.

## 9. Required P2 model/test specification

The following tests are required for a future separately authorized implementation. This P2 package does not create test source.

### 9.1 DTO purity and immutability

- Recursively inspect the full reachable object graph: no Avalonia, SkiaSharp, HarfBuzzSharp, UI, database, stream, native handle, mutable collection or delegate.
- Verify defensive copying/immutable arrays and no mutation through exposed interfaces.
- Verify stable canonical serialization/fingerprint across process runs.

### 9.2 Source-range and shaping corpus

- All nine P1 corpus fixtures remain: ZH-01/02, LA-01/02, AR-01, MIX-01, CM-01, PU-01, FB-01.
- Add repeated-substring and duplicate-run fixtures proving exact range propagation without IndexOf.
- Add mixed-script run segmentation with explicit Latn/Arab/Hani and explicit language tags; unknown values use Zyyy/und only when genuinely unresolved.
- Assert glyph IDs, clusters, advances, offsets, bidi level/direction, source ranges, script/language, font SHA-256, culture policy and aggregate extents.
- Verify ligature feature toggle only if a later product requirement depends on explicit control; P1's liga toggle remains NOT-VERIFIED until executed.

### 9.3 Cache correctness

- Exact capacity boundaries, byte-budget boundaries, LRU promotion/eviction order, insertion-sequence tie-break, oversized bypass, checked-accounting overflow, cache-key separation and version invalidation.
- Prove pan retains shaped-run cache entries but invalidates viewport layout; text/font/script/language/culture/features invalidate shaping; RenderScaling invalidates raster only.
- Prove cache disposal releases all owned resources exactly once; no retained DTO/backend object beyond capacity.
- P6 performance evidence reports hit/miss, bytes, eviction counts, cold/warm timings and representative dense-view measurements. No universal speedup claim.

### 9.4 Glyph backend and pixel oracle

- CPU full-surface pixel oracle through Option B on the leased canvas.
- CJK, Latin diacritics, Arabic RTL, mixed Arabic/Latin/digits, combining marks, punctuation and pinned fallback boundary.
- Assert layout/collision output is byte-equivalent across RenderScaling values; pixel output may vary by device raster scale.
- Assert no double scaling, no missing glyph invisibility and no fallback to Option A/DrawText.
- Real-window compositor remains NOT-VERIFIED and must be closed at P5/P7; do not claim CPU pixel tests prove compositor behavior.

## 10. Open conditions carried from design acceptance

| Condition | P2 disposition | Closure stage |
|---|---|---|
| C1 — script/language and exact source ranges | Normative model in §§2–4, 8; implementation must propagate ranges from segmentation input | P2 review |
| C2 — explicit cache bounds/eviction | Three bounded caches specified in §6; capacity values are proposed contract limits, P6 must prove them | P2 review + P6 evidence |
| C3 — one glyph path | Option B selected in §7; pixel oracle must use it | P2 review |
| C4 — production font package | Deliberately unresolved; select full/subset/tiered/alternative with hash/version/license/redistribution/size before P3 | Before P3 |
| C5 — NOT-VERIFIED and policy carry-over | Real compositor P5/P7; liga toggle only if required at P3; invariant per-label culture fixed in §4; disposal/cache ownership fixed in §6; Definition-read coherence remains an Application implementation decision | P3/P5/P7 or authorized Application implementation |
| C6 — authority boundary | This is a design artifact only; no production/test/package/font/Domain/UI/PRA-05 authorization | Always enforced |

## 11. Stop conditions

Stop and revise the design before implementation if:
- the public Avalonia API cannot provide reliable source ranges, explicit script/language or required glyph metrics without reflection/internal APIs;
- the DTO requires backend types or mutable/native resources;
- Option B cannot reconstruct pixel-equivalent glyph output from the neutral DTO;
- the three caches cannot enforce their byte/entry caps without correctness depending on eviction;
- a required corpus case depends on OS implicit font fallback;
- the proposed font set cannot satisfy licensing/redistribution and coverage constraints.

No production implementation may begin solely because this P2 document exists. P2 must pass its own review, C4 must be resolved before P3, and each later implementation phase remains separately gated.

## 12. Decision summary

- Renderer-neutral DTO: **specified**.
- Script/language and exact source range: **specified; no IndexOf inference**.
- Culture: **InvariantCulture for Windows V1**.
- Glyph backend: **Option B**.
- Cache bounds: **4,096/16 MiB shaped; 8/8 MiB layout; 8,192/32 MiB raster**, LRU and oversized bypass.
- Production font set: **OPEN — decision required before P3**.
- Real compositor / liga toggle / macOS rendering: **NOT-VERIFIED**, preserved.
- Production implementation and test-source changes: **NOT AUTHORIZED**.

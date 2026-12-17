# PRA-04 — Text Shaping and Viewport-wide Label Layout Implementation Boundary V0.1

- Date: 2026-12-17
- Status: **PREPARATION ONLY — IMPLEMENTATION NOT AUTHORIZED; P1 WINDOWS SPIKE EXECUTED PASS (2026-12-17), DESIGN ACCEPTANCE PENDING**
- Design input: `PRA-04-TEXT-SHAPING-LABEL-LAYOUT-CONTRACT-v0.1.md`
- Source audit: `PRA-04-TEXT-SHAPING-SOURCE-AUDIT-v0.1.md`

## 1. Work package decomposition

The implementation is intentionally gated and serial. The following phases are proposed, not started.

| Phase | Work | Exit gate |
|---|---|---|
| P0 | **RESOLVED** — use current `ObjectDefinitionRecord.canonical_name` via `ReadObjectDefinition`; Application projection currently omits it | Source authority verified; separate label fingerprint + Definition-read coherence required; missing/blank optional name omits label; localization deferred |
| P1 | **EXECUTED PASS (2026-12-17)** — Windows spike report `PRA-04-P1-WINDOWS-SPIKE-RESULT-v0.1.md` + evidence archive `PRA-04-P1-WINDOWS-SPIKE-EVIDENCE-v0.1/`; Candidate A validated, Candidate B rejected for the current baseline | Exit gate met with executed evidence: exact restore graph, public neutral glyph metrics, same-frame SKCanvas + DrawGlyphRun rendering, CJK/bidi/fallback corpus, OFL license inventory, CPU pixel/scaling proof, performance recorded; design acceptance still pending |
| P2 | Renderer-neutral label model and shaped-run contracts | Presentation tests; no UI/backend dependency |
| P3 | Shaping engine adapter and font resolver | Golden shaped-run corpus passes |
| P4 | Viewport-wide candidate generation and collision layout | Deterministic permutation, collision and viewport fixtures pass |
| P5 | Desktop glyph backend integration | CPU pixel oracle; DPI/layout invariance |
| P6 | Caching, diagnostics and performance | Bounded cache and representative measurements |
| P7 | Integration and acceptance | Exact-head Windows Debug/Release CI; existing geometry pixel suite remains green |

## 2. Semantic source gate (P0)

**P0 result: RESOLVED.** The authoritative V1 label text is the current Object Definition's `canonical_name`, read through `ICoreDomainDatabase.ReadObjectDefinition(projectId, objectIdentityId)`. The descriptor registry declares this field for all ten base Object Types (required except optional for `terrain_region` and `road`); Building/Cave aggregate schemas also define root `canonical_name`.

The current Application projection does not yet read/copy the current Definition into `MapSceneProjectionMemberSnapshot`; that is the implementation gap to address after authorization. It must carry the validated Definition hash and verify a coherent set of Definition reads before publishing the source snapshot. `ObjectTypeRecord.DisplayName` is a type-category label, not an individual Object name. Missing Definition or missing/blank optional name yields no label plus a diagnostic. V1 localization is deferred because no authoritative localized-name model was found.

The field is from current shared/current Definition state, not historical/time-zero state. Existing SCID/2 and geometry `SceneContentFingerprint` do not include current Definition, so PRA-04 must add a separate deterministic label-source/content fingerprint (stable Object identity + exact canonical text + label-affecting policy/version) and include it in scene/label publication identity and layout cache keys. A Definition edit must refresh the semantic source snapshot and invalidate dependent label layout. Do not silently redefine SCID/2, add a duplicate display-name store or add a Domain schema/migration. Do not synthesize labels from GUIDs, coordinates or TypeKey.

## 3. Technology spike gate (P1)

Preliminary source-based findings are recorded in `PRA-04-TEXT-SHAPING-TECHNOLOGY-SPIKE-v0.1.md`. Avalonia `TextLayout` + `GlyphRun` is the preferred first executable candidate because the current Avalonia Skia backend already renders glyph runs through Skia. This is not accepted as a technology decision.

The Windows executable spike must include:
- exact package graph from restore output (`project.assets.json`, `dotnet list package --include-transitive`) and resolved SkiaSharp/Avalonia/HarfBuzz/native versions;
- proof that Avalonia exposes the required neutral glyph/run metrics and can render in the same frame through the existing leased `SKCanvas` or a deterministic overlay;
- shaping engine and paragraph bidi algorithm;
- deterministic font fallback resolver and pinned font asset list;
- CJK/Latin/Arabic mixed-direction/combining/ligature golden output;
- glyph IDs, clusters, advances, offsets, direction, font identity and CPU pixel captures;
- Windows packaging/native loading evidence;
- font and package license notices, total payload size;
- cold/warm shaping and dense viewport benchmark.

Direct `SkiaSharp.HarfBuzz` is a fallback candidate only after proving a version set compatible with Avalonia 12.1.6. Do not add the current latest 4.x package by assumption. No package/font production dependency is admitted until the executable spike passes and the design is reviewed.

**Executed result (2026-12-17):** the Windows executable spike above was run to completion outside the repository (report: `PRA-04-P1-WINDOWS-SPIKE-RESULT-v0.1.md`, evidence: `PRA-04-P1-WINDOWS-SPIKE-EVIDENCE-v0.1/`). Avalonia TextLayout/GlyphRun satisfied every required proof through public APIs; deterministic pinned-font fallback, same-frame leased-`SKCanvas` and `DrawGlyphRun` rendering, exactly-once device scaling, deterministic CPU pixels and packaging/licensing were demonstrated with archived artifacts. Direct SkiaSharp.HarfBuzz resolved with an exact compatible set (`SkiaSharp.HarfBuzz 3.119.4` + `HarfBuzzSharp 8.3.1.5` patch bump) and produced glyph-identical shaping, but is rejected for the current baseline (extra production dependency, no paragraph bidi, no capability gain). The report's §12 NOT-VERIFIED items remain open records and carry into any P2+ design acceptance.

## 4. Production change boundaries (after separate authorization)

Expected ownership:
- `WorldView.Presentation`: immutable label candidates, shaped-run value contracts, deterministic layout and cache-key identities; no Avalonia/Skia/database references.
- `WorldView.Application`: only if the approved semantic label source must be added to the existing projection read contract; no business authority moved into Presentation.
- `WorldView.Desktop`: shaping/font backend adapter if backend-specific, glyph rendering to SKCanvas, device-scale rasterization.
- Tests: Presentation pure deterministic tests; Desktop shaped glyph/pixel oracle tests; Application source-contract tests only if P0 requires a read-contract addition.

Not in scope:
- Domain schema/persistence/migrations, label editing UI, map decorations, curved labels, GPU-specific rendering, chunk/LOD implementation, macOS release validation.

## 5. Acceptance and integration rules

- All phases are serial; do not start P2 before P0/P1 pass.
- Each phase reports exact source/test HEAD, changed-file inventory, Debug/Release results, dependency inventory and unresolved findings.
- Existing geometry rendering pixel-equivalence tests must remain green.
- Final acceptance requires Windows Debug and Release full-solution tests plus exact PR-head CI.
- No merge without explicit product-owner authorization. Single-maintainer self-review must be recorded honestly and must not be represented as independent review.

## 6. Current gate

P0 semantic source authority: **RESOLVED** — `canonical_name` from current Object Definition; Application projection extension remains an authorized implementation task only after the remaining gates.
P1 shaping/font technology proof: **EXECUTED PASS (2026-12-17)** — Windows spike completed outside the repository and archived (`PRA-04-P1-WINDOWS-SPIKE-RESULT-v0.1.md` + `PRA-04-P1-WINDOWS-SPIKE-EVIDENCE-v0.1/`); Candidate A validated, Candidate B rejected for the current baseline; technology choice and contract still require design acceptance.
Implementation: **NOT AUTHORIZED / NOT STARTED**.

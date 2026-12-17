# PRA-04 — Text Shaping and Viewport-wide Label Layout Implementation Boundary V0.1

- Date: 2026-12-17
- Status: **PREPARATION ONLY — IMPLEMENTATION NOT AUTHORIZED**
- Design input: `PRA-04-TEXT-SHAPING-LABEL-LAYOUT-CONTRACT-v0.1.md`
- Source audit: `PRA-04-TEXT-SHAPING-SOURCE-AUDIT-v0.1.md`

## 1. Work package decomposition

The implementation is intentionally gated and serial. The following phases are proposed, not started.

| Phase | Work | Exit gate |
|---|---|---|
| P0 | Resolve semantic label source authority and data availability | Explicit source contract and no fabricated text |
| P1 | Text technology spike | Complete Unicode/bidi/CJK/fallback proof; exact package/native/font license inventory |
| P2 | Renderer-neutral label model and shaped-run contracts | Presentation tests; no UI/backend dependency |
| P3 | Shaping engine adapter and font resolver | Golden shaped-run corpus passes |
| P4 | Viewport-wide candidate generation and collision layout | Deterministic permutation, collision and viewport fixtures pass |
| P5 | Desktop glyph backend integration | CPU pixel oracle; DPI/layout invariance |
| P6 | Caching, diagnostics and performance | Bounded cache and representative measurements |
| P7 | Integration and acceptance | Exact-head Windows Debug/Release CI; existing geometry pixel suite remains green |

## 2. Semantic source gate (P0)

Current M1 projection source contains object identity/type/schema and geometry asset descriptors but no display name or localized label data. Before implementing the candidate generator, choose one authoritative source:
- extend the Application projection read contract to include existing authoritative display-name/localization data, if such data already exists; or
- explicitly defer labels for object types whose semantic text is not yet modeled.

Do not add a duplicate display-name store to Presentation. Do not synthesize labels from GUIDs, coordinates or TypeKey. Do not modify Domain schema in PRA-04 without a separately reviewed product/domain decision.

## 3. Technology spike gate (P1)

Spike output must include:
- exact package graph and resolved SkiaSharp/Avalonia versions;
- shaping engine and paragraph bidi algorithm;
- font fallback resolver and pinned font asset list;
- CJK/Latin/Arabic/combining/ligature golden output;
- glyph metrics and CPU pixel captures;
- Windows packaging/native loading evidence;
- font and package license notices, total payload size;
- benchmark of cold/warm shaping and a dense viewport.

No package/font production dependency is admitted until this report is reviewed.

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

P0 semantic source authority: **OPEN**.
P1 shaping/font technology proof: **OPEN**.
Implementation: **NOT AUTHORIZED / NOT STARTED**.

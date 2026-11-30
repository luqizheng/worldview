# DESIGN-THEME — Independent Map Theme System Contract V0.1

- Version: 0.1 (r1, 2026-12-01 — initial design)
- Date: 2026-12-01
- Status: **SUPERSEDED by [DESIGN-THEME-contract-v0.2.md](DESIGN-THEME-contract-v0.2.md) (2026-12-01, first independent design review R1-01 … R1-08); retained for traceability only.** Original status: READY FOR INDEPENDENT DESIGN REVIEW — design only; no Theme System code, no renderer change, no schema change is authorized by this document
- Work package: DESIGN-THEME-01 (design baseline statement: "World View 独立地图主题系统设计基线")
- Baseline: design branch `design/theme-system-contract`, forked from `design/extent-scene-contracts` @ `d969854` (DESIGN-EXTENT r8 + DESIGN-SCENE r8 + R1 review report). master is `be78741` (PR #58 merged at `20d6c81`). All §2 code facts were verified at this working tree.
- Depends on: PRA-01 Presentation Context & Immutable Scene Snapshot Contract V0.1 (implemented); PRA-01 M1 Implementation Profile V1 (approved); DESIGN-SCENE contract V0.1 r8 (**READY FOR INDEPENDENT DESIGN REVIEW — proposed, not implemented**; implementation belongs to WP-40-B1); DESIGN-EXTENT contract V0.1 r8 (READY FOR INDEPENDENT DESIGN REVIEW); Production Renderer Architecture V0.2; Renderer Contract & Scene Model V0.1; Spatial Chunk & LOD Contract V0.1 (merged PR #41); ME-01-05 Map Object, Geometry & Representation Model V0.1; ME-05-05 Geometry & Field Asset Package and Publication Contract V0.3; ARCH-01 decisions accepted v1.0; ADR-003/ADR-004.
- Companion contracts: [DESIGN-SCENE-contract-v0.1.md](DESIGN-SCENE-contract-v0.1.md) (SceneStyle, StyleToken, SceneContentIdentity), [DESIGN-EXTENT-contract-v0.1.md](DESIGN-EXTENT-contract-v0.1.md) (Map Extent — deliberately untouched by this contract)
- Scope: Presentation-layer theme subsystem (catalog, definition schema, resolver, identity, per-Map selection). V1 output capability is bounded by the DESIGN-SCENE SceneStyle contract; symbol/typography rendering belongs to later Scene schema extensions and PRA-04/PRA-08.
- Implementation: **none in this package.** Implementation is proposed as a dedicated work package after WP-40-B1 lands the DESIGN-SCENE content projection (§25); the exact placement is a roadmap decision (§24 O-3).

## 1. Problem statement

The presentation layer has exactly one style authority today: the M1 built-in neutral baseline. `PresentationTokens.BuiltinNeutralStyle/v1` names it in the context, and the Desktop renderer maps the background token `builtin-neutral-background/v1` to one hardcoded `SKColor`. There is no theme catalog, no theme definition format, no semantic mapping from map objects to presentation semantics, and no per-Map style selection.

The product requires that the same Domain data can be presented under different visual themes (Natural Geography, Fantasy Cartography, Neutral) without changing world data, geometry, or history. The DESIGN-THEME-01 design baseline fixes the product decisions (§2 of the baseline): themes are per-Map, switch immediately, touch presentation only, and V1 ships exactly three built-in themes through one shared pipeline.

This contract defines the architecture for that capability at the Presentation contract level: where themes live, what a theme definition is, how map content is semantically matched to theme rules, how theme identity integrates with the existing context/fingerprint machinery, where the per-Map selection is persisted, and what V1 explicitly does not do.

## 2. Existing code facts (verified at `design/extent-scene-contracts` @ `d969854`)

1. `WorldView/src/WorldView.Presentation/Identity/PresentationContext.cs:15` — `PresentationContext` is a `sealed class` with ten get-only identity fields (MapId, BranchId, RootHistoryId, HistoricalTime, WorldStateRevision, Projection, StyleToken, FontToken, ViewportGeneration, SceneAssemblerVersion), a derived `ContextFingerprint`, and `WorkspaceSemanticIdentity` (MapId + BranchId + RootHistoryId + HistoricalTime).
2. `WorldView/src/WorldView.Presentation/Identity/PresentationContextCanonicalizer.cs:99-100` — the canonicalizer (schema 1, binary ordered encoding, not JSON) writes `StyleToken` and `FontToken` as length-prefixed UTF-8 strings into the ContextFingerprint stream. `WorldView/src/WorldView.Presentation/Identity/ContextFingerprint.cs:25-26` computes SHA-256. The pinned context vector `8d59a564…` is locked by `WorldView/tests/WorldView.Presentation.Tests/Identity/ContextFingerprintTests.cs:40-46`.
3. `WorldView/src/WorldView.Presentation/Identity/PresentationTokens.cs:16,20` — `BuiltinNeutralStyle = "BuiltinNeutralStyle/v1"`, `BuiltinFontBaseline = "BuiltinFontBaseline/v1"`. `PresentationContextFactory.FromValidatedWorkspace` (Identity/PresentationContextFactory.cs:57-61) fixes both tokens, `NotEvaluated`, `NotConfigured` and assembler version `BlankScene = 1` for M1.
4. `WorldView/src/WorldView.Presentation/Scene/SceneItems.cs:51,59` — the only scene item is `BlankBackgroundItem` with `ItemId = "scene.item.background.neutral.v1"` and token `NeutralBackgroundTokens.BuiltinNeutralV1 = "builtin-neutral-background/v1"`. **No `SceneStyle`, no content items, no symbol, no typography types exist** (full-source search; `SceneStyle` is a DESIGN-SCENE §5.2 proposal).
5. `WorldView/src/WorldView.Desktop/Rendering/MapSceneRenderer.cs:161-175` — the renderer resolves the background from the token by exact `StringComparison.Ordinal` comparison and returns the hardcoded `PublishedNeutralBackground = SKColor(0xE8, 0xE9, 0xEB)`; the null-snapshot empty state uses `SKColor(0x20, 0x22, 0x26)`. Both `ResolveBackground` branches currently return the same color — the token is an existence check, not a style discriminant. All other color in the Desktop is demo-fixture `SKPaint` literals (`ViewportDemoScene`).
6. `WorldView/src/WorldView.Desktop/Rendering/MapViewportBinding.cs:525-531` — the R1-P2-02 contract comment: viewport generation advances do not invalidate the published snapshot and never issue scene requests; future viewport-dependent content must add an explicit dependency-based refresh path.
7. Publication machinery: per-viewport `SceneSnapshotPublisher` (monotonic versions, `Interlocked.Exchange` atomic publication, `Volatile.Read` readers, semantic-context switch clears atomically, dispose rejects publication — `WorldView/src/WorldView.Presentation/Publication/SceneSnapshotPublisher.cs:46,120-138,146-169,243-249`) and `PresentationRequestCoordinator` (latest-request-wins, fingerprint-exact assembly — `Assembly/SceneAssembler.cs:53-91`).
8. `MapRecord` (`WorldView/src/WorldView.Domain/Maps/MapRecords.cs:7-31`) carries MapId, ProjectId, MapSpaceId, SpatialReferenceId (nullable one-time binding), MapName, LifecycleStatus, timestamps. **No extent, and no presentation/theme column exists anywhere in Core Domain** (`core_map` DDL in `WorldView/src/WorldView.Infrastructure/Persistence/CoreDomainInitialSql.cs:28-39` plus migration `20261122140144_MapSpatialReferenceOwnership`). The built-in default LocalCartesian Spatial Reference is created atomically with the Map (`MapRules.CreateMap` → `SpatialReferenceRules.CreateDefaultLocalCartesian`, Domain/Maps/MapCreation.cs:89,106).
9. Asset foundation: `core_asset` content-addressed storage (SHA-256, `AssetByteDigest`, `IAssetStore`/`FileAssetStore`), typed links `core_object_definition_asset` and `core_map_initial_state_revision_asset` (geometry-role CHECK `location|centerline|extent`). No symbol/icon resource types exist; no image assets exist.
10. V1 built-in Object Type registry: twelve adopted type keys — `landmass`, `mountain_range`, `mountain_peak`, `river`, `lake`, `terrain_region`, `settlement`, `road`, `political_region`, `point_of_interest` (P2-09-21 V0.1 seed catalog) plus `building`, `cave_system` (CD-02-E adoption). Geometry families are closed: `point`, `line_string`, `polygon`, `multi_*`, `curve` (DESIGN-EXTENT §2 fact 13).
11. The Application owns no tables in the project database today. The only Application-owned persisted JSON is the schema-free application `SettingsDocument` (`WorldView/src/WorldView.Application/Settings/SettingsDocument.cs`) — global application settings (recent projects, UI settings), not per-Map presentation state. It contains no theme semantics (the only "theme" matches in the repository are arbitrary test fixtures for that schema-free store).
12. No `MapPresentationConfiguration`, no `ThemeCatalog`, no `SceneContentIdentity`, and no theme code of any kind exists (full-source search at this baseline). `SceneContentIdentity` (SCID/1) and the typed revision identity are DESIGN-SCENE r8 proposals, not code.

## 3. Dependency contracts

| Contract | What it fixes for themes |
|---|---|
| PRA-01 §2.1/§3.1 | The context carries the effective style configuration identity; every subsystem output is stamped with one ContextFingerprint; **no silent relabelling** (§3.2). |
| PRA-01 §6/§7 | Atomic latest-request-wins publication; a superseded or mismatched candidate never publishes; last-known-good snapshot is retained during preparation. |
| PRA-01 §7.4 / M1 Profile §6.4 | On a semantic context switch the whole snapshot is cleared/replaced atomically; old and new scene components are never mixed. |
| M1 Profile §3.4 | Style/font identities are explicit, named, schema-versioned presentation tokens — never Domain revisions, never fabricated. Token versions increment when output-affecting behavior changes. |
| M1 Profile §3.2 rule 5 | Scene content that requires evaluated World State must not be emitted while `NotEvaluated` — themed content is content, so it inherits every content-path rule. |
| DESIGN-SCENE r8 §5.2/§5.7 | `SceneStyle` (fill / stroke / strokeWidth / markerRadius, map-space units), per-item values, no style registry in V1; the projection assigns styles; "colors are presentation decisions, not world facts". |
| DESIGN-SCENE r8 §5.6 | `SceneContentFingerprint` covers the style block — any style change that affects rendering changes the item fingerprint. Background body = length-prefixed UTF-8 token, **no style block** (§13 of this contract builds on that). |
| DESIGN-SCENE r8 §6.2/§8 | `SceneContentIdentity` (SCID/1) includes `StyleToken`/`FontToken` and **excludes** `ViewportGeneration`; rebuild triggers are exactly the identity inputs; pan/zoom/resize/DPI never rebuild. |
| DESIGN-SCENE r8 §6.1 | Content assembly requires the blank-scene result (background) and the content projection result, both stamped with the same ContextFingerprint — a theme change re-stamps and re-requests both. |
| DESIGN-EXTENT r8 | Map Extent is Domain-owned, per-revision, declared/undeclared. Scene bounds are content-derived and never Map Extent (§4.3). Themes read no extent and write no extent. |
| PRA v0.2 §0/§3.1/§11.3/§13 | "Style / Symbol Resolution" is a presentation preparation stage; `StyleRevision` = "effective style/theme/symbol configuration"; resource caches must key on style revision; caches are derived and disposable. |
| Renderer Contract V0.1 §4.2 | Presentation-only items carry an explicit presentation-only provenance category; render item IDs are not Domain IDs. |
| Spatial Chunk & LOD V0.1 §7 | Four conceptual levels (LOD-0 World / LOD-1 Region / LOD-2 Settlement / LOD-3 Local Detail); interiors are separate Building-local scenes, not LOD-4; LOD may change "symbol choice and size policy" but never formal identity. The LOD selection algorithm is **not** a theme concern (§16 here). |
| ME-01-05 §10/§11 | Presentation is a view, not a world fact; Presentation Profiles (Natural Geography, Fantasy Cartography) configure rendering and visibility and own no formal geometry; style rules map typed items to visual properties without rewriting attributes. This contract is the formal Presentation-layer realization of those profile concepts. |
| ME-05-05 §2 | Core Asset Store owns immutable content-addressed bytes; typed owner links only. Theme resources must not duplicate this storage responsibility (§10 here). |
| ARCH-01 decision 4 | Layer/group/visibility state is Workspace-local presentation state, not Core Domain data — the same principle this contract applies to theme selection. |
| ADR-003/ADR-004 | Command-driven playback and the Domain undo/redo stack are untouched by theme switching: a theme switch produces no Domain Command and no stack entry. |

## 4. Design principles

1. **Theme is presentation, never domain.** Theme switching never creates a Domain Command, never enters the Domain undo/redo stack, never modifies objects, geometry, revisions or history. The theme is a resolution input to the projection, nothing more.
2. **Declarations, not programs.** Theme definitions are immutable, validated, declarative data (versioned JSON). No scripts, no dynamic code, no user-supplied programs — anywhere in the pipeline.
3. **One resolution path.** All themes — built-in and future user themes — resolve through the same catalog → definition → resolver pipeline. No theme has its own drawing path, and the Neutral theme is a first-class theme, not a renderer-internal fallback style.
4. **Deterministic resolution.** Same definition + same inputs ⇒ same resolved style, byte-for-byte, on Windows and macOS, in Debug and Release, independent of thread, culture, enumeration order, wall clock and randomness.
5. **Identity flows through the existing machinery.** Theme identity enters the scene exactly once — as the context `StyleToken` (and, in V1, the derived background token). No second identity system, no parallel fingerprint, no relabelling.
6. **Fail-closed defaults.** Invalid definitions never enter the selectable list; unresolvable selections fall back to the neutral baseline with a diagnostic; unknown semantics resolve through a defined default rule with a diagnostic; nothing is silently invented.
7. **Output bounded by Scene capability.** V1 resolves only what DESIGN-SCENE `SceneStyle` can express. Theme abilities that exceed the scene schema (symbols, label typography, scale-conditioned styles) are declared and validated but produce no V1 scene output; their activation is a versioned extension, never a silent one.
8. **No duplicate authorities.** No second asset store, no second map identity, no second domain data copy, no second layout/LOD/typography engine. Theme System owns only: theme definitions, their catalog, the resolver, and the per-Map selection.

## 5. Architecture

### 5.1 Placement

Theme System is a Presentation subsystem sitting between Domain projection inputs and Scene assembly:

```text
Domain State (active Initial State revision, Application read path)
        │
        ▼
Content Projection (DESIGN-SCENE §6.2, scene.content subsystem)
        │  for each (Object, Geometry Component):
        │    Presentation Semantic Mapping  ──► semantic id + geometry kind
        │    Theme Resolver                 ──► resolved style (SceneStyle fields)
        ▼
SceneItems (immutable, style-bearing, fingerprinted)
        │
        ▼
Scene Assembly ──► Immutable Scene Snapshot ──► Renderer Backend
        ▲
Theme Catalog / Theme Definition / Theme Resource Catalog / Theme Identity
        ▲
Map Theme Selection (Application-owned persistence, §14)
```

New code lives in the **`WorldView.Presentation`** assembly (proposed namespace `WorldView.Presentation.Themes`). Dependency directions are unchanged and remain acyclic:

- `Theme` types reference only Presentation identity/scene types and BCL primitives. **No Avalonia, no SkiaSharp, no database, no file I/O, no ViewModel** (PRA-01 §1.2 discipline; acceptance THM-018).
- Definition bytes enter Presentation through a narrow port (`IThemeDefinitionSource` — supplies raw UTF-8 bytes for a definition identifier); the assembly-resource/file implementation is owned by Infrastructure/Desktop in the composition root. The resolver and validator never touch streams themselves.
- Application owns selection persistence (§14) and **must not reference Presentation** (the strict `Domain ← Application ← Presentation` chain, DESIGN-SCENE §15.4); it validates only the token format (§12.4), never theme semantics.

### 5.2 Components

| Component | Responsibility | Explicitly not responsible |
|---|---|---|
| **Theme Catalog** | Registers available themes; loads and validates definitions through `IThemeDefinitionSource`; exposes immutable `ThemeDefinition` values and selection metadata (id, display name, version); distinguishes built-in from future user themes; fail-closed exclusion of invalid definitions | Rendering; per-item resolution; persistence of selections |
| **Theme Definition** | Immutable validated declaration of a theme's complete visual rules (§7): identity, palette, background, feature rules, geometry styles, symbol/typography/scale-profile declarations, resource references | Anything procedural; holding backend resource objects |
| **Semantic Mapper** | Maps (Domain object type key, geometry family) → `PresentationSemantic` + geometry kind (§6); pure, versioned vocabulary | Inventing semantics for unknown types (falls to default + diagnostic) |
| **Theme Resolver** | Pure function: definition + semantic + geometry kind + scale context (+ approved attributes in future) → resolved style + diagnostics + resolution fingerprint (§11) | I/O, catalog lookup at resolution time, mutation, renderer access |
| **Theme Resource Catalog** | Validates logical resource references declared by a theme; resolves references to resource descriptors (§10) | Owning Skia/GPU/Avalonia objects; duplicating the Core Asset Store |
| **Theme Identity** | Derives the effective theme identity and the `StyleToken` string (§12); pure | Persisting anything |
| **Map Theme Selection** | Per-Map persisted selection (§14); Application-owned use cases | Theme semantics; Domain writes |

### 5.3 Relation to the PRA pipeline stage "Style / Symbol Resolution"

PRA v0.2 §0 draws Style/Symbol Resolution as a preparation stage beside projection and label layout. In V1 the theme resolution is **invoked inside the content projection** (one `scene.content` result, per DESIGN-SCENE §6.1) rather than emitted as a separate subsystem result: DESIGN-SCENE's assembly contract consumes style-bearing items and defines no style-table input, and introducing one now would enlarge a contract that is itself still under review. PRA-01 §3.3 lists `StyleResolutionResult` as an example subsystem result; if a later package needs style resolution as an independent subsystem (e.g. for PRA-04 label styling), it must follow the PRA-01 result envelope and amend the assembly contract through that package's own review. This is a recorded sequencing decision, not an architectural exemption.

## 6. Presentation Semantic Mapping

### 6.1 Definition

A **Presentation Semantic** is a stable string `<category>.<name>` that names *what a map feature means for presentation*, decoupled from Domain class names, table names, ORM types and registry internals. The mapping from Domain facts to semantics is owned by the **Semantic Mapper**, a pure function pinned by a versioned vocabulary catalog:

- Semantic Catalog Version: `theme-semantic-catalog/1`.
- Input: the Domain object type key (the registry `type_key`, e.g. `river`) and the geometry family of the component being projected (`point` / `line_string` / `polygon` / `multi_*` / `curve`).
- Output: `PresentationSemantic` (string) + normalized geometry kind (`point` / `line` / `polygon`; `multi_*` normalizes to its singular kind; `curve` never reaches the theme path because DESIGN-SCENE §5.4 rejects unflattened curves before projection).

### 6.2 Formal V1 vocabulary (derived from the actual registry — baseline §4's table was explicitly provisional)

| Domain `type_key` | Presentation Semantic | Category |
|---|---|---|
| `landmass` | `relief.landmass` | relief |
| `mountain_range` | `relief.mountain_range` | relief |
| `mountain_peak` | `relief.mountain_peak` | relief |
| `river` | `watercourse.river` | watercourse |
| `lake` | `waterbody.lake` | waterbody |
| `terrain_region` | `vegetation.terrain_region` | vegetation |
| `settlement` | `settlement.settlement` | settlement |
| `road` | `transport.road` | transport |
| `political_region` | `political.political_region` | political |
| `point_of_interest` | `poi.point_of_interest` | poi |
| `building` | `building.building` | building |
| `cave_system` | `cave.cave_system` | cave |

Presentation-only (reserved, never produced by the mapper): `presentation.background`.

Rules:

- The mapping is 1:1 per type key and deterministic; the vocabulary catalog carries this table plus its schema version, and the catalog version participates in the resolver algorithm identity (§12.2).
- **Unknown type key** (a future registry type with no catalog entry): the mapper emits the geometry-kind default path (§10.4) and a typed diagnostic `theme_semantic_unknown(<typeKey>)`. Resolution still succeeds deterministically; the diagnostic is surfaced, never swallowed.
- The semantic string is presentation vocabulary only. It is never persisted into Domain, never written back, and never used as an object identity.

### 6.3 Versioning and stability

- Semantic ids are stable across Theme Definition versions: a theme definition is written against a semantic-catalog major vocabulary; the catalog may only append new entries within a schema version. Removing or renaming an entry requires a catalog schema version bump and invalidates definitions that reference the removed id (they fail validation, §9.2).
- Themes never encode Domain type keys directly; they reference semantic ids. A future Domain type-key refactor therefore cannot silently change map appearance.

## 7. Theme Definition Schema V1

### 7.1 Format and storage

- Versioned JSON, strict: UTF-8, no comments, no trailing commas, duplicate object keys rejected, integers/numbers parsed with invariant culture rules (§19). No scripts, no executable content, no external network references.
- Built-in themes ship as application-embedded definition resources delivered to the catalog through `IThemeDefinitionSource`. Future user themes (out of V1 scope) would be delivered through the same port — the schema and pipeline are identical (principle 3).
- Definitions are immutable once loaded: the catalog caches the parsed, validated definition value; the source bytes are never re-read during resolution.

### 7.2 Logical structure

```text
ThemeDefinition (schemaVersion: 1)
  ├── identity:       themeId, themeVersion, displayName, description?
  ├── palette:        named color slots (declarative; documentation and dedup aid)
  ├── background:     fill (one color for the empty-space background)
  ├── featureRules:   ordered-by-precedence-class rule list (§10)
  ├── geometryStyles: shared named style fragments a rule may reference (fill/stroke/width/radius bundles)
  ├── symbolResources: logical symbol ids and descriptors (may be empty; §10)
  ├── typography:     named text-style declarations (may be empty; §16.1)
  ├── scaleProfiles:  named scale-profile declarations (may be empty; §16.2)
  └── resources:      resource reference declarations (may be empty; §10)
```

JSON field names are lowerCamelCase; the schema is normative by the validation rules below, and the full field table (required/optional/type/domain) is part of the implementable schema specification delivered with the implementation package's fixture corpus. This section fixes the semantics; §17 shows a complete example.

### 7.3 Identity fields

Every theme must declare:

| Field | Rules |
|---|---|
| `themeId` | ASCII lowercase, pattern `^[a-z][a-z0-9-]*(\.[a-z][a-z0-9-]*){0,3}$`, ≤ 64 bytes. Globally stable across versions. Built-ins: `builtin.natural-geography`, `builtin.fantasy-cartography`, `builtin.neutral`. |
| `themeVersion` | Positive integer (decimal ASCII). Increments when any output-affecting content of the definition changes. |
| `displayName` | Non-empty display string (UI only; never enters any fingerprint). |
| `schemaVersion` | `1` for V1. A definition whose schema version the catalog does not support is rejected with a typed diagnostic. |
| `DefinitionFingerprint` | **Derived, not declared**: `SHA-256("theme-definition/1\n" ‖ exact UTF-8 source bytes)` — computed over the bytes exactly as delivered to the catalog, read in binary mode with no line-ending translation and no normalization (§19). Two definitions with different bytes have different fingerprints even if semantically equal — the definition identity is its exact content. |

### 7.4 Values

- **Colors**: strings `#rrggbbaa` — lowercase hexadecimal, exactly 9 characters including `#`, sRGB with explicit alpha. Parsed with `TryParse`-equivalent byte-exact logic; the parsed value is the `SceneColor` byte tuple DESIGN-SCENE §5.2 defines. No named CSS colors, no `rgb()` functions, no percentages — one unambiguous encoding.
- **Dimensions** (`strokeWidth`, `markerRadius`): JSON numbers, invariant-culture parse to binary64, required finite and `> 0`. Units are map-space units (DESIGN-SCENE §5.7 — styles scale with zoom; constant-screen sizing is deferred).
- **Geometry-kind constraints**: `point` | `line` | `polygon` | omitted (= any).
- **Semantic references**: strings matching §6.2 vocabulary or category names; `geometryStyles` references resolved at load.

### 7.5 Validation (catalog admission)

A definition is admitted to the selectable list only if every check passes. Any failure produces a typed diagnostic naming the JSON path, and the definition is excluded — it never partially loads, never falls back to defaults, never renders (baseline principle: 无效主题不得进入可选主题列表):

1. Structural: strict JSON parse; all required fields present; no unknown top-level fields (forward-compat is via `schemaVersion`, not silent tolerance); types match.
2. Value: §7.4 domains hold for every value (colors parse; dimensions finite and positive; version positive).
3. Semantic references: every rule's semantic or category reference exists in the semantic catalog vocabulary (§6.2). A definition referencing an unknown semantic is invalid — typos must fail at load, not silently default at runtime.
4. Internal references: every rule's `geometryStyles` / symbol / typography / scale-profile reference resolves within the same definition.
5. Resource presence: every referenced symbol resource is declared in `symbolResources` (§10). Whether the referenced bytes are present is a separate, runtime-level check (§10.3).
6. Ambiguity rejection: no two rules share the same match key (§10.5). JSON array order must never influence resolution, so duplicate keys are rejected outright rather than resolved by order.
7. Rule-body legality per geometry kind (§10.2): e.g. a line rule declaring `fill`, or a polygon rule declaring `markerRadius`, is invalid.
8. Theme id uniqueness: the catalog rejects a second definition with the same `themeId` (built-in set is fixed in V1; the rule future-proofs user themes).

## 8. Theme Identity

### 8.1 Effective theme identity

The effective identity of a theme for one Map is the tuple:

```
ThemeIdentity =
  ( ThemeId
  , ThemeVersion
  , DefinitionFingerprint   // §7.3 — SHA-256 over definition source bytes
  , ResolverVersion         // §12.2 — resolver algorithm version
  , EffectiveOverrideFingerprint )
```

`EffectiveOverrideFingerprint` exists so that a future Map-level override facility can change appearance **without changing the definition or the catalog** while still invalidating caches correctly. V1 has no override facility; the value is the pinned constant `EffectiveOverrideFingerprintNone = SHA-256("theme-overrides/1/empty")` (the exact hex is pinned by the implementation's fixture tests). The identity model is therefore override-ready without carrying any override mechanism.

### 8.2 StyleToken derivation

The theme enters the presentation context as the existing `StyleToken` string field. Derivation (pure function, `Presentation.Themes`):

- **No theme selected (V1 default):** `BuiltinNeutralStyle/v1` — the unchanged M1 token (M1 Profile §3.4). Every existing pinned vector, the blank-scene path and the current renderer behavior are untouched.
- **Theme selected:**

```
theme-style/1/<themeId>/<themeVersion>/<efffp16>
```

where `efffp16` = the first 16 lowercase hex characters of

```
SHA-256( ASCII: "theme-style-identity/1\n"
              ++ themeId ++ "\n"
              ++ themeVersion (decimal) ++ "\n"
              ++ definitionFingerprint (64 hex) ++ "\n"
              ++ resolverVersion (decimal) ++ "\n"
              ++ effectiveOverrideFingerprint (64 hex) )
```

Properties (all pinned by tests, THM-019):

1. Deterministic: same identity inputs ⇒ same token, any platform/culture/thread.
2. Complete: every §8.1 field changes the token — a new `themeVersion`, a re-published definition (different bytes ⇒ different fingerprint), a resolver algorithm change, or a future override change all produce a new token and therefore a new scene identity.
3. Bounded and ASCII-only: grammar above; total length ≤ 256 bytes — comfortably inside the SCID/1 string bound (65,535 bytes, DESIGN-SCENE §6.2.3) and inside the Application-side storage bound (§14.3).
4. Collisions between distinct identities are cryptographically improbable (`efffp16` = 64 bits of SHA-256) and structurally excluded for all realistic inputs; the full 256-bit fingerprint remains available in diagnostics.
5. The token scheme version (`/1/`) is part of the token, so a future token-format change is detectable from the string itself.

### 8.3 What the token does and does not do

- The token is the *only* theme input to the scene identity: because `StyleToken` participates in both the ContextFingerprint (canonicalizer schema 1, unchanged — the token is just a string) and `SceneContentIdentity` (SCID/1 field table, unchanged), a theme switch automatically and correctly invalidates theme-dependent static scene content (baseline §8 requirement) while `ViewportGeneration` stays excluded (SCN-033 semantics: pan/zoom never rebuild static content, theme or no theme).
- **DESIGN-SCENE §6.2.3 and the canonicalizer are not modified.** No encoding byte, no field, no schema version changes. The pinned vectors SCID-V1…V4 and the context vector `8d59a564…` remain valid exactly as published.
- `FontToken` is **not** theme-derived in V1: theme typography declarations have zero V1 scene output (no text items exist), and PRA-01 §2.1 admits context fields only when they materially affect output. When PRA-04 (Text & Label) first consumes theme typography, its package amends the `FontToken` derivation as a versioned extension (§16.1). Until then `BuiltinFontBaseline/v1` stays.
- The token is presentation identity: it is never persisted into Domain, never written back, and never becomes an object, revision or asset identity.

## 9. Theme Catalog

### 9.1 Behavior

- Loads definitions through `IThemeDefinitionSource`, validates each (§7.5), and exposes the admitted set as immutable catalog entries: `ThemeId`, `ThemeVersion`, `DefinitionFingerprint`, `DisplayName`, and the parsed `ThemeDefinition`.
- The catalog is immutable after construction (built-in set in V1). Enumeration order is deterministic (sorted by `themeId`, ordinal).
- `Resolve(themeId)` → definition or `absent`. Selection resolution failure is a typed outcome used by the context-acquisition path (§15, step 3).
- A definition that fails validation is recorded as a catalog diagnostic (`theme_definition_invalid_*` with the JSON path) and excluded from the selectable list. V1 ships only valid built-ins; the exclusion path exists for fail-closed correctness and test coverage, not because V1 expects invalid built-ins.

### 9.2 Version compatibility

- A definition's `schemaVersion` must be one the catalog supports; otherwise the definition is excluded with `theme_definition_schema_unsupported`.
- The semantic catalog version (§6.3) is part of the resolver algorithm identity (§12.2), so a vocabulary change and dependent definition republishing move through one versioned step, never a silent in-place mutation.

## 10. Feature Rules, Resources and Matching

### 10.1 Rule model

A feature rule declares, for a match condition, the style to apply (model sketch — alternatives and comments are notation, not JSON):

```text
{
  "match": { "semantic": "watercourse.river"        // exact semantic
           | { "category": "watercourse" }           // category level
           | { "geometryKind": "line" }              // geometry-kind default
           | {} },                                   // theme default
  "geometryKind": "line" | "point" | "polygon" | omitted,   // optional refinement on semantic/category rules
  "scaleProfile": "<name>" | omitted,                        // optional scale condition (§16.2)
  "styleRef": "<geometryStyles entry>" | omitted,
  "fill": "#rrggbbaa" | omitted,
  "stroke": "#rrggbbaa" | omitted,
  "strokeWidth": number | omitted,
  "markerRadius": number | omitted,
  "symbol": "<resource id>" | omitted,        // validated; no V1 scene output (§10.3)
  "typography": "<text style id>" | omitted   // validated; no V1 scene output (§16.1)
}
```

`styleRef` (if present) is expanded at load; inline fields override expanded fields; the effective rule body is stored expanded, so resolution never performs JSON lookups.

### 10.2 Rule-body legality per geometry kind (validated at load)

| Rule matches | May declare | Must not declare |
|---|---|---|
| polygon | `fill`, `stroke`, `strokeWidth`, `symbol`, `typography` | `markerRadius` |
| line | `stroke`, `strokeWidth`, `symbol`, `typography` | `fill`, `markerRadius` |
| point | `markerRadius`, `stroke` + `strokeWidth` (marker ring), `symbol`, `typography` | `fill` |

Point rules do not declare `fill`: DESIGN-SCENE §5.7 defines `FillColor` for polygons, and SCENE's point-marker interior semantics are an open coordination point (§22 C-3). V1 point rendering is radius + optional ring stroke. This keeps every theme-produced `SceneStyle` inside the SCENE §5.9 validity rules, so a theme can never cause SCN-009-style projection failures.

V1 stroke rendering is round joins/caps (DESIGN-SCENE §5.5); themes therefore declare no dash, no miter, no halo. Any future stroke vocabulary beyond the half-width ink model is a SCENE schema change first, a theme schema change second — never the reverse (baseline §6).

### 10.3 Symbol resources

- Themes reference symbols by **logical ids** (`symbol.mountain.major`, `symbol.city.capital`, …) declared in `symbolResources` with a descriptor (kind, source reference). Rules may reference only declared ids (§7.5 check 4).
- V1 built-in themes declare **no** symbol resources: DESIGN-SCENE V1 has no symbol scene item, so a shipped symbol reference would be dead weight and its "missing resource" state would be a permanent diagnostic on a shipped theme. The Fantasy theme's symbol vocabulary is expressed through the schema design and conformance fixtures (THM-014 exercises missing-resource diagnostics with a test theme), and becomes shippable when the Scene schema gains symbol items (PRA-08 scope).
- Resource descriptors reference logical locations, never live objects: no `SKBitmap`, no GPU texture, no Avalonia control may appear anywhere in a definition (PRA-01 §4.2; baseline §10). When symbol items exist, resources are loaded by the backend resource owner (PRA v0.2 §11.3) keyed by style/resource revision — the Theme System itself still holds only descriptors.
- Missing-resource diagnostics (`theme_resource_missing(<id>)`) are produced when a rule references a declared symbol whose bytes cannot be provided — defined now so the future symbol path inherits the contract.

### 10.4 Matching order (fixed, per baseline §6)

For a projected item with semantic `S`, geometry kind `K`, scale context `C`:

1. **Exact semantic**: rules with `match.semantic == S`.
2. **Semantic category**: rules with `match.category == category(S)`.
3. **Geometry-kind default**: rules with `match.geometryKind == K`.
4. **Theme default**: the unique rule with empty `match`.

Within a level, a rule whose `geometryKind` refinement matches `K` beats one without; a rule whose `scaleProfile` condition covers `C` beats an unconditional one only when both exist and match — see §10.5. The first level containing a matching rule wins; lower levels are not consulted. **No match at any level is impossible** (level 4 is unconditional and always present — a definition without it is invalid, §7.5 check: exactly one theme-default rule required).

### 10.5 Determinism and ambiguity

- The match key of a rule is `(level, value, geometryKind-refinement, scaleProfile-condition)`. Duplicate match keys are rejected at load (§7.5 check 6), so at most one rule can be "most specific" at any level and **collection order can never decide an outcome** (baseline §6: 不允许依赖 JSON 顺序或集合遍历顺序).
- Scale conditions in V1: the only runtime scale context is the fixed base context (`ScaleContext.Default`, §16.2); a `scaleProfile`-conditioned rule simply does not match the base context and the next most specific rule applies. The mechanism exists, is deterministic, and produces defined V1 behavior.
- V1 has no attribute conditions. Approved Feature Presentation Attributes (baseline §7 resolver input) are an extension point; when introduced, they arrive as a typed, versioned attribute set with their own matching precedence appended below scale conditions — designed then, not now.

## 11. Theme Resolver Contract

### 11.1 Signature (conceptual)

```csharp
ThemeResolution Resolve(
    ThemeDefinition definition,      // pre-validated, immutable
    PresentationSemantic semantic,   // §6
    GeometryKind geometryKind,       // point | line | polygon
    ScaleContext scaleContext);      // V1: only ScaleContext.Default
```

### 11.2 Inputs, outputs, guarantees

- **Inputs** are exactly the arguments above plus the resolver's own algorithm version. The resolver takes no catalog, no context object, no service, no clock, no environment.
- **Output** `ThemeResolution`:
  - `ResolvedStyle`: the four DESIGN-SCENE-capable fields as a validated value (fill / stroke colors as `SceneColor?`, `StrokeWidth`, `MarkerRadius`) — directly constructible into a SCENE `SceneStyle` without further validation;
  - `Diagnostics`: typed entries (§20) — unknown-semantic defaults and declared-but-inert symbol/typography references surface here for observability;
  - `ResolutionFingerprint`: a stable SHA-256 hex string over the canonical encoding of (resolver algorithm version, definition fingerprint, semantic, geometry kind, scale context). It is a **determinism proof and diagnostics token, not a cache key and not a scene identity** — scene identity is the StyleToken in the context (§12.3). Two identical resolutions produce identical fingerprints; it exists so tests and logs can pin resolution behavior (THM-009).
- **Guarantees** (baseline §7, restated as testable requirements):
  1. Pure function: same arguments ⇒ same output, always (THM-009); no time, no randomness, no thread affinity, no enumeration-order dependence.
  2. Reads nothing but its arguments: no database, no file system, no UI, no renderer, no mutable Domain entity, no catalog lookup at resolution time.
  3. Never mutates the definition; output is immutable.
  4. Unmatched-rule states are impossible by construction (theme default always matches, §10.4); an unknown *semantic* reaching the resolver resolves through the geometry-kind/theme-default levels and is reported as a diagnostic by the mapper (§6.2), never as an exception.
  5. Missing resources produce diagnostics (§10.3); invalid resolutions cannot exist (the definition was validated at admission, and the resolver cannot construct a rule body that fails SCENE validation, §10.2).
  6. A resolution failure (a defect, not an input condition) fails the projection result as a whole per DESIGN-SCENE §5.9 — no partial scene, no silently substituted style.

## 12. Theme Identity Integration Summary

(Full derivation in §8; this table is the review-facing summary of every identity surface.)

| Surface | Rule |
|---|---|
| `StyleToken` (context field) | `BuiltinNeutralStyle/v1` (no theme) or `theme-style/1/<id>/<ver>/<efffp16>` (§8.2) |
| ContextFingerprint | Changes automatically — the canonicalizer already serializes `StyleToken`; schema stays 1 |
| `SceneContentIdentity` (SCID/1) | Changes automatically — `StyleToken` is a SCID/1 field; encoding unchanged |
| Rebuild triggers | Theme switch ⇒ new token ⇒ new content identity ⇒ one content re-request (SCENE §8.1 / rule S1). Pan/zoom/resize/DPI ⇒ `ViewportGeneration` only ⇒ **no** static rebuild — with a theme active exactly as without (THM-016) |
| Item `ContentFingerprint` | Changes automatically when a theme changes an item's style (style block is fingerprinted, SCENE §5.6) — future PRA-05 resource caches invalidate correctly |
| Background item token | §13 — theme-derived token string; `BlankBackgroundItem` identity unchanged |
| `FontToken` | Unchanged in V1 (`BuiltinFontBaseline/v1`); PRA-04 extension point (§16.1) |
| Snapshot publication | Unchanged: PRA-01 §6 checks, SCENE §6.2 rules S1–S4, atomic replacement; a theme change cannot mix themes in one snapshot because background and content are stamped with the same ContextFingerprint (SCENE §6.1) |

## 13. Background Integration

The background is presentation-only (`BlankBackgroundItem`, presentation-only provenance per Renderer Contract §4.2). DESIGN-SCENE §5.6 fixes its content encoding as a length-prefixed UTF-8 **token with no style block**, and the renderer maps tokens to backend colors. Themes therefore express the background as a token — extending the token vocabulary, not the SCENE encoding:

- **No theme (neutral):** `builtin-neutral-background/v1` → existing renderer constant `SKColor(0xE8,0xE9,0xEB)` — unchanged byte-for-byte; SCENE pinned vector SCN-V2 is unaffected.
- **Theme active:** `theme-background/1/<rrggbbaa>` — lowercase hex of the theme's `background.fill` (§7.2). Renderer interpretation: exact-grammar match (`theme-background/1/` + 8 hex chars) → parse to `SKColor`; anything else → the existing neutral fallback (current `ResolveBackground` behavior, now stated as the contract's total-function requirement). Tokens are produced only from catalog-validated colors, so malformed theme tokens cannot be produced by the pipeline; the fallback is defense, not behavior.
- `BlankBackgroundItem`'s `ItemId` stays `"scene.item.background.neutral.v1"` — it is an identity constant, and DESIGN-SCENE §5.1 fixes presentation-only ids as hand-assigned constants; the historic "neutral" in the name is cosmetic. The item's **content fingerprint** changes with the theme token (the token is the encoded body), so future caches invalidate correctly.
- Theme changes re-request the blank-scene result together with the content result (both stamped with the same new ContextFingerprint, SCENE §6.1); background and content of one snapshot therefore always share one theme — the no-mixing requirement (baseline acceptance 15) is inherited from PRA-01/SCENE publication, not re-implemented here.

Coordination: this grammar extension is invisible to the SCENE byte encoding (the token is opaque data), but it is a new token vocabulary the SCENE owner should ratify when reviewing this contract (§22 C-2).

## 14. Map Theme Selection

### 14.1 Model

```text
MapThemeSelection = ( MapId, StyleToken )   // effective token, §8.2 — or absent (⇒ neutral baseline)
```

- Selection is per-Map. There is no Project-level default, no Project theme inheritance, and no Project override of a Map theme (baseline §2.1). Two Maps in one Project may use different themes; changing Map A never touches Map B's row or context (THM-002/003; per-viewport coordinators are already independent, PRA-01 §7.2).
- Selection is **Presentation Configuration, not Domain state**: it produces no Domain Command, no revision, no undo/redo entry, and no write to any `core_*` table.

### 14.2 Storage decision (recommended; confirmation requested — §24 O-1)

**An Application-owned table in the project SQLite database.** Logical schema:

```sql
CREATE TABLE IF NOT EXISTS app_map_presentation_configuration (
    map_id      TEXT PRIMARY KEY,   -- MapId, canonical Guid text
    style_token TEXT NOT NULL       -- effective theme token, §8.2 grammar, ≤ 256 ASCII bytes
);
```

- Owned and migrated by **Application-level DDL executed idempotently at package open** — deliberately **not** an EF Core Domain migration: Core Domain schema authority stays untouched, and the table has no foreign key into `core_map` (the association is by MapId value; presentation configuration must not create Domain-schema coupling).
- Written by an Application use case (`SetMapThemeSelection`) in a short transaction; read by (`GetMapThemeSelection`). Same-token writes are content-idempotent no-ops (success). No timestamps, no row versioning — last committed write wins within the single-user model, and the WP-30C single-flight orchestration prevents concurrent duplicate opens of one Map.
- **Absent row ⇒ neutral baseline**: a newly created Map has no selection and resolves to `BuiltinNeutralStyle/v1`. Explicitly selecting Neutral writes the neutral token (an explicit choice is distinguishable in the row, though both resolve identically).
- Rows are orphan-safe by design: if a Map ceases to exist while a row remains, the row is inert (nothing resolves it) and is removed by the Application map-removal flow when that flow exists; V1 has no map-delete use case, so the note is forward documentation, not a V1 defect.

### 14.3 Alternatives considered and rejected

| Alternative | Rejection |
|---|---|
| Column/extension on `core_map` or a `core_*` table | Violates the authority principle: theme selection is presentation configuration; embedding it in Domain-owned tables makes theme switching look like Domain state and drags every future presentation preference into `core_map` migrations. ARCH-01 decision 4 sets the precedent (workspace state stays presentation-side). |
| Sidecar JSON file in the project package | A second persistence mechanism with weaker atomicity/integrity than the existing database; parallel write paths to the package invite the exact dual-authority defects CD-01-F1 was built to prevent. |
| Application `SettingsDocument` (global JSON) | Global application settings, not per-Map state: no per-Map transactional integrity, no lifecycle coupling with Map creation/removal, races with map lifecycle. Confirmed by source: the store is schema-free JSON with no theme semantics (§2 fact 11). |

### 14.4 Ownership split at the boundary

- Application validates only the token **format**: non-empty, ASCII, ≤ 256 bytes, `theme-style/1/…` grammar or the exact neutral constant. It does not interpret theme semantics and cannot (Application must not reference Presentation, §5.1).
- Presentation resolves the stored token at context acquisition (§15): a token the catalog cannot resolve (e.g. a definition no longer shipped, or a foreign token scheme) yields the typed outcome `ThemeResolutionState.Unresolved` → the context is built with the **neutral baseline token** and the diagnostics surface `theme_selection_unresolved(<token-prefix>)`. Fail-closed, never fabricated (M1 Profile §3.4 discipline): the UI may then offer re-selection; the stored row is left untouched.
- The selectable list is always built from catalog-admitted themes only (§9.1), so an invalid definition can never be selected in the first place.

## 15. Theme Switching Flow

Per-Map, immediate, presentation-only (baseline §2.2/§9):

1. **Enumerate**: UI lists catalog entries (valid themes only; deterministic order).
2. **Select**: user chooses a theme for the open Map; UI calls the Application `SetMapThemeSelection(mapId, token)` where the token was derived through the Presentation identity API (§8.2).
3. **Persist**: Application validates format and commits the row (§14.2). No Domain call occurs anywhere in this step.
4. **Re-context**: the map workspace's next presentation request is built with a context whose `StyleToken` is the new effective token (semantic identity — Map/Branch/RootHistory/Time — unchanged, so no snapshot clear occurs; this is an in-place refresh, not a context switch under M1 Profile §6.4).
5. **Re-resolve**: the new `SceneContentIdentity` differs ⇒ exactly one content re-request is issued (SCENE rule S1); the projection re-resolves every item through the Semantic Mapper and Resolver; the blank-scene result re-derives the background token (§13). No user confirmation, no preview state, no two-phase apply (baseline §2.2).
6. **Publish**: assembly validates both results against the new fingerprint; publication is atomic; the previous (old-theme) snapshot remains displayed, complete and unmixed, until the new snapshot passes all checks (PRA-01 §6/§7.4). A failure keeps the old snapshot live with a diagnostic — the selection row is already committed, so a retry or a re-select repairs the presentation; formal data is untouched either way.
7. **Non-events**: no Domain Command (THM-007), no undo/redo entry (THM-008), no geometry or revision change (THM-004/005/006), no cross-Map effect (THM-003).

## 16. Typography and Scale Profiles (declarations in V1; engines elsewhere)

### 16.1 Typography

- A theme may declare named text styles (font reference, size, weight, color, label priority hints) and reference them from rules. Declarations are validated at load (references resolve; §7.5).
- **V1 output: none.** Text shaping, glyphs, CJK, fallback, label collision and label layout are PRA-04 (plan.md Phase 6 step 4; Renderer Contract §11; baseline §11). The Theme System implements no second typography engine.
- **Identity extension point:** when PRA-04 first consumes theme typography, that package defines and reviews the `FontToken` amendment (theme typography fingerprint → token), with vector updates under the SCENE §8.4 evolution discipline. Until then `FontToken` is theme-independent (§8.3).

### 16.2 Scale Profiles

- A theme may declare named scale profiles (e.g. `world`, `region`, `country`, `settlement`, `building`, `interior`) as **theme-private preference buckets**, and condition rules on them (§10.5). Naming is the theme author's; the schema validates only internal reference integrity.
- The runtime **scale context** — which bucket is active — is owned by the LOD/scale machinery, not by themes: the LOD Contract §7 fixes the four conceptual world-map levels (LOD-0…3) and PRA-05 owns the selection algorithm; `building`/`interior` are separate scene contexts per the LOD Contract ("interiors are not LOD-4"). The mapping runtime-context → theme-profile-name is a future versioned contract of the package that first introduces scale-dependent presentation (PRA-05); this contract pre-authorizes the resolver input shape (`ScaleContext`) only.
- **V1 runtime context:** exactly one — `ScaleContext.Default`. All V1 resolution therefore uses unconditional rules (§10.5). Scale-conditioned rules in shipped definitions would be inert; built-in V1 themes declare none.
- Themes do **not** own LOD selection, spatial chunking, simplification, spatial indexes, label layout or extent semantics (baseline §12) — all remain with their owning contracts.

## 17. The Three Built-in Themes

All three are ordinary definitions under the identical schema, catalog, resolver and rendering path (baseline §13; acceptance THM-018 — an architecture test asserts no theme-conditional code paths exist outside definition data).

### 17.1 Complete example — `builtin.neutral`

```json
{
  "schemaVersion": 1,
  "identity": {
    "themeId": "builtin.neutral",
    "themeVersion": 1,
    "displayName": "Neutral"
  },
  "background": { "fill": "#e8e9ebff" },
  "geometryStyles": {
    "areaFill":  { "fill": "#d9dbdfff" },
    "water":     { "fill": "#ccd5ddff" },
    "ink":       { "stroke": "#6b7075ff", "strokeWidth": 1.0 },
    "pointMark": { "markerRadius": 1.5, "stroke": "#6b7075ff", "strokeWidth": 0.5 }
  },
  "featureRules": [
    { "match": { "semantic": "relief.landmass" },         "styleRef": "areaFill", "stroke": "#9aa0a6ff", "strokeWidth": 1.0 },
    { "match": { "semantic": "waterbody.lake" },          "styleRef": "water" },
    { "match": { "semantic": "watercourse.river" },       "stroke": "#7a8a99ff", "strokeWidth": 1.0 },
    { "match": { "semantic": "vegetation.terrain_region" }, "styleRef": "areaFill", "stroke": "#9aa0a6ff", "strokeWidth": 0.5 },
    { "match": { "semantic": "relief.mountain_peak" },    "styleRef": "pointMark" },
    { "match": { "semantic": "settlement.settlement" },   "markerRadius": 2.5, "stroke": "#4a4f55ff", "strokeWidth": 0.75 },
    { "match": { "semantic": "poi.point_of_interest" },   "styleRef": "pointMark" },
    { "match": { "semantic": "transport.road" },          "stroke": "#8a9096ff", "strokeWidth": 0.8 },
    { "match": { "semantic": "political.political_region" }, "stroke": "#a06a5aff", "strokeWidth": 1.0 },
    { "match": { "geometryKind": "polygon" },             "styleRef": "areaFill" },
    { "match": { "geometryKind": "line" },                "styleRef": "ink" },
    { "match": { "geometryKind": "point" },               "styleRef": "pointMark" },
    { "match": {}, "fill": "#d9dbdfff", "stroke": "#6b7075ff", "strokeWidth": 1.0 }
  ],
  "symbolResources": {},
  "typography": {},
  "scaleProfiles": {}
}
```

(The example is normative for structure; exact shipped values are pinned by the implementation's fixture corpus. The background `#e8e9ebff` matches the current renderer constant `SKColor(0xE8,0xE9,0xEB)` — the Neutral theme reproduces today's baseline appearance exactly, §2 fact 5.)

### 17.2 Palette summaries

| | Neutral | Natural Geography | Fantasy Cartography |
|---|---|---|---|
| Background | `#e8e9ebff` (matches current constant) | `#f5f3ecff` warm paper | `#efe3c8ff` parchment |
| Landmass fill | `#d9dbdfff` gray | `#e8e4d8ff` land tone | `#e6d7b0ff` aged map tone |
| Coast/boundary stroke | `#9aa0a6ff` | `#8a9a7bff` | `#6d5a3cff` |
| River / watercourse | `#7a8a99ff`, width 1.0 | `#6f9dc8ff`, width 1.2 | `#4f7fa8ff`, width 1.5 |
| Lake fill | `#ccd5ddff` | `#bcd6e8ff` | `#a9c6dcff` |
| Peak marker radius | 1.5 | 2.0 | 2.5 |
| Settlement marker radius | 2.5 | 2.5 | 3.0 |
| Road stroke | `#8a9096ff`, width 0.8 | `#b0926bff`, width 0.8 | `#8a6d4aff`, width 1.0 |
| Political boundary | `#a06a5aff`, width 1.0 | thin, muted `#b08a7aff` | `#9c5a44ff`, width 1.2 |
| Terrain region fill | `#d9dbdfff` | `#dce8d4ff` | `#dcd6a8ff` |

Character goals per baseline §13: Neutral = clear geometry, neutral fills, no decoration, diagnostic-first; Natural Geography = natural-color terrain/water/vegetation expression; Fantasy Cartography = traditional fantasy-map tone, ready to carry symbols when the Scene schema supports them (§10.3). All dimensions are map-space units and identical in kind across themes — only values differ.

### 17.3 What V1 actually renders

Per the DESIGN-SCENE V1 output boundary: three item kinds, one style record — so the three themes are visually distinguished **today** by palette, stroke widths and marker radii; symbols, text styling, patterns, dashes and scale-dependent styling are declared/validated by the schema and activated only by future Scene/PRA capability (§18). The Theme System must never widen `SceneStyle` to "satisfy a theme" (baseline §6).

## 18. V1 Implementation Boundary

In scope for the future implementation package (baseline §14, mapped):

1. Theme subsystem in `WorldView.Presentation.Themes`: definition schema v1 + validation, catalog, semantic mapper (catalog v1), resolver v1, identity/token derivation (§5–§12).
2. `IThemeDefinitionSource` port + composition-root implementation delivering the three embedded built-in definitions.
3. Application selection persistence (`app_map_presentation_configuration`, §14) + `Get/SetMapThemeSelection` use cases + format validation.
4. Context-acquisition wiring: selection → effective `StyleToken`; unresolved → neutral + diagnostic (§15 step 4, §14.4).
5. Content-projection integration: per-item semantic mapping + theme resolution feeding SCENE `SceneStyle`; background token derivation (§13). **Sequenced after WP-40-B1** (§25): WP-40-B1 ships the projection with the neutral baseline per DESIGN-SCENE §5.7; the theme package replaces the style source behind the same scene contract.
6. Renderer: extend the background token interpretation (`theme-background/1/<hex>` parse; total-function fallback, §13) — the only Desktop change in scope, confined to token→color mapping.
7. Diagnostics vocabulary (§20) and the THM-0xx test matrix (§21), including cross-platform pinned-vector evidence.

Out of scope (V1): Theme Editor; theme store; user-defined theme authoring UI; dynamic scripts; texture/material editors; GPU-specific theme paths; advanced symbol layout; a typography engine; LOD algorithms; per-layer visibility/opacity/blend (DESIGN-SCENE §11 non-goals and Phase 7 workspace panel territory); Project-level theme defaults. Extension points are recorded where each future capability re-enters (§10.3, §16, §8.1 overrides).

## 19. Platform, Culture and Determinism Constraints

- Definition bytes are read in binary mode; no line-ending translation, no BOM-stripping ambiguity (BOM, if present, is part of the bytes and therefore of the fingerprint — the shipped definitions simply contain none), no NFC/NFD normalization anywhere (byte-exact identity, same discipline as SCENE SCID/1 §6.2.3 rule 5).
- All parsing culture-invariant: JSON numbers via invariant-culture parsing; hex colors via ordinal character parsing; string comparisons ordinal; no `CurrentCulture` anywhere in the theme path. Culture/time-zone changes cannot alter tokens, fingerprints or resolution (THM-017).
- No Windows-only or macOS-only paths, no registry, no platform resource types; resources are logical descriptors (§10.3). Path-like source references inside descriptors, when they exist in the future, are resolved by the infrastructure provider with `System.IO` cross-platform APIs only.
- No distributed systems, no remote theme server, no message infrastructure; the catalog is an in-memory immutable collection; any cache is in-memory, derived and disposable (PRA v0.2 §13).
- Resolver and mapper are pure functions, safe to call from any thread; the catalog is immutable after construction; selection persistence is the only mutable state and lives behind Application use cases.

## 20. Error Handling and Diagnostics

| Condition | Outcome |
|---|---|
| Definition fails any §7.5 check | Typed diagnostic with JSON path; excluded from catalog; never selectable, never rendered |
| Definition `schemaVersion` unsupported | `theme_definition_schema_unsupported`; excluded |
| Duplicate `themeId` in catalog source | Second definition rejected (`theme_definition_duplicate_id`) |
| Unknown Domain type key at projection | Geometry-kind default path + `theme_semantic_unknown(<typeKey>)` diagnostic; deterministic success (§6.2) |
| Rule references undeclared symbol/typography/scale profile | Load-time rejection (§7.5 check 4) |
| Symbol declared but bytes unavailable | `theme_resource_missing(<id>)` diagnostic at consumption time (V1: unreachable for shipped themes, exercised by fixtures, §10.3) |
| Stored selection token unresolvable | `ThemeResolutionState.Unresolved` → neutral baseline context token + `theme_selection_unresolved` diagnostic; stored row untouched (§14.4) |
| Theme switch request for a theme not in the catalog | Rejected at the UI/use-case entry (list is catalog-derived); no row written |
| Storage write failure | Selection unchanged; UI surfaces the failure; presentation continues on the previous selection (fail-closed, no partial state) |
| Resolver internal defect | Projection result fails as a whole (SCENE §5.9); previous snapshot retained; no partial scene |

Diagnostics are typed, stable-string-coded, bounded, and never log full map content (PRA-01 §9 discipline).

## 21. Test Scenarios (acceptance matrix)

The baseline §16 acceptance scenarios map to THM-001…018 (in baseline order); THM-019+ pin the new mechanics introduced by this contract. "Projection" below = the WP-40-B1 content projection with theme integration.

| ID | Scenario | Expected |
|---|---|---|
| THM-001 | One Map switches across all three built-in themes | Each switch: new token, one content re-request, atomic publication; all 18 baseline flows stay green |
| THM-002 | Two Maps in one Project select different themes; reopen | Selections persist independently; both restore correctly |
| THM-003 | Change Map A's theme while Map B is open | Map B's published snapshot, token, selection row unchanged (independent coordinators/publishers) |
| THM-004 | Theme switch with Domain snapshot capture | No `core_*` table changes; Domain fingerprints identical before/after |
| THM-005 | Theme switch with geometry capture | Geometry Assets/members byte-identical |
| THM-006 | Theme switch with history capture | Revision count, cursor, baseline identity unchanged |
| THM-007 | Theme switch | No Domain Command created (command log empty) |
| THM-008 | Theme switch, then Domain undo/redo inspection | Stack contents and top unchanged; theme not represented anywhere in the stack |
| THM-009 | Same definition + same inputs, resolved repeatedly / on both platforms | Identical `ResolvedStyle` and identical `ResolutionFingerprint` (Windows/macOS, Debug/Release) |
| THM-010 | Definition bytes changed (re-published version) | `DefinitionFingerprint` changes; effective token changes; scenes rebuild |
| THM-011 | `ResolverVersion` (or semantic catalog version) bumped, definition unchanged | Effective token changes (§8.2 stream includes both) |
| THM-012 | Invalid-definition matrix: bad JSON, unknown field, bad color, non-positive width, unknown semantic ref, dangling styleRef, duplicate match key, illegal rule body per kind, missing theme-default rule | Each rejected with a typed diagnostic naming the JSON path; never selectable; catalog stays consistent |
| THM-013 | Unknown Domain type key projected | Deterministic geometry-kind default resolution + `theme_semantic_unknown` diagnostic; scene still publishes |
| THM-014 | Test theme fixture referencing a declared-but-missing symbol resource | `theme_resource_missing` diagnostic; no crash; no V1 scene impact |
| THM-015 | Theme switch while previous snapshot displayed; candidate assembly fails | Old complete snapshot retained; nothing partial, nothing mixed (PRA-01 §7.4 with theme) |
| THM-016 | Theme active: pan, zoom, resize, DPI change | No content re-request; static snapshot and item fingerprints unchanged; frame carries new generation/camera (extends SCENE SCN-027…030) |
| THM-017 | Same definitions and selection on Windows and macOS | Identical tokens, fingerprints, resolution, background parse (culture/time-zone perturbation included) |
| THM-018 | Architecture test over the theme path | One resolver, one catalog, one rendering path for all three themes; no per-theme branches; no Avalonia/Skia/DB/file references in `WorldView.Presentation.Themes` |
| THM-019 | Token determinism and sensitivity | Same identity ⇒ same token (repeat, culture perturbation); each §8.1 field change ⇒ different token; grammar/length bounds hold |
| THM-020 | Selection persistence round-trip | Set → close → reopen → context token restored; absent row ⇒ neutral; same-token write is a no-op |
| THM-021 | Unresolvable stored token (foreign scheme / removed theme) | Neutral-baseline context + `theme_selection_unresolved`; row preserved; re-select repairs |
| THM-022 | Background tokens | Neutral case byte-identical to today (SCN-V2 unaffected); theme case parses to the declared color; malformed token falls back to neutral (defense) |
| THM-023 | Pinned vectors | `PresentationTokens` constants, context vector `8d59a564…`, SCID-V1…V4, SCN-V1…V3 all unchanged after the theme package (§22 C-1 gate) |

## 22. Contract Conflicts and Coordination Points (explicit list — no other contract is modified by this document)

| # | Point | Status / required action |
|---|---|---|
| C-1 | DESIGN-SCENE r8 and DESIGN-EXTENT r8 are **proposed, not accepted or implemented**. Every SCENE fact cited here (SceneStyle, SCID/1, StyleToken participation, S1–S4, background encoding) is a proposal citation. | Hard sequencing: this contract must be re-diffed against the SCENE/EXTENT accepted text before its implementation package starts; any change to StyleToken semantics, SCID field table or background encoding requires a revision here (§12/§13). The THEME implementation package additionally inherits SCENE's WP-40-B1 precondition chain (M1 Profile §3.2 amendment, PROPOSED — NOT APPLIED). |
| C-2 | Background token grammar extension (`theme-background/1/<hex>`) is new vocabulary riding on SCENE's opaque background-token encoding — no SCENE byte changes; SCN-V2 and the neutral renderer constant are untouched. | SCENE owner to ratify the vocabulary when reviewing this contract; the `BlankBackgroundItem` id keeps its historic `neutral` name as an identity constant (§13). |
| C-3 | SCENE §5.7 prose ties `FillColor` to polygons while the kind-1 encoding carries a fill flag; point-marker interior color is therefore ambiguous upstream. | Theme point rules declare no `fill` (§10.2). SCENE should clarify point fill semantics in its acceptance; if it later defines point fill, a theme schema revision may enable it. |
| C-4 | M1 Profile §3.4 fixes the two built-in tokens; themes extend the `StyleToken` value space without changing neutral behavior. | No profile amendment required for the design; the implementation package confirms the neutral path is byte-identical (THM-023). |
| C-5 | PRA v0.2 §3.1 names the style field `StyleRevision`; shipped code names it `StyleToken`. | This contract follows the implemented code fact (`StyleToken`). Reconciling the PRA v0.2 vocabulary is PRA documentation history, not a theme change. |
| C-6 | Baseline §12 suggests six scale-profile contexts; the LOD Contract fixes four world-map levels and separate interior scenes. | Resolved: theme scale profiles are theme-private named buckets; runtime context mapping is PRA-05/LOD authority; V1 uses only `ScaleContext.Default` (§16.2). No contract conflict remains. |
| C-7 | ME-01-05 §10.2 pre-names two "Presentation Profiles" (Natural Geography, Fantasy Cartography) at the conceptual level. | Reconciled: this contract is the formal Presentation-layer realization; ME-01-05 layer/visibility semantics stay Phase 7 workspace territory and remain out of V1 theme scope (SCENE §11). |
| C-8 | Theme resource storage vs the Core Asset Store (ME-05-05 §2). | V1 built-ins embed definitions in the application and declare no resources, so no storage question arises in V1; future user-theme resources must reuse the Core Asset Store mechanics, not a parallel store (§24 O-2). |
| C-9 | DESIGN-EXTENT. | No conflict and no contact: themes read and write no extent; scene bounds remain content-derived and never Map Extent (EXTENT §4.3). `ScaleContext` is not an extent and carries no extent semantics. |

## 23. Non-goals (V1)

- No Theme Editor, no theme store, no user-defined theme authoring UI, no theme import/export.
- No dynamic scripts, no user programs, no expression languages, no remote theme services.
- No textures, materials, GPU-specific styling, advanced symbol layout, patterns or dashes (beyond the SCENE V1 style vocabulary).
- No typography engine, no label layout, no CJK shaping — PRA-04.
- No LOD selection, chunking, simplification, spatial indexing — PRA-05 / LOD Contract.
- No layer visibility, opacity, blend modes, selection/highlight styling — Phase 7 workspace + PRA-03 interaction styling, out of V1 SCENE capability anyway.
- No Project-level theme defaults or inheritance (baseline §2.1).
- No per-item user style overrides (the identity model is override-ready, §8.1; the mechanism is not built).
- No persistence of theme state into Domain, no scene persistence, no export-format coupling (Phase 11 owns export).
- No changes to `PresentationContextCanonicalizer`, SCID/1, the pinned vectors, or any other contract's text.

## 24. Open Decisions for the Product Owner

| # | Decision | Recommendation |
|---|---|---|
| O-1 | Confirm Map Theme Selection storage = Application-owned `app_map_presentation_configuration` table (§14.2) | **Recommended** — only option that keeps Domain authority clean and reuses the existing transactional store |
| O-2 | Future user-theme resource storage home (Core Asset Store reuse vs application-owned resource area) | Direction: reuse Core Asset Store mechanics with typed ownership (ME-05-05); decide when user themes approach |
| O-3 | Implementation placement: dedicated theme package after WP-40-B1 (recommended) vs folded into WP-40-B1 | **Dedicated package after WP-40-B1** — keeps WP-40-B1 at SCENE's accepted scope; the theme package then swaps the style source behind an unchanged scene contract |
| O-4 | Default theme for new Maps = Neutral (no selection row ⇒ neutral) | **Recommended** — consistent with Neutral-as-diagnostic-baseline and "no Project default" |
| O-5 | Theme switch UI surface (control placement, shortcuts) | Later implementation package's UX work; baseline §2.2 decisions (immediate, no confirm) are already binding |

## 25. Roadmap Proposal (separate — plan.md is not modified by this delivery)

Per the baseline instruction, the roadmap change is proposed here and must be accepted explicitly before plan.md is edited:

1. Insert into the plan.md §10 execution queue, after DESIGN-EXTENT + DESIGN-SCENE acceptance and after WP-40-B1 integration: **DESIGN-THEME (this contract) review → acceptance**, then a **theme implementation work package** (proposed id THEME-IMP-01, content = §18 in-scope list).
2. Dependencies: THEME-IMP-01 requires (a) DESIGN-SCENE accepted at WP-40-B1's implemented shape, (b) WP-40-B1 integrated (projection + neutral baseline + Application identity plumbing), (c) this contract accepted with C-1 re-diff. It does **not** require PRA-03/04/05.
3. plan.md §6 Phase 6 optionally gains one line under the design sequence noting the theme contract as accepted design input to the content-projection styling; no execution-order change beyond item 1.

## 26. Revision History

| Rev | Date | Content |
|---|---|---|
| r1 | 2026-12-01 | Initial contract: architecture (§5), semantic mapping v1 (§6), definition schema v1 (§7), identity/StyleToken integration (§8, §12), background token grammar (§13), selection storage proposal (§14), switching flow (§15), three built-in themes (§17), V1 boundary (§18), conflicts C-1…C-9 (§22), open decisions O-1…O-5 (§24), roadmap proposal (§25), acceptance matrix THM-001…023 (§21). |

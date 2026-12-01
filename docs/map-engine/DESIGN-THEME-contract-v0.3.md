# DESIGN-THEME — Independent Map Theme System Contract V0.3

- Version: 0.3 (r2 — 2026-12-01; revision of V0.2 `f6f8250` in response to the independent review's four residual findings R2-01 … R2-04; dispositions in §23.5). V0.2 remains the historical R1 review version and is marked superseded.
- Date: 2026-12-01
- Status: READY FOR INDEPENDENT DESIGN REVIEW — design only. No Theme System code, no renderer change, no database change and no plan.md change is authorized by this document; nothing here is accepted or implemented.
- Work package: DESIGN-THEME-01-R2
- Baseline: branch `design/theme-system-contract`; V0.2 at `f6f82502722e3114433a037bea80fa0be7a96fe8` (local HEAD = remote HEAD at task start, worktree clean); V0.1 at `686e0b2ae6a73e6b86daaca1110b07780819c207`; forked from `design/extent-scene-contracts` @ `d969854` (DESIGN-EXTENT r8 + DESIGN-SCENE r8 + R1 review report — unchanged since; re-verified 2026-12-01). master is `be78741`. All §2 code facts were verified in that working tree and are not reopened by R2.
- Depends on: PRA-01 Presentation Context & Immutable Scene Snapshot Contract V0.1 (implemented); PRA-01 M1 Implementation Profile V1 (approved); DESIGN-SCENE contract V0.1 r8 (**proposed, not implemented** — every SCENE fact cited here is a proposal citation); DESIGN-EXTENT contract V0.1 r8 (proposed); Production Renderer Architecture V0.2; Renderer Contract & Scene Model V0.1; Spatial Chunk & LOD Contract V0.1; ME-01-05 V0.1; ME-05-05 V0.3; ARCH-01 decisions accepted v1.0; ADR-003/ADR-004.
- Companion contracts (not modified): [DESIGN-SCENE-contract-v0.1.md](DESIGN-SCENE-contract-v0.1.md), [DESIGN-EXTENT-contract-v0.1.md](DESIGN-EXTENT-contract-v0.1.md)
- Normative data artifacts of this contract (design documents, not code):
  - [DESIGN-THEME-schema-v1.json](DESIGN-THEME-schema-v1.json) — Theme Definition Schema V1 as a strict JSON Schema (Draft 2020-12)
  - [DESIGN-THEME-conformance-vectors-v1.json](DESIGN-THEME-conformance-vectors-v1.json) — positive, negative, identity, background, integration and item vectors with pinned values
  - `theme-builtins/neutral.theme.json`, `theme-builtins/natural-geography.theme.json`, `theme-builtins/fantasy-cartography.theme.json` — the three built-in definitions
  - `theme-conformance/verify_theme_conformance.py` — design-time evidence tool that executes the vectors (§7.10)
- Supersedes: [DESIGN-THEME-contract-v0.2.md](DESIGN-THEME-contract-v0.2.md) in full (kept for traceability as the historical R1 version). V0.1 remains kept for traceability.
- Scope of R2: only R2-01 (ResolutionFingerprint deterministic encoding), R2-02 (Application Schema Version fail-closed), R2-03 (background ItemId identity semantics) and R2-04 (ThemeVersion-only rebuild policy). All R1 decisions listed in §23.6 are carried forward unchanged.

## 1. Problem statement and scope of this revision

V0.1 established the Theme System architecture: themes are Presentation, switching touches presentation only, three built-in themes share one pipeline, and theme identity flows into scenes through the existing `StyleToken`. The first independent design review found eight issues, all accepted in V0.2:

| Finding | Problem in V0.1 | Resolution in V0.2 |
|---|---|---|
| R1-01 | The persisted selection was a derived `StyleToken`; a definition update would have invalidated every stored selection | Persist the stable **ThemeId** only; derive `StyleToken` when the Presentation context is built (§11) |
| R1-02 | Application parsed the Presentation token grammar | Application stores, reads and sanity-checks ThemeId only; catalog, definition validation and token derivation are Presentation-only; dependency directions stated with evidence (§5) |
| R1-03 | The definition schema was a field sketch; field protocol deferred to implementation | Complete, machine-verifiable Schema V1: field tables, value domains, match structure, conflict rules, serialization rules, stable diagnostic codes (§7) |
| R1-04 | StyleToken truncated SHA-256 to 64 bits; canonicalization was a newline-delimited sketch | Full 256-bit digest over byte-exact length-prefixed encodings (`TDEF/1`, `THID/1`), fixed vectors, explicit relationship of the three identities (§8) |
| R1-05 | Schema carried fields with no V1 scene output (symbols, typography, scale profiles, resources, scale-conditioned rules) | Removed; V1 keeps exactly the capability that resolves into the four `SceneStyle` fields (§7.9) |
| R1-06 | Unset and explicit Neutral had different tokens → pointless scene rebuild | Same effective theme, same token; new Maps default to Neutral; explicit Neutral allowed and rebuild-free (§13.1) |
| R1-07 | Saved selection and presented theme were conflated; failure semantics undefined | Explicit state model, old-snapshot retention, saved-vs-presented UI, manual retry, no-mixing guarantees (§13) |
| R1-08 | Application-owned table lifecycle (schema version, DDL ownership, failure, upgrade) undefined | Simple single-version scheme reusing the existing package bootstrap ledger; fail-closed at package open (§12) |

V0.2 then passed 91/91 design-time conformance checks. The independent review accepted the subject matter but raised four residual detail findings. This revision (R2) closes exactly those four and does not reopen any R1 decision:

| Finding | Problem in V0.2 | Resolution in V0.3 |
|---|---|---|
| R2-01 | §10.1 wrote `resolverVersion` as `string(resolverVersion)`, left integer byte order and the `kind` `u8` values implicit, and had no complete ResolutionFingerprint vector | Explicit `THRF/1` byte protocol: `i32 LE` resolver version, fixed `kind` map `{point:1, line:2, polygon:3}`, declared field order and bytes, two full pinned vectors computed and checked by the verifier (§10.1, §7.10) |
| R2-02 | §12.2–12.4 defined absent key, upgrade and newer version, but not malformed version text; a malformed value could be mistaken for version 0 | Canonical decimal grammar, four-way classification, stable `ApplicationSchemaVersionInvalid` code, fail-closed refusal with no fallback/repair/overwrite, full positive/negative vector matrix (§12.2–12.4, §7.10) |
| R2-03 | §14 used `scene.item.background.neutral.v1` for all three themes without stating whether "neutral" is a theme identity or a visual semantic | Declared it a stable background **Item type identity**; visual presentation comes only from the Theme Definition; same ItemId may resolve differently per theme; DESIGN-SCENE owner coordination recorded as an explicit OPEN item (§14.1, C-13) |
| R2-04 | Version-only changes were covered by THM-V7 and "no meaningless rebuild" prose without a stated identity policy, leaving the rebuild rule ambiguous | Declared an intentional version-identity policy: ThemeVersion-only change alters StyleToken, ResolutionFingerprint and triggers one presentation-only rebuild, while visual styles, Domain, Geometry and World State stay identical; all related rules reconciled (§8.5, §9, §10.1, §13.1, §19) |

The R1 decisions that must not be reopened are enumerated in §23.6.

## 2. Existing code facts (verified 2026-12-01 at `design/theme-system-contract`)

1. `WorldView/src/WorldView.Presentation/Identity/PresentationContext.cs:15` — `sealed class`, ten get-only identity fields (MapId, BranchId, RootHistoryId, HistoricalTime, WorldStateRevision, Projection, StyleToken, FontToken, ViewportGeneration, SceneAssemblerVersion), derived `ContextFingerprint`, and `WorkspaceSemanticIdentity` (MapId + BranchId + RootHistoryId + HistoricalTime).
2. `Identity/PresentationContextCanonicalizer.cs:99-103` — schema 1, binary ordered encoding (not JSON); writes `StyleToken` and `FontToken` as `[int32 LE length][UTF-8]`, then `ViewportGeneration` (int64 LE) and `SceneAssemblerVersion` (int32 LE). `Identity/ContextFingerprint.cs:25-26` computes SHA-256. Pinned context vector `8d59a564…` is locked by `WorldView/tests/WorldView.Presentation.Tests/Identity/ContextFingerprintTests.cs:40-46` over a *constructed* context.
3. `Identity/PresentationTokens.cs` — `BuiltinNeutralStyle = "BuiltinNeutralStyle/v1"`, `BuiltinFontBaseline = "BuiltinFontBaseline/v1"`; `Identity/PresentationContextFactory.cs:57-61` fixes both plus `NotEvaluated`, `NotConfigured`, assembler version `BlankScene = 1`.
4. `Scene/SceneItems.cs` — the only scene item is `BlankBackgroundItem` (`scene.item.background.neutral.v1`, token `builtin-neutral-background/v1`). No `SceneStyle`, content item, symbol or typography type exists; those are DESIGN-SCENE r8 proposals.
5. `WorldView.Desktop/Rendering/MapSceneRenderer.cs:161-175` — `ResolveBackground` compares the token with `StringComparison.Ordinal` and returns the hardcoded `PublishedNeutralBackground = SKColor(0xE8, 0xE9, 0xEB)`; null snapshot → `SKColor(0x20, 0x22, 0x26)`.
6. `WorldView.Desktop/Rendering/MapViewportBinding.cs:525-531` — R1-P2-02: viewport-generation advances never issue scene requests; viewport-dependent content must add an explicit dependency-based refresh path.
7. Publication machinery is per viewport (`Publication/SceneSnapshotPublisher.cs`: monotonic versions, `Interlocked.Exchange`, `Volatile.Read` readers, atomic clear on semantic-context switch, rejection after dispose) with fingerprint-exact, latest-request-wins assembly (`Assembly/SceneAssembler.cs:53-91`, `PresentationRequestCoordinator`).
8. `WorldView.Domain/Maps/MapRecords.cs` — `MapRecord` has no presentation/theme column; `core_map` DDL (`WorldView.Infrastructure/Persistence/CoreDomainInitialSql.cs:28-39`) and all migrations contain no theme data.
9. Asset foundation: content-addressed `core_asset` (`AssetByteDigest`, `IAssetStore`/`FileAssetStore`), typed links only; no symbol or image resource types.
10. **Object type registry (extracted from the embedded resources `docs/architecture/core-domain/p2-09-26-v1-object-type-descriptor-registry-v0.2.json` and `p2-09-41-building-cave-object-type-descriptor-extension-v0.4.json`, linked by `WorldView.Domain.csproj:13-22`)** — twelve `type_key` values with these geometry roles and families:

    | `type_key` | Geometry roles → families | Geometry kinds that can occur |
    |---|---|---|
    | `landmass` | `extent` → polygon / multi_polygon | polygon |
    | `mountain_range` | `extent` → polygon; `ridge` → line_string | polygon, line |
    | `mountain_peak` | `location` → point | point |
    | `river` | `centerline`, `reach` → line_string | line |
    | `lake` | `shoreline` → polygon | polygon |
    | `terrain_region` | `extent` → polygon | polygon |
    | `settlement` | `anchor` → point; optional `extent` → polygon | point, polygon |
    | `road` | `centerline` → line_string | line |
    | `political_region` | `boundary` → polygon | polygon |
    | `point_of_interest` | `location` → point | point |
    | `building` | `footprint`, `space_region` → polygon; `boundary`, `partition_annotation` → line_string; `entrance_anchor` → point | polygon, line, point |
    | `cave_system` | `chamber_plan` → polygon; `passage_plan` → line_string; `cave_entrance_anchor`, `survey_station` → point | polygon, line, point |

    Five types are mixed-kind; a rule therefore needs a geometry-kind refinement (§7.3).
11. **Project reference graph (from the csproj files)**: `WorldView.Desktop.csproj:24-26` → Application, Presentation, Infrastructure; `WorldView.Presentation.csproj:11` → Application; `WorldView.Infrastructure.csproj:14` → Application; `WorldView.Application.csproj:9` → Domain. No project references Presentation or Desktop; Application references no presentation project.
12. **Package database bootstrap ledger**: `WorldView.Infrastructure/Persistence/SqlitePackageDatabase.cs:15-26` owns the non-Domain table `wv_bootstrap_metadata (key TEXT PRIMARY KEY, value TEXT NOT NULL)` (comment: "包级元数据表 DDL。领域 Schema 完全由 EF Core Migrations 管理"). `WorldView.Application/Bootstrap/ApplicationBootstrapper.cs:16-17` owns the keys `database_format_version` / `created_at_utc`; `ValidateExistingDatabaseAsync` (`:57-99`) fails closed on missing metadata (`BootstrapMetadataMissing`) and on `DatabaseFormatVersion > SupportedDatabaseFormatVersion` (`DatabaseFormatUnsupported`). The constant `ProjectPackageFormat.SupportedDatabaseFormatVersion` lives in Application.
13. **Open/create sequencing**: `OpenProjectUseCase.cs:187-194` — `IntegrityCheckAsync` → `ValidateExistingDatabaseAsync`; `CreateProjectUseCase.cs:198` — `InitializeNewDatabaseAsync`; `ProjectPackageValidator.cs:141-148` — the read-only validation path. Core Domain schema is applied by `CoreDomainEfSession.ApplyMigrations` (`:38-73`, invoked once through `SqliteConnectionAccess.ApplyCoreDomainMigrationsOnce`, `SqliteCoreDomainDatabase.cs:55`), which refuses a database whose `__EFMigrationsHistory` contains unknown migrations. All access is serialized through `SqliteConnectionAccess.Execute` (`SqliteConnectionAccess.cs:111,130`).
14. Guid text convention throughout Application and Domain writes is lowercase `Guid.ToString("D")` (36 characters) — e.g. `SettingsDocument.cs:68-71`, `SpatialReferenceDefinition.cs:241`.
15. `PackageIssueCode` (`WorldView.Application/Packaging/PackageValidation.cs`) enumerates package-open failure codes (`BootstrapMetadataMissing`, `DatabaseFormatUnsupported`, `LedgerUnknownMigration`, …); Application owns no table besides the bootstrap ledger.
16. No `MapThemeSelection`, `ThemeCatalog`, `SceneContentIdentity` or theme code exists (full-source search). The only `"theme"` occurrences are arbitrary JSON fixtures of the schema-free `SettingsDocument` tests.

## 3. Dependency contracts

| Contract | What it fixes for themes |
|---|---|
| PRA-01 §2.1, §3.1 | The context carries the effective style identity; every preparation request carries the immutable style inputs it needs; every output is stamped with one ContextFingerprint. |
| PRA-01 §3.2, §5, §6, §7 | No silent relabelling; fail-closed assembly; atomic latest-request-wins publication; last-known-good snapshot retained while a replacement is prepared or fails. |
| PRA-01 §7.4, M1 Profile §6.4 | A semantic context switch clears or replaces the whole snapshot atomically; old and new components are never mixed. |
| M1 Profile §3.4 | Style/font identities are explicit, named, schema-versioned presentation tokens — never Domain revisions. |
| M1 Profile §3.2 rule 5 | Content requiring evaluated World State is not emitted while `NotEvaluated`; themed content inherits every content-path rule. |
| DESIGN-SCENE r8 §5.2, §5.7, §5.9 | `SceneStyle` = `FillColor`, `StrokeColor`, `StrokeWidth`, `MarkerRadius` (map-space units); per-item values; validity rules; "colors are presentation decisions, not world facts". |
| DESIGN-SCENE r8 §5.6 | `SceneContentFingerprint` covers the style block; the background body is a length-prefixed UTF-8 token without a style block. |
| DESIGN-SCENE r8 §6.1, §6.2, §8 | Content assembly needs the background result and the content result under one ContextFingerprint; `SceneContentIdentity` (SCID/1) includes `StyleToken` and excludes `ViewportGeneration`; rebuild triggers are exactly the identity inputs. |
| DESIGN-EXTENT r8 §4.3 | Scene bounds are content-derived and never Map Extent; themes read and write no extent. |
| PRA v0.2 §0, §3.1, §11.3, §13 | "Style / Symbol Resolution" is a preparation stage; `StyleRevision` is the effective style configuration identity; caches are derived, disposable and keyed on style revision. |
| Renderer Contract V0.1 §4.2 | Presentation-only items carry an explicit presentation-only provenance category. |
| ME-01-05 §10 | Presentation is a view, not a world fact; profiles configure rendering and own no formal geometry. |
| ME-05-05 §2 | The Core Asset Store owns immutable payload bytes through typed owner links. |
| ARCH-01 decision 4 | Workspace layer/visibility state is Workspace-local presentation state, not Core Domain data. |
| ADR-003, ADR-004 | Command-driven playback and the Domain undo/redo stack are untouched by theme switching. |
| AF-02 bootstrap (code facts 12–13) | Package-level metadata lives in `wv_bootstrap_metadata`; version policy constants live in Application; Infrastructure executes SQL; newer-than-supported fails closed. |

## 4. Design principles

1. **Theme is presentation, never domain.** A theme switch creates no Domain Command, no undo/redo entry, and modifies no object, geometry, revision or history.
2. **The user's choice is a stable id; everything else is derived.** Only the ThemeId is persisted. StyleToken, fingerprints and resolved styles are recomputed from the ThemeId plus the catalog at the moment a Presentation context is built. Nothing derived is ever stored.
3. **Declarations, not programs.** Theme definitions are immutable, validated, declarative data. No scripts anywhere.
4. **One resolution path.** All themes — built-in and, later, user themes — go through the same catalog → definition → resolver pipeline. Neutral is a first-class theme.
5. **Byte-exact determinism.** Same definition and same inputs produce the same bytes, digests and styles on Windows and macOS, in Debug and Release, independent of thread, culture, file formatting and enumeration order.
6. **Identity flows through the existing machinery.** The theme enters the scene exactly once, as the context `StyleToken` (plus the derived background token). No parallel fingerprint, no second identity system.
7. **Fail closed, never invent.** Invalid definitions never become selectable; an unresolvable selection falls back to Neutral with a visible diagnostic; nothing is silently substituted.
8. **No speculative fields.** Schema V1 contains exactly what produces V1 scene output (R1-05). Future capabilities enter through reviewed schema versions, not pre-built empty configuration.
9. **One owner per datum.** Theme System owns definitions, catalog, resolver and token derivation; Application owns selection persistence; Domain owns nothing thematic.

## 5. Architecture and assembly boundary

### 5.1 Placement

```text
Application                          Presentation                                 Infrastructure
┌───────────────────────┐   ┌──────────────────────────────────────────┐   ┌──────────────────────────┐
│ MapThemeSelection     │◄──│ Theme Catalog ──► ThemeDefinition        │   │ SqliteMapThemeSelection  │
│ (ThemeId, persisted)  │   │ Definition validator (Schema V1)         │   │ SqliteApplicationSchema  │
│ Set/Get use cases     │   │ Semantic Mapper ──► Theme Resolver       │   │ (ports defined in        │
│ ApplicationSchema-    │   │ TDEF/1 · THID/1 encoders ──► StyleToken  │   │  Application.Abstractions)│
│ Version (policy)      │   │ PresentationContextFactory (token        │   └────────────▲─────────────┘
└───────────┬───────────┘   │  derived here, nowhere else)             │              │ implements
            │               └──────────────────────────────────────────┘              │
            │  ▲                                                                           │
   reads at │  │ reads/writes through the store port                                       │
   map open │  └───────────────────────────────────────────────────────────────────────────┘
            ▼
     Project database (SQLite, one connection, SqliteConnectionAccess)
       wv_bootstrap_metadata · app_map_theme_selection · core_* (Domain, EF migrations)
```

### 5.2 Assembly dependency direction (R1-02)

| From | To | Evidence | Consequence for themes |
|---|---|---|---|
| `WorldView.Presentation` | `WorldView.Application` | `WorldView.Presentation.csproj:11` | Presentation reads Application's selection type and passes it into token derivation |
| `WorldView.Application` | `WorldView.Domain` only | `WorldView.Application.csproj:9` | Application never references Presentation; it cannot call the catalog, the validator or the token derivation |
| `WorldView.Infrastructure` | `WorldView.Application` | `WorldView.Infrastructure.csproj:14` | Infrastructure implements Application's store ports; it never references Presentation |
| `WorldView.Desktop` | Application, Presentation, Infrastructure (composition root) | `WorldView.Desktop.csproj:24-26` | Desktop composes: asks Application for the saved selection, Presentation for the effective theme and token |

**Forbidden**: `Application → Presentation`, `Infrastructure → Presentation`, any reference from Domain to any of them. These are enforced by an architecture test (THM-031) in the same style as DESIGN-SCENE SCN-054.

### 5.3 Responsibility split (R1-02)

| Responsibility | Owner | Must not |
|---|---|---|
| Store, read and sanity-check the **ThemeId** | Application | Parse, validate, recognize or construct any StyleToken or token grammar; know which ThemeIds exist; load definitions |
| Load and validate definitions; build the catalog; map types to semantics; resolve rules; derive StyleToken and the background token | Presentation | Touch the database, files, UI or renderer at resolution time; persist anything |
| Execute the Application schema steps and the selection table SQL | Infrastructure | Define theme semantics; decide version policy |
| Choose a theme for the open Map; show saved vs presented state | Desktop | Derive tokens itself; write the database directly |

Application's validation of a ThemeId is a **storage-sanity rule, deliberately weaker than the ThemeId grammar** (§7.2): 1–64 characters, each in U+0021…U+007E (printable ASCII without space). It never decides whether a ThemeId is well-formed or known; those judgements belong to Presentation. A ThemeId that passes the sanity rule but is not in the catalog resolves to `theme_selection_unresolved` (§11.4) — harmless and visible.

### 5.4 Relation to the PRA stage "Style / Symbol Resolution"

PRA v0.2 §0 draws Style/Symbol Resolution as a preparation stage. In V1 the resolution runs **inside the content projection** (one `scene.content` result, DESIGN-SCENE §6.1); the resolved `ThemeDefinition` travels with the request as an immutable style input (PRA-01 §3.1). No separate `StyleResolutionResult` is emitted; a later package that needs one (e.g. PRA-04) defines it under the PRA-01 envelope through its own review.

## 6. Presentation Semantic Mapping

### 6.1 Definition

A **Presentation Semantic** is a stable string `<category>.<name>` naming what a map feature means for presentation. The **Semantic Mapper** is a pure function from Domain facts to semantics, pinned by the Theme Semantic Catalog V1:

- Input: the registry `type_key` and the geometry family of the component being projected.
- Output: `(semantic, kind)` with `kind ∈ {point, line, polygon}` (`multi_*` normalizes to its singular kind; `curve` never reaches the theme path — DESIGN-SCENE §5.4 rejects unflattened curves before projection).
- A `type_key` with no catalog entry maps to the distinguished value `unknown` (no category) — a deterministic default, reported by the diagnostic `theme_semantic_unknown(<typeKey>)` (§17).

### 6.2 Theme Semantic Catalog V1 (derived from the registry, §2 fact 10)

| `type_key` | Presentation Semantic | Category |
|---|---|---|
| `landmass` | `relief.landmass` | `relief` |
| `mountain_range` | `relief.mountain_range` | `relief` |
| `mountain_peak` | `relief.mountain_peak` | `relief` |
| `river` | `watercourse.river` | `watercourse` |
| `lake` | `waterbody.lake` | `waterbody` |
| `terrain_region` | `vegetation.terrain_region` | `vegetation` |
| `settlement` | `settlement.settlement` | `settlement` |
| `road` | `transport.road` | `transport` |
| `political_region` | `political.political_region` | `political` |
| `point_of_interest` | `poi.point_of_interest` | `poi` |
| `building` | `building.building` | `building` |
| `cave_system` | `cave.cave_system` | `cave` |

- The twelve semantics and ten categories are enumerated in the JSON Schema (`match.semantic` / `match.category`), so a definition can only reference known vocabulary.
- Semantic ids are presentation vocabulary only: never persisted into Domain, never an object identity, never written back. Themes reference semantics, never `type_key` values; a registry refactor therefore cannot silently change map appearance.
- Any change to the vocabulary is a ResolverVersion change (§8.7).

## 7. Theme Definition Schema V1

This section is the normative field protocol. [DESIGN-THEME-schema-v1.json](DESIGN-THEME-schema-v1.json) expresses it as a strict JSON Schema (Draft 2020-12, `additionalProperties: false` everywhere); the two must agree, and the conformance run (§7.10) executes that agreement.

### 7.1 Document structure

| Member | Type | Required | Content |
|---|---|---|---|
| `schemaVersion` | integer | yes | Constant `1`. Any other value is rejected (`theme_def_schema_version_unsupported`); forward compatibility is by version, never by tolerance. |
| `identity` | object | yes | `themeId`, `themeVersion`, `displayName` — all three required (§7.2) |
| `background` | object | yes | `fill` — required; one opaque color (alpha `ff`) |
| `featureRules` | array of Rule | yes | The rule set (§7.3); at least one theme-default rule and one point geometry-kind default rule must be present (§7.7) |

No other member is permitted. V0.1's `palette`, `geometryStyles` and `description` are removed (§7.9).

### 7.2 Value types

| Type | JSON type | Domain | Rejection code |
|---|---|---|---|
| **ThemeId** | string | 1–4 dot-separated labels, each `^[a-z][a-z0-9-]*$`; 1–64 ASCII bytes in total. Permanent across versions. The first label `builtin` is reserved for application-shipped themes (§9) | `theme_def_id_invalid` |
| **themeVersion** | integer | 1 … 2 147 483 647, written as a JSON integer literal (no fraction, no exponent) | `theme_def_version_invalid`; fraction/exponent form → `theme_def_number_lexical_invalid` |
| **displayName** | string | 1–64 Unicode code points; no control characters (U+0000–U+001F, U+007F–U+009F) and no line/paragraph separators (U+2028, U+2029); must be strict-UTF-8 encodable. UI metadata only — **excluded from the definition fingerprint** (§8.3) | `theme_def_display_name_invalid`; lone surrogate → `theme_def_encoding_invalid` |
| **Color** | string | Exactly `#` + 8 lowercase hex digits `rr gg bb aa` (sRGB). Alpha `00` is rejected: omit the field instead of declaring an invisible color. The background color must additionally have alpha `ff` | `theme_def_color_invalid` |
| **Dimension** (`strokeWidth`, `markerRadius`) | number | Finite binary64, `0 < x ≤ 1 000 000 000`. The upper bound is a schema sanity constant (rejects absurd values that would swamp bounds arithmetic); it is not derived from world extent and changes only with a schema version. Parsed with a correctly rounded decimal→binary64 conversion; the theme system applies no rounding or quantization of its own. Units are map-space units (DESIGN-SCENE §5.7) | `theme_def_dimension_out_of_range` |
| **Geometry kind** | string | `point` \| `line` \| `polygon` | `theme_def_geometry_kind_invalid` |
| **Semantic** | string | One of the twelve Theme Semantic Catalog V1 ids | `theme_def_semantic_unknown` |
| **Category** | string | One of the ten catalog categories | `theme_def_category_unknown` |

### 7.3 Rule and Match structure

A Rule is an object with exactly two members, `match` and `style`, both required.

**`match`** is an object whose members are a subset of {`semantic`, `category`, `geometryKind`} with `semantic` and `category` mutually exclusive. This yields exactly six shapes:

| Shape | Example | Level |
|---|---|---|
| empty | `{}` | 4 — theme default |
| geometry kind only | `{"geometryKind": "line"}` | 3 — geometry-kind default |
| semantic | `{"semantic": "relief.mountain_range"}` | 1, unrefined |
| semantic + geometry kind | `{"semantic": "relief.mountain_range", "geometryKind": "line"}` | 1, refined |
| category | `{"category": "relief"}` | 2, unrefined |
| category + geometry kind | `{"category": "relief", "geometryKind": "polygon"}` | 2, refined |

A match carrying `geometryKind` is a **refined rule** and applies only to items of that kind; one without it is an **unrefined rule** and applies to any kind. A match with both `semantic` and `category` is rejected (`theme_rule_match_invalid`); an unknown member is rejected (`theme_def_unknown_field`).

**`style`** is an object with optional members `fill`, `stroke` (Color), `strokeWidth`, `markerRadius` (Dimension) — the four `SceneStyle` fields, one-to-one. The rule's style is stored fully expanded; V1 has no shared style fragments.

**Match key.** The match key of a rule is `(level, value, kind-refinement)` where `value` is the semantic id or category (empty for levels 3–4) and `kind-refinement` is the `geometryKind` or none. Two rules with the same match key are a duplicate, whatever their style (§7.7 rule S3).

### 7.4 Style legality by rule kind (conflict and mutual-exclusion rules)

Every rule body must be legal for **every** item kind the rule can match. This is checked syntactically from the rule's own match — it needs no knowledge of registry capabilities, so a registry change can never turn a valid theme into an invalid one at run time.

| Rule kind | May declare | Must declare | Must not declare |
|---|---|---|---|
| unrefined (any kind; includes the theme default `{}`) | `stroke`, `strokeWidth` | `stroke` **and** `strokeWidth` | `fill`, `markerRadius` |
| refined `point` | `markerRadius`, `stroke`, `strokeWidth` | `markerRadius` | `fill` |
| refined `line` | `stroke`, `strokeWidth` | `stroke` **and** `strokeWidth` | `fill`, `markerRadius` |
| refined `polygon` | `fill`, `stroke`, `strokeWidth` | at least one of `fill`, (`stroke` and `strokeWidth`) | `markerRadius` |

Rules that hold for every kind:

- **R-a** `stroke` and `strokeWidth` are present together or both absent.
- **R-b** A field present that the rule kind forbids → `theme_rule_style_illegal_for_kind`.
- **R-c** A field absent that the rule kind requires → `theme_rule_style_incomplete`.
- **R-d** Point rules declare no `fill`: DESIGN-SCENE §5.7 ties `FillColor` to polygons and leaves point-marker interior color undefined upstream (§20 C-3). V1 points are radius plus optional ring stroke.

Why unrefined rules are stroke-only: the only body legal for all three kinds is `stroke` + `strokeWidth`. Because of R-d/R-c a point item needs `markerRadius`, a point can therefore never be resolved by an unrefined rule — which is why the schema requires a refined `point` geometry-kind default (§7.7 rule S2). Lines and polygons resolved by the theme default are valid as stroke-only (an outline-only polygon is legal: `FillColor = null` means no fill).

Consequence (totality, proved for all three built-ins by the conformance run, §7.10): **the resolver is a total function on (semantic ∪ {unknown}) × kind and every result is a SCENE-valid `SceneStyle`**; a theme can never cause a SCN-009-style projection failure.

### 7.5 JSON serialization rules (source format)

- JSON text (RFC 8259) encoded in UTF-8 **without BOM**. Line endings may be LF or CRLF; neither affects identity (§8.3).
- No comments, no trailing commas, no duplicate member names (`theme_def_duplicate_key`), no `NaN`/`Infinity` literals (`theme_def_json_invalid`).
- Member order and array order are free; identity and resolution never depend on them (vectors THM-V5, §8.8).
- Integer-typed members (`schemaVersion`, `themeVersion`) must be written as integer literals; `1.0` and `1e0` are rejected (`theme_def_number_lexical_invalid`). Dimension members are ordinary JSON numbers.
- Strings must be valid Unicode scalar sequences; unpaired surrogates, raw or escaped, are rejected (`theme_def_encoding_invalid`).
- All patterns in the schema are full matches. Implementations must not apply regex-engine trailing-newline leniency; the schema's patterns are written to be anchor-safe in ECMA, .NET and Python engines.
- **V1 has no writer.** Definitions are read-only artifacts. A future writer (Theme Editor) must produce text that re-parses to a definition with an identical `DefinitionFingerprint` — the round-trip invariant that follows from identity being defined on the validated model, not on bytes (§8.3).

### 7.6 Built-in delivery and platform consistency

- Built-in definitions are assembly **embedded resources** addressed by pinned logical names (`<LogicalName>` in the project file), delivered to the catalog through a narrow source port (`IThemeDefinitionSource`, returning raw UTF-8 bytes for a logical name). The logical name is a fixed string — no path parsing, no separator handling, no case-folding file system lookup at run time. Windows and macOS therefore read byte-identical resources by construction.
- Because `DefinitionFingerprint` is computed over the canonical encoding of the validated model (§8.3), a checkout that differs only in line endings or whitespace yields the **same** fingerprints and tokens on every platform. Verified in the R1 conformance self-test S7 (CRLF, four-space indentation, reversed rule arrays and changed member order); the R2 full run re-confirms the same identity pins with 124/124 checks. S7 itself was not re-executed in R2.

### 7.7 Validation stages and cross-rule rules

Validation is staged; each stage runs only if the previous one passed. **Exactly one rejection code is reported — the first failure in the stage order below** (the complete, stage-ordered list of findings may accompany it as detail).

| Stage | Checks | Codes |
|---|---|---|
| 0 — lexical (strict loader) | UTF-8 without BOM and valid scalar sequences; JSON syntax; duplicate member names; integer-literal form of integer-typed members | `theme_def_encoding_invalid`, `theme_def_json_invalid`, `theme_def_duplicate_key`, `theme_def_number_lexical_invalid` |
| 1 — structure (JSON Schema `type` / `required` / `additionalProperties`) | member sets, required members, JSON types | `theme_def_type_mismatch`, `theme_def_missing_field`, `theme_def_unknown_field` |
| 2 — value domain (JSON Schema `const` / `enum` / `pattern` / bounds) | §7.2 | `theme_def_schema_version_unsupported`, `theme_def_id_invalid`, `theme_def_version_invalid`, `theme_def_display_name_invalid`, `theme_def_color_invalid`, `theme_def_dimension_out_of_range`, `theme_def_geometry_kind_invalid`, `theme_def_semantic_unknown`, `theme_def_category_unknown` |
| 3 — rule shape and body (JSON Schema `not` / `dependentRequired` / `if`–`then`) | §7.3, §7.4 | `theme_rule_match_invalid`, `theme_rule_style_incomplete`, `theme_rule_style_illegal_for_kind` |
| 4 — document rules | **S1** exactly one theme-default rule (`match = {}`); **S2** exactly one rule whose match is exactly `{"geometryKind": "point"}`; **S3** no two rules share a match key | `theme_rule_duplicate_match`, `theme_rule_default_missing`, `theme_rule_point_default_missing` |
| 5 — catalog admission | unique ThemeId; built-in origin (§9) | `theme_catalog_duplicate_id`, `theme_catalog_origin_not_allowed` |

S1 and S2 are expressed in the JSON Schema (`contains` with `minContains`, and `not … minContains: 2`); S3 for rules that are not byte-identical is not expressible in JSON Schema and is enforced by the catalog validator. Byte-identical rules are caught twice (schema `uniqueItems` and S3) — redundant by design: the conformance self-test S4 shows the pure schema alone rejects two default rules, and the full verifier still rejects them with the schema constraint removed.

**Determinism (baseline §6).** With S1–S3 every match key is unique, so at each level at most one refined and at most one unrefined rule can match an item, and the within-level precedence is fixed (§10.2). Collection order can never decide an outcome.

### 7.8 Stable diagnostic codes

| Code | Meaning | Stage |
|---|---|---|
| `theme_def_encoding_invalid` | Source is not UTF-8 without BOM, or a string contains an unpaired surrogate | 0 |
| `theme_def_json_invalid` | Not well-formed JSON, or a non-finite number literal | 0 |
| `theme_def_duplicate_key` | An object has two members with the same name | 0 |
| `theme_def_number_lexical_invalid` | An integer-typed member is written with a fraction or exponent | 0 |
| `theme_def_type_mismatch` | A member has the wrong JSON type | 1 |
| `theme_def_missing_field` | A required member is absent | 1 |
| `theme_def_unknown_field` | An object has a member outside its permitted set (this is how removed V0.1 fields such as `palette`, `typography`, `scaleProfile`, `symbol` are rejected) | 1 |
| `theme_def_schema_version_unsupported` | `schemaVersion` is not `1` | 2 |
| `theme_def_id_invalid` | `themeId` violates the ThemeId grammar | 2 |
| `theme_def_version_invalid` | `themeVersion` is outside 1 … 2 147 483 647 | 2 |
| `theme_def_display_name_invalid` | `displayName` is empty, too long or contains a forbidden character | 2 |
| `theme_def_color_invalid` | A color is not `#rrggbbaa` with lowercase hex and non-zero alpha, or the background alpha is not `ff` | 2 |
| `theme_def_dimension_out_of_range` | A dimension is not finite, not `> 0`, or above the sanity bound | 2 |
| `theme_def_geometry_kind_invalid` | `geometryKind` is not one of the three kinds | 2 |
| `theme_def_semantic_unknown` | `match.semantic` is not in the Theme Semantic Catalog V1 | 2 |
| `theme_def_category_unknown` | `match.category` is not a catalog category | 2 |
| `theme_rule_match_invalid` | `match` has both `semantic` and `category` | 3 |
| `theme_rule_style_incomplete` | `stroke` without `strokeWidth` or vice versa; a point rule without `markerRadius`; a line or unrefined rule without `stroke`; a polygon rule with neither `fill` nor `stroke` | 3 |
| `theme_rule_style_illegal_for_kind` | A rule declares `fill` or `markerRadius` for a kind that forbids it (§7.4) | 3 |
| `theme_rule_duplicate_match` | Two rules share a match key (byte-identical or not), including two theme-default rules and two point kind defaults | 4 |
| `theme_rule_default_missing` | No theme-default rule | 4 |
| `theme_rule_point_default_missing` | No rule whose match is exactly `{"geometryKind": "point"}` | 4 |
| `theme_catalog_duplicate_id` | A second definition with an already-admitted ThemeId | 5 |
| `theme_catalog_origin_not_allowed` | A definition whose ThemeId is not in the reserved `builtin` namespace, or that did not come from the built-in source | 5 |

**Diagnostic assignment rule** (how a failing JSON Schema constraint maps to a code): every constraint node that can fail carries an `x-diagnostic` annotation naming its code; a `type` failure is always `theme_def_type_mismatch`; a `required` / `additionalProperties` failure is `theme_def_missing_field` / `theme_def_unknown_field` unless the failing node is annotated; any other failing keyword reports the failing node's annotation. When a definition fails several checks, the reported code is the first in stage order (§7.7). Every code above has at least one negative vector (NEG-01 … NEG-44, CAT-01, CAT-02) that the conformance run proves to be reported.

### 7.9 What V1 removed from V0.1 and why (R1-05)

| Removed | Reason |
|---|---|
| `symbolResources`, `resources`, rule field `symbol` | DESIGN-SCENE V1 has no symbol scene item; a resource reference would produce no output and a shipped theme would carry permanent dead configuration. Re-enters with the Scene symbol capability (PRA-08 scope), as a schema version. |
| `typography`, rule field `typography` | No text items exist; text belongs to PRA-04 (baseline §11). |
| `scaleProfiles`, rule condition `scaleProfile`, resolver input `ScaleContext` | V1 has a single scale context; scale selection belongs to LOD/PRA-05 (baseline §12). Pre-authorizing the input shape was speculative and is withdrawn. |
| `palette`, `geometryStyles`, rule field `styleRef`, `description` | Authoring conveniences with no output of their own; they added an expansion step and a second way to write the same rule. V1 rules are fully inline. |
| Theme Resource Catalog component | With no resources there is nothing to catalogue. Deferred with the symbol capability. |

The baseline's V1 item "基础资源引用与校验" and acceptance scenario 14 (missing symbol resource diagnostic) are therefore **deferred** with the capability that would consume them (§20 C-11, C-12). This follows the review instruction R1-05 and is recorded as a deliberate deviation from the baseline text.

### 7.10 Machine verification of the schema and encodings (executed 2026-12-01)

`theme-conformance/verify_theme_conformance.py` (Python 3, `jsonschema` 4.23, Draft 2020-12) executes [DESIGN-THEME-conformance-vectors-v1.json](DESIGN-THEME-conformance-vectors-v1.json):

| Group | Content | Result |
|---|---|---|
| A — encoder cross-check | The tool's SCENE-side encoders reproduce values published **independently** in DESIGN-SCENE r8: SCN-V2, SCN-V3, the SCID-V1 digest (151 bytes) and its gen-7 / gen-8 ContextFingerprints | 6/6 |
| B — positive definitions | Three built-ins, the minimal definition, a definition exercising category / unrefined / marker-only rules | 5/5 admitted |
| C — negative definitions | 44 definitions, each violating exactly one aspect, each rejected with its expected code; all four lexical codes covered | 44 + 4/4 |
| D — catalog admission | duplicate ThemeId; non-built-in origin | 2/2 |
| E — identity vectors | THM-V1 … THM-V8 (§8.8): full byte streams, digests, tokens and the stated equal/unequal relations | 9/9 |
| F — background vectors | THM-BG1 … 3 (§8.9) | 3/3 |
| G — context integration | THM-CTX1 … 3 (§8.9) | 3/3 |
| H — item vectors | THM-ITM1 … 5 (§8.9): resolved `SceneStyle` and item content fingerprint | 5/5 |
| I — resolver totality | For each built-in: all 13 semantics (12 + unknown) × 3 kinds resolve; every result is SCENE-valid; shuffling the rule array changes neither any style nor the TDEF/1 bytes | 9/9 |
| J — built-in set | ThemeIds equal the pinned set | 1/1 |
| K — ResolutionFingerprint (R2-01) | fixed `kind` map plus THM-RF1/RF2: field encodings, stream bytes and SHA-256 recomputed from the declared bytes | 3/3 |
| L — Application Schema Version (R2-02) | ledger key pin, 14 classification vectors, four outcome-coverage checks and two fail-closed assertions | 21/21 |
| M — Background ItemId (R2-03) | pinned constant used by all three themes, three distinct presentations, no theme identity inferred from the ItemId | 3/3 |
| N — ThemeVersion-only policy (R2-04) | THM-V7 vs THM-V1: identical styles and background, changing identities, declared non-visual rebuild policy | 6/6 |
| **Total** | | **124/124, exit code 0 (Windows, 2026-12-01)** |

R1 negative self-test of the verifier (defects injected into copies): unmodified copy passes; one changed color in a built-in fails; a flipped expected code fails; one flipped hex digit in a pinned StyleToken fails; a built-in with a re-added removed field fails; removing the point-rule `fill` prohibition from the schema fails NEG-34; removing the duplicate-default constraint leaves the pure schema accepting two defaults while the full verifier still rejects them; a formatting-only rewrite (CRLF, indentation, reversed rule array, member order) of all built-ins passes with identical pins — **8/8, historical R1 evidence, not re-run in R2**. R2 re-executed the full positive conformance suite on Windows only: **124/124, exit code 0**; macOS was not available and is recorded as `NOT RUN`.

The implementation's fixture corpus must reproduce every pinned value on Windows and macOS, Debug and Release (THM-021, THM-022). The Python tool is design-time evidence, not product code, and is not a reference implementation for the C# stack.

## 8. Theme Identity (R1-04)

### 8.1 The three identities and how they relate

```text
ThemeDefinition (validated model)
     │  TDEF/1 canonical encoding (§8.3)          ── covers exactly the output-affecting content
     ▼
DefinitionFingerprint  = SHA-256(TDEF/1(definition))                      32 bytes
     │
     │  THID/1 canonical encoding (§8.5)
     │    ThemeId · themeVersion · DefinitionFingerprint · ResolverVersion · EffectiveOverrideFingerprint
     ▼
StyleToken  = "theme-style/1/" + lowercaseHex(SHA-256(THID/1 stream))     256 bits, 64 hex digits
     │
     ├──► PresentationContext.StyleToken ──► ContextFingerprint (schema 1, unchanged)
     │                                     └─► SceneContentIdentity SCID/1 (unchanged)
     │
     └── the ONLY theme input to scene identity

EffectiveOverrideFingerprint = SHA-256("TOVR" ‖ i32 LE 1)                 constant in V1 (§8.4)

background token = "theme-background/1/" + lowercaseHex(background.fill)  derived from the definition directly
item SceneStyle   = Resolver(definition, semantic, kind)                   derived from the definition directly
```

- **DefinitionFingerprint** identifies the *meaning* of one definition: everything that influences output (schema version, ThemeId, themeVersion, background, the canonically ordered rules with their expanded styles). It excludes `displayName`.
- **EffectiveOverrideFingerprint** identifies the effective set of Map-level overrides. The baseline (§8) requires the identity model to carry it so that a future override facility cannot silently reuse caches; V1 has no override facility, so it is the fixed digest of the empty set. It is a derived constant, not a schema field, not persisted, and not configurable.
- **StyleToken** is the *effective identity of a theme for a Map*: which definition, under which resolution algorithm, with which overrides. It is the only theme value the scene machinery ever sees.

### 8.2 Encoding conventions (shared by TDEF/1, THID/1, TOVR/1 and THRF/1)

Identical to DESIGN-SCENE SCID/1 (§6.2.3) so that implementations share one discipline. THRF/1 (§10.4) additionally fixes its own seven-field order and the `kind` byte map; where it uses a string, integer, color or style block, the rules below apply unchanged:

- Domain-separation header: 4 ASCII bytes + `i32 LE` encoding schema version; SHA-256 is computed over the entire stream including the header.
- Multi-byte integers are signed two's-complement little-endian (`i32`, `i64`); flags and codes are single raw bytes.
- `string` = `[i32 LE UTF-8 byte count][strict UTF-8 bytes]`; byte count 1 … 65 535; no Unicode normalization; no case folding; unpaired surrogates rejected before any byte is emitted.
- Colors are 4 raw bytes in R, G, B, A order (the SCENE §5.6 style-block order).
- Dimensions are IEEE-754 binary64 bit patterns, 8 bytes LE, with −0.0 normalized to +0.0 (the SCENE §5.6 coordinate encoding). The style block uses the exact byte layout of DESIGN-SCENE §5.6: `u8 fillPresent [+ RGBA]`, `u8 strokePresent [+ RGBA]`, `binary64 strokeWidth`, `binary64 markerRadius` — all four fields always encoded; absent dimensions are `0.0`.
- No JSON, no `ToString` of objects, no culture-sensitive formatting anywhere.

### 8.3 TDEF/1 — definition encoding and DefinitionFingerprint

`DefinitionFingerprint = SHA-256(EncodeTDEF(definition))`:

| Field (stream order) | Encoding |
|---|---|
| header | ASCII `T`, `D`, `E`, `F` + `i32 LE` encoding version = 1 |
| `schemaVersion` | `i32 LE` (= 1) |
| `themeId` | string |
| `themeVersion` | `i64 LE` |
| `background.fill` | 4 bytes R, G, B, A |
| rule count | `i32 LE` |
| per rule, in **canonical order**: | |
|   match level | `u8`: `1` semantic, `2` category, `3` geometry kind, `4` theme default |
|   match value | string — for levels 1 and 2 only (semantic id / category) |
|   kind refinement | `u8`: `0` none, `1` point, `2` line, `3` polygon (for level 3 this carries the kind) |
|   style block | the §8.2 style block |

**Canonical rule order.** Rules are sorted ascending by `(match level, match value by ordinal UTF-8 byte comparison, kind refinement)`; levels 3 and 4 use an empty match value. Equal keys cannot occur (rule S3 rejects them first). Consequently the JSON array order has no influence on the fingerprint (THM-V5).

**Why the fingerprint is defined on the validated model, not on source bytes.** V0.1 hashed the source bytes. On this repository git converts line endings on Windows checkouts (`core.autocrlf`), so a byte fingerprint would give the *same theme different identities on Windows and macOS*. The model encoding makes identity independent of formatting, platform and authoring tool, and makes the round-trip invariant (§7.5) true by construction.

### 8.4 TOVR/1 — effective override fingerprint

`EffectiveOverrideFingerprint = SHA-256(ASCII "TOVR" ‖ i32 LE 1)`.

Stream (12 bytes): `544f5652 01000000`. Digest: `19a5958a4ff06406b1c79acd8555ffe6148b5769fd9c0412e30f6af9be58b409`. In V1 this value is a constant produced by the identity code; no override data exists. A future override facility defines its own entry encoding under a reviewed TOVR version and computes a real digest; the THID/1 field and every cache key already vary with it.

### 8.5 THID/1 — effective theme identity and StyleToken

| Field (stream order) | Encoding |
|---|---|
| header | ASCII `T`, `H`, `I`, `D` + `i32 LE` encoding version = 1 |
| `themeId` | string |
| `themeVersion` | `i64 LE` |
| `DefinitionFingerprint` | 32 raw bytes |
| `ResolverVersion` | `i32 LE` |
| `EffectiveOverrideFingerprint` | 32 raw bytes |

`StyleToken = "theme-style/1/" + lowercaseHex(SHA-256(THID/1 stream))`.

Token grammar: ASCII only; prefix `theme-style`, `/` separators, grammar version `1` (equal to the THID/1 encoding version), then exactly 64 lowercase hexadecimal digits. Total length 78 characters (`14 + 64`), far inside the SCID/1 string bound. The token is compared ordinally; it is never upper-cased, normalized or parsed for meaning by any consumer other than diagnostics.

Completeness: every THID/1 field changes the token — `themeVersion` (THM-V7), definition content through `DefinitionFingerprint` (THM-V6), `ResolverVersion` (THM-V8), and overrides when they exist. `themeVersion` is redundant given `DefinitionFingerprint` (the version is part of the encoded content); it is kept because the baseline identity model lists it and because it makes version discipline visible in diagnostics.

**R2-04 — ThemeVersion-only identity policy.** A change that bumps `themeVersion` while leaving every output-affecting definition value byte-identical is an intentional **version-identity** change, not evidence of a visual change. It is deliberately included in both TDEF/1 and THID/1, so `DefinitionFingerprint` and `StyleToken` both change (THM-V7 pins this). The reasons are: (a) each admitted definition version must keep a distinct resolved identity; (b) two different definition versions must never be mistaken for the same cached resolution; (c) diagnostics and the built-in version discipline must be able to name the exact definition version in force. This policy does **not** assert that any `SceneStyle`, background color, geometry, Domain object, Geometry Asset, revision, cursor, history or World State changed. THM-V7 is the pinned example: only `themeVersion` moves from 1 to 2; all resolved styles and the background token are identical to THM-V1, while both fingerprints and the StyleToken differ. The downstream consequences are fixed once in §13.1 and §19 and must not be restated differently elsewhere: one presentation-only Scene Snapshot rebuild, no Domain write, no new cache identity reuse.

### 8.6 Background token

`background token = "theme-background/1/" + lowercaseHex(background.fill)` — 8 hex digits. It carries the color value itself because the SCENE background body is an opaque token without a style block (§14). It is derived from the definition, not from the StyleToken, and travels in the `BlankBackgroundItem`.

### 8.7 ResolverVersion

`ResolverVersion = 1`. A single integer that versions the complete resolution behaviour: (a) the Theme Semantic Catalog vocabulary and mapping, (b) the four-level matching algorithm including within-level precedence (§10), (c) the rule-body → `SceneStyle` field mapping. Any change to (a), (b) or (c) bumps it; nothing else does. The encodings self-version through their own headers (`TDEF/1` → a future `/2` changes `DefinitionFingerprint` and therefore the token automatically; `THID/1` → the token grammar version changes with it).

### 8.8 Pinned identity vectors (THM-V1 … THM-V8)

**THM-V0 — constants.** `ResolverVersion = 1`; `EffectiveOverrideFingerprint = 19a5958a4ff06406b1c79acd8555ffe6148b5769fd9c0412e30f6af9be58b409`.

**THM-V1 — minimal definition, full byte streams.** Definition:

```json
{
  "schemaVersion": 1,
  "identity": { "themeId": "example.minimal", "themeVersion": 1, "displayName": "Minimal" },
  "background": { "fill": "#ffffffff" },
  "featureRules": [
    { "match": { "geometryKind": "point" }, "style": { "markerRadius": 1.0, "stroke": "#000000ff", "strokeWidth": 1.0 } },
    { "match": {}, "style": { "stroke": "#000000ff", "strokeWidth": 1.0 } }
  ]
}
```

TDEF/1 stream (95 bytes), annotated:

```text
54444546                                            "TDEF"
01000000                                            encoding version 1
01000000                                            schemaVersion 1
0f000000 6578616d706c652e6d696e696d616c            "example.minimal" (15 bytes)
01000000 00000000                                   themeVersion 1
ffffffff                                            background #ffffffff
02000000                                            2 rules
03 01 00 01 000000ff 000000000000f03f 000000000000f03f    level 3, point, no fill, stroke #000000ff, width 1.0, radius 1.0
04 00 00 01 000000ff 000000000000f03f 0000000000000000    level 4, unrefined, no fill, stroke #000000ff, width 1.0, radius 0
```

Uninterrupted: `5444454601000000010000000f0000006578616d706c652e6d696e696d616c0100000000000000ffffffff0200000003010001000000ff000000000000f03f000000000000f03f04000001000000ff000000000000f03f0000000000000000`

`DefinitionFingerprint` = `3cc77802c8743f4001813a4db46ba12ed42bc40b815b87b7744d8a77aa23a14a`

THID/1 stream (103 bytes): `54484944010000000f0000006578616d706c652e6d696e696d616c01000000000000003cc77802c8743f4001813a4db46ba12ed42bc40b815b87b7744d8a77aa23a14a0100000019a5958a4ff06406b1c79acd8555ffe6148b5769fd9c0412e30f6af9be58b409`

StyleToken = `theme-style/1/4e033ba56de76947e8412569a4e577a29cd3fc05fa88274d28af570915446104`

**THM-V2 … V4 — built-in themes (ResolverVersion 1).**

| ID | ThemeId | Version | TDEF/1 length | DefinitionFingerprint | StyleToken |
|---|---|---|---|---|---|
| THM-V2 | `builtin.neutral` | 1 | 1014 | `32ce4de608a1db80835aa742cf405e46a76c392e0c3eb6d20181116c4529f214` | `theme-style/1/450b92e0a5d47504b5434bd6e137e479b3547504347e40cf0bb2f3f01069ff78` |
| THM-V3 | `builtin.natural-geography` | 1 | 1024 | `045577d51248233977e0b91f83899ec2ba4139cfb32aad54c6de3e2a2fc1e797` | `theme-style/1/cc2a9efe9de8c43d9b0f367d3cf5efd332ebc33bbfc925ea9733d104b7789aa4` |
| THM-V4 | `builtin.fantasy-cartography` | 1 | 1026 | `02145c7865450b230f42636a3f95f2698542bdadd459741d4832942dea906cd2` | `theme-style/1/67c29bfe80612943f0a5361ad0388f45993e8e2f4c419c2495c0e5415cd5e81d` |

**THM-V5 … V8 — sensitivity relations** (each vector is the THM-V1 definition with exactly one change):

| ID | Change vs THM-V1 | Required relation | Pinned values |
|---|---|---|---|
| THM-V5 | rule array reversed; object member order changed | TDEF/1 bytes, DefinitionFingerprint and StyleToken **equal** THM-V1 | — |
| THM-V5b | `displayName` → `"Renamed Minimal"` | all three **equal** THM-V1 (metadata is not identity) | — |
| THM-V6 | `background.fill` → `#fefefeff` | fingerprint and token **differ** from THM-V1 | `4144f097c359e1fc6197f514bb7e2b119b84a2efb3ffacf4e7d2835544dfeb2c`; `theme-style/1/35e5181561e3470e775775e96821e99fa722af5d3d1c9333d9ee5488bd8077b4` |
| THM-V7 | `themeVersion` → `2` | both **differ** from THM-V1 | `275c4b190f92382382608e77b7afb1e104ce7dc7b58b69e5b88d81866be25fed`; `theme-style/1/3343cbec70546a3cc9fbfd9d81b9c6ffb190e8184b3b84d3d62d7e9a280dbde8` |
| THM-V8 | ResolverVersion → `2` | DefinitionFingerprint **equal** THM-V1; StyleToken **differs** | token `theme-style/1/f893f61df9cea6dd03d71bcab8b6d34127d72c9c017cf14589a0ffa464684bea` |

THM-V7 is the canonical ThemeVersion-only case: its definition differs from THM-V1 in exactly one integer, so all resolved `SceneStyle` values and the background token stay identical while the two fingerprints and the StyleToken move. Its rebuild consequence is fixed in §13.1 and verified by THM-TVO1 (§7.10); it must not be read as evidence of a visual or Domain change (R2-04).

### 8.9 Vectors that cross into the Presentation context and the scene (valid against DESIGN-SCENE r8 as published)

**Background items** — token and the item's `SceneContentFingerprint` (DESIGN-SCENE §5.6, kind 16):

| ID | Theme | Token | SceneContentFingerprint |
|---|---|---|---|
| THM-BG1 | Neutral | `theme-background/1/e8e9ebff` | `efe78052eb0047a118e7bdd055f15f2fedbccf4e2127cf37033af46738961d24` |
| THM-BG2 | Natural Geography | `theme-background/1/dfeaf0ff` | `456a61c0901d62fbdaa6e6c115f9581b2d226d0d408d350b0ef42b671d5862e1` |
| THM-BG3 | Fantasy Cartography | `theme-background/1/efe3c8ff` | `4baa355f4cb07b6afa12ae21d9e9617ba149b70882da41b7effc9914fa6cc35d` |

**Context identity** — the SCID-V1 base context (DESIGN-SCENE §15.2) with its `StyleToken` member replaced by each built-in token; `ViewportGeneration` 7 and 8:

| ID | Theme | SceneContentIdentity (same for generations 7 and 8) | ContextFingerprint, generation 7 | ContextFingerprint, generation 8 |
|---|---|---|---|---|
| THM-CTX1 | Neutral | `453a785991fd22c7f8d5ab9f5d196b913710c749c913131f8a60087603b4c5bd` | `b2748faa4f637a76ffaa2fc897ff99838231829a265a699a442db2468d9af36e` | `dd6b6e14edc76c43f7317c253709bec9e293c39e5b64ca724bb48dfa99bf2187` |
| THM-CTX2 | Natural Geography | `be09d23c08c2707b869c6eb5624f2c4ca3758f8f6e886d340d9d15e34d8ccedf` | `1b8cb2ed558808d86679ae26b26ab31b5a932309503de9f2d9f2f0c74bef3968` | `23b2497f8aa7ce990c78d777a39506c3f9e919b34253f6cf2db29467d086d8e5` |
| THM-CTX3 | Fantasy Cartography | `ac1bebbc5fdda0a0c1dce34fc730b2106d1eecc2abbca840a846767e9e6d467f` | `0162919d07de405c6dad265fd0de2dcead5d4298149fb52196e1e0b0062b49a3` | `71c157b22b3b6bb138b04de641248a2d14a011faa844bf5f6099981612cb5a8c` |

Reading: each theme changes the SceneContentIdentity (static content rebuilds once on a theme switch) and the ContextFingerprint; a viewport-generation change alters only the ContextFingerprint while the SceneContentIdentity is unchanged (baseline scenario 16 with a theme active, SCN-033 semantics).

**Item styles** — the same geometry under different themes (SCN-V3 line for lines; a point at (0, 0) for points):

| ID | Theme | Semantic / kind | Resolved `SceneStyle` (fill · stroke · width · radius) | SceneContentFingerprint |
|---|---|---|---|---|
| THM-ITM1 | Neutral | `watercourse.river` / line | none · `#7a8a99ff` · 1.0 · 0 | `236415f033d20eaec214bd0a7e3d307855fb517e93ccd6c82e1f54350d16a09a` |
| THM-ITM2 | Natural Geography | `watercourse.river` / line | none · `#6f9dc8ff` · 1.2 · 0 | `ae3fa4c2e83f81b2fd22f54f18ff6070d1e5491cda64d3858bd7c65d70641abe` |
| THM-ITM3 | Fantasy Cartography | `watercourse.river` / line | none · `#4f7fa8ff` · 1.5 · 0 | `3d59eb8af9a62e86d4a858491780ba7167749f953bad9f675310d0f82edfb52b` |
| THM-ITM4 | Neutral | `unknown` / point | none · `#6b7075ff` · 0.5 · 1.5 (level 3) | `73e900307fdd6a5c00c5398e03dbf52653b2cb6acb1960e417d0da16fff154be` |
| THM-ITM5 | Fantasy Cartography | `settlement.settlement` / point | none · `#7a1f1fff` · 1.0 · 3.0 (level 1, refined) | `1040fda1eba967a3975dc6f42fa8613b96ef434b709c9f191128d24ccb34d197` |

## 9. Theme Catalog

- The catalog is built once at composition from the built-in source: every definition is loaded and validated (§7.7); admitted definitions are exposed as immutable entries (ThemeId, themeVersion, DefinitionFingerprint, displayName, the validated definition). Enumeration order is ThemeId ordinal.
- **Origin policy (V1):** only definitions delivered by the built-in source are admitted, and only ThemeIds in the reserved `builtin` namespace (`builtin.<name>`). Anything else is rejected with `theme_catalog_origin_not_allowed`. A second definition with an admitted ThemeId is rejected with `theme_catalog_duplicate_id`.
- A definition that fails validation is excluded and recorded as a catalog diagnostic; it is never selectable and never rendered.
- **Default theme:** `ThemeCatalog.DefaultThemeId = "builtin.neutral"`. The catalog fails closed at construction if the default theme is missing or invalid (there would be no valid fallback); any other invalid built-in is excluded with a diagnostic and the application continues.
- **Built-in evolution invariants:** a built-in ThemeId is permanent — it is never renamed (a renamed theme is a new ThemeId, and the old one must remain resolvable or selections degrade visibly per §11.4). A definition's `themeVersion` is bumped whenever its output-affecting content changes; it may also be bumped on its own under the version-identity policy of §8.5. The conformance corpus pins the `(ThemeId, themeVersion, DefinitionFingerprint, StyleToken)` quadruple of every built-in, so a content change cannot land without re-pinning the vectors — which is where the version bump is enforced in review. A ThemeVersion-only bump likewise requires re-pinning, because the identity changes even though no style value does (THM-V7, §13.1).

## 10. Feature Rule Matching and Resolver

### 10.1 Resolver contract

```text
Resolve(ThemeDefinition definition, PresentationSemantic semantic, GeometryKind kind) → ThemeResolution
ThemeResolution = { SceneStyle style, IReadOnlyList<Diagnostic> diagnostics, string resolutionFingerprint }
```

- **Pure function.** Same arguments ⇒ same output, always. It takes no catalog, context, service, clock, culture or environment; it reads no database, file, UI or renderer; it mutates nothing; its output is immutable.
- **Inputs:** the pre-validated definition, the semantic (one of the twelve, or `unknown`) and the kind. V1 has no attribute conditions and no scale context (R1-05).
- **Output `style`:** the four `SceneStyle` fields, valid by construction (§7.4), directly constructible into a SCENE `SceneStyle` without further validation.
- **`resolutionFingerprint`:** lowercase hex of the **full 256-bit SHA-256** over the byte-exact `THRF/1` stream specified in §10.4. The V0.2 `string(resolverVersion)` wording is withdrawn: `resolverVersion` is an integer and is encoded as `i32 LE`, never converted to text. This value is a determinism-proof and diagnostics token. It is **not** a cache key and not a scene identity.
- A resolver failure can only be a defect (the definition was admitted and the function is total); it fails the projection result as a whole (DESIGN-SCENE §5.9) — no partial scene, no substituted style.

### 10.2 Matching order (fixed)

For an item with semantic `S` and kind `K`:

| Level | Candidates | Within the level |
|---|---|---|
| 1 — exact semantic | rules with `match.semantic == S` (not for `unknown`) | refined `geometryKind == K` beats unrefined |
| 2 — semantic category | rules with `match.category == category(S)` (not for `unknown`) | refined `geometryKind == K` beats unrefined |
| 3 — geometry-kind default | the rule with `match == {geometryKind: K}` | unique (S1–S3) |
| 4 — theme default | the rule with `match == {}` | unique (S1) |

The first level that contains a matching rule wins; lower levels are not consulted. Level 4 always exists (S1). A point item never reaches level 4 (S2 guarantees level 3). No attribute or scale conditions exist in V1.

### 10.3 Resolver output is SCENE-valid by construction

§7.4 guarantees it syntactically; the conformance run verifies it for all 13 × 3 (semantic, kind) pairs of each built-in. Stroke rendering follows the SCENE V1 contract (round joins and caps); themes declare no dash, miter or halo. Any stroke vocabulary beyond the half-width ink model is a SCENE schema change first and a theme schema version second.

### 10.4 ResolutionFingerprint encoding — `THRF/1` (R2-01)

`ResolutionFingerprint = lowercaseHex(SHA-256(EncodeTHRF(...)))`. The digest is the complete 32-byte SHA-256 value, rendered as 64 lowercase ASCII hex digits; no truncation and no alternate digest. Every byte fed to SHA-256 is determined by the following table. The field order is fixed; no implementation may reorder, omit, insert or re-encode a field.

| # | Field | Encoding | Value in the fixed vectors |
|---|---|---|---|
| 1 | domain header | 4 raw ASCII bytes `T`, `H`, `R`, `F` | `54485246` |
| 2 | encoding version | `i32 LE` = `1` | `01000000` |
| 3 | `resolverVersion` | `i32 LE` signed two's-complement; the integer itself, **not** a decimal string | `01000000` for version 1 |
| 4 | `semantic` | string per §8.2: `[i32 LE UTF-8 byte count][strict UTF-8 bytes]`, count 1 … 65 535, no normalization, no case folding; `unknown` is encoded literally | `11000000` + 17 bytes for `watercourse.river`; `07000000` + 7 bytes for `unknown` |
| 5 | `kind` | exactly one raw `u8`, fixed mapping: `point = 1`, `line = 2`, `polygon = 3` | `02` / `01` |
| 6 | `DefinitionFingerprint` | the 32 raw digest bytes of `TDEF/1` (§8.3), not hex text | `3cc77802…a14a` |
| 7 | resolved `style` | the §8.2 / DESIGN-SCENE §5.6 style block: `u8 fillPresent [+RGBA]`, `u8 strokePresent [+RGBA]`, `binary64 LE strokeWidth`, `binary64 LE markerRadius`; all four fields always present, absent dimensions are `+0.0`, `-0.0` normalized to `+0.0` | 22 bytes in both vectors |

**Prohibited:** language-default object serialization, implicit integer-to-string conversion, culture-sensitive formatting, platform-native byte order, Unicode normalization, JSON text of the style, uppercase hex, and hex encoding of `DefinitionFingerprint` before hashing. The `kind` numbers are the same fixed values used by TDEF/1's kind refinement (§8.3) and DESIGN-SCENE §5.6's kind tags; they are constants of this contract, not enum ordinals supplied by a runtime.

**Pinned vectors.** Two complete vectors are published in `DESIGN-THEME-conformance-vectors-v1.json` under `resolutionFingerprintVectors` and executed by `verify_theme_conformance.py` (§7.10):

| ID | Definition | semantic / kind | ResolverVersion | Stream length | ResolutionFingerprint |
|---|---|---|---:|---:|---|
| THM-RF1 | THM-V1 minimal | `watercourse.river` / line | 1 | 88 | `d1d7b67dc13087e2626762474efd2702b7e9f3b48959e523c3112f731ae27eec` |
| THM-RF2 | THM-V1 minimal | `unknown` / point | 1 | 78 | `67b6a8e95e26f130bb09cad486be8b0b2a8c7170984f5fcfd4f38cf135471573` |

Each vector records every field's encoded bytes, the uninterrupted stream hex and the final digest. The verifier re-derives the style from the pinned definition, re-encodes all seven fields, checks each declared field encoding, re-assembles the stream from the **declared bytes**, hashes those bytes and compares with both the declared stream and the pinned digest. It therefore proves the published fingerprint, not merely the presence of a document field. Because `DefinitionFingerprint` is an input (§8.5, §8.3), a ThemeVersion-only change also changes `ResolutionFingerprint` while leaving the resolved style bytes unchanged (R2-04, §13.1).

## 11. Map Theme Selection (R1-01)

### 11.1 What is persisted

Exactly one value per Map: the **ThemeId**.

```text
MapThemeSelection = ( MapId, ThemeId? )        // persisted (Application); null = no selection
```

- Not persisted, ever: StyleToken, ResolverVersion, DefinitionFingerprint, EffectiveOverrideFingerprint, resolved styles, background tokens. All are derived by Presentation when the context is built.
- Selection is per Map. There is no Project default, inheritance or override (baseline §2.1). Changing Map A never touches Map B's row or context.
- Selection is Presentation Configuration, not Domain state: no Domain Command, no revision, no undo/redo entry, no write to any `core_*` table.

### 11.2 Derived values (Presentation, at context construction)

```text
EffectiveThemeId(selection)  = selection.ThemeId ?? "builtin.neutral"          // absent → Neutral
ThemeDefinition              = Catalog.Resolve(EffectiveThemeId)  or  unresolved
StyleToken                   = DeriveStyleToken(definition, ResolverVersion, overrideFingerprint)
background token             = DeriveBackgroundToken(definition)
```

`PresentationContextFactory` is the single place where `StyleToken` is derived. It takes the resolved theme and derives the token itself; there is no production API that accepts a StyleToken string for a themed context, so a context whose token claims one theme while its items are styled with another cannot be constructed. The request carries the same resolved definition as its immutable style input (§5.4).

### 11.3 A definition update never loses a selection

Because only the ThemeId is stored, a definition update — new `themeVersion`, changed colors, a re-published file with different formatting — leaves every stored selection valid: on the next context construction the ThemeId resolves to the current definition and the token is derived anew. Users keep their chosen theme; an identity change triggers one rebuild under the single `SceneContentIdentity` rule (§13.1), after which the currently resolved appearance is shown. A ThemeVersion-only rebuild has byte-identical visuals by the R2-04 policy; a formatting-only update (THM-V5b) changes no identity and issues no request. This is the property R1-01 requires; vectors THM-V6/V7 show the token moving with the definition while THM-V2 … V4 show the ThemeId staying fixed.

### 11.4 Stored ThemeId that cannot be resolved

If the stored ThemeId is not in the catalog (for example a built-in removed by an application update), Presentation resolves the **Neutral default** and reports `theme_selection_unresolved(<themeId>)`. The stored row is left untouched — the system never rewrites a user's choice — and the UI shows the saved id as unavailable with Neutral being presented (§13.2). If the theme returns in a later version, the selection resumes automatically.

### 11.5 Use cases (Application; names illustrative)

| Use case | Behaviour |
|---|---|
| `GetMapThemeSelection(mapId)` | Returns `(mapId, themeId?)`; absent row ⇒ no selection. Read failure is a typed failure (never silently "no selection"). |
| `SetMapThemeSelection(mapId, themeId)` | Validates the map belongs to the open project through the existing validated Application read path; applies the storage-sanity rule (§5.3) → `theme_selection_id_invalid` otherwise; upserts the row in one statement under `SqliteConnectionAccess.Execute`. Writing the value already stored is a no-op success. Storage failure ⇒ typed failure, selection unchanged. |
| On Map creation | No selection is written: a new Map has no row and therefore uses Neutral (R1-06). |
| On Map removal | V1 has no map-removal use case. When one is added it must delete the selection row through the Application store; an orphaned row is inert (nothing resolves it) and harmless. |

The ThemeId existence check is **not** part of `Set`: Application cannot know the catalog. The Desktop offers only catalog-admitted themes; a direct caller passing an unknown id stores a selection that resolves to Neutral with a diagnostic (§11.4).

## 12. Application Schema Lifecycle (R1-08)

### 12.1 Storage

An Application-owned table in the project SQLite database (the only durable store the application has; a sidecar file or the global `SettingsDocument` would create a second persistence mechanism for per-Map state):

```sql
-- Application schema step 1 (version 0 → 1); one transaction
CREATE TABLE IF NOT EXISTS app_map_theme_selection (
    map_id   TEXT NOT NULL PRIMARY KEY CHECK (length(map_id) = 36),
    theme_id TEXT NOT NULL CHECK (length(theme_id) BETWEEN 1 AND 64)
);
INSERT OR REPLACE INTO wv_bootstrap_metadata (key, value) VALUES ('application_schema_version', '1');
```

- `map_id`: lowercase `Guid.ToString("D")` (36 characters) — the repository convention (§2 fact 14). `theme_id`: the ThemeId text as supplied after the sanity rule.
- No foreign key into `core_map`: presentation configuration must not couple the Application schema to the Domain schema, and DDL order, migrations and integrity checks of the two authorities stay independent. The association is by value; the `Set` use case verifies existence (§11.5).
- Table namespace: `core_*` = Core Domain (EF migrations), `wv_bootstrap_metadata` = package bootstrap, `app_*` = Application-owned.
- The table is not part of the EF Core model and never enters a Domain migration or model snapshot.

### 12.2 Application schema version (R2-02)

- **Where:** a single key `application_schema_version` in the existing package-level ledger `wv_bootstrap_metadata`, value = the version as canonical decimal integer TEXT (the same ledger and the same storage discipline as `database_format_version`). No new version table — the ledger already exists for package-level metadata (§2 fact 12).
- **Canonical version text (normative):** the complete TEXT value must match `0` or `[1-9][0-9]*` — ASCII digits only, no sign, no leading zero except the single digit `0`, no empty string, no leading or trailing Unicode whitespace, no thousands separators, no fraction/exponent form, no full-width or non-ASCII decimal digits, no embedded NUL or control character. The value is examined **as stored**; it is never trimmed, trimmed-then-parsed, normalized or repaired. Grammar membership is decided by ordinal character inspection, not by a locale- or `NumberStyles`-dependent parse.
- **Current version:** `ApplicationSchemaVersion.Current = 1`, an Application constant beside `ProjectPackageFormat.SupportedDatabaseFormatVersion`. It is independent of the database *format* version: an additive, non-authoritative table does not change package compatibility and does not bump `database_format_version`.
- **Four-way classification (must be performed before any comparison or DDL):**

  | Condition | Interpretation | Outcome |
  |---|---|---|
  | The key is genuinely absent from the ledger | version `0` (a package created before any Application-owned schema existed) | Valid; upgraded on the write paths (§12.3) |
  | Canonical text whose numeric value is `0 … Current` | that version | Valid; `0` upgrades, `Current` is already current |
  | Canonical text whose numeric value is `> Current` | written by a newer application | Fail closed with `PackageIssueCode.ApplicationSchemaUnsupported` |
  | Any TEXT value that is not canonical version text (negative, `+1`, `01`, `1.0`, `1e0`, whitespace, empty, non-decimal characters, non-ASCII digits, control characters) | illegal value, **not** version `0` | Fail closed with `PackageIssueCode.ApplicationSchemaVersionInvalid` |

  A key that exists with an empty value is an illegal value; only a missing key is version `0`. Comparison against `Current` must be overflow-safe: compare ASCII digit count first and then ordinal text; do not parse into a bounded integer that can overflow. An arbitrarily long canonical digit string is a legal value and is therefore classified as newer-than-supported, never as malformed.
- **Ownership:** Application defines the policy (the current version constant, the canonical grammar, the four-way classification and the typed results); Infrastructure owns the SQL of each step (`SqliteApplicationSchema`, sibling of `SqliteBootstrapSchema`) and executes it. This mirrors the bootstrap split exactly.

### 12.3 DDL initialization responsibility and sequencing

| Path | Sequence | Writes? |
|---|---|---|
| Validate (read-only, `ProjectPackageValidator`) | integrity check → bootstrap metadata validation → **read and classify** `application_schema_version`: illegal ⇒ fail (`ApplicationSchemaVersionInvalid`); canonical `> Current` ⇒ fail (`ApplicationSchemaUnsupported`); canonical `≤ Current` ⇒ valid (upgraded on open) | no |
| Open (`OpenProjectUseCase`) | integrity check → bootstrap metadata validation → **classify, then ensure Application schema is current** → session | yes, only after classification succeeded |
| Create (`CreateProjectUseCase`) | bootstrap metadata initialization → **ensure Application schema is current** → session | yes |

"Ensure current" first performs §12.2 classification. An illegal value aborts before any step is read or executed, and the stored value is never repaired, overwritten or downgraded. Only an absent key (version `0`) or a canonical value `0 … Current` proceeds to apply steps `found+1 … Current` in order, each step as one transaction under the single `SqliteConnectionAccess.Execute` critical section: the step's DDL and the version-key upsert commit together or not at all. A package database is opened by one connection; no concurrent openers exist in the single-user model. The step is independent of, and idempotent with respect to, the Core Domain EF migrations (`ApplyCoreDomainMigrationsOnce`): the two mechanisms touch disjoint tables.

### 12.4 Failure behaviour

| Condition | Behaviour |
|---|---|
| Key absent | Valid version `0`; the write paths apply step 1. No diagnostic. |
| Canonical `0 … Current` | Valid; no upgrade needed at `Current`, otherwise steps are applied in order. No diagnostic. |
| Canonical version `> Current` (database written by a newer application) | Package open **fails closed** with a typed issue (`PackageIssueCode.ApplicationSchemaUnsupported`); no Map opens; nothing is downgraded. Same policy as `DatabaseFormatUnsupported` and as the unknown-EF-migration refusal (§2 fact 13). |
| Illegal version text (R2-02) | Package open and read-only validation **fail closed** with the stable typed issue `PackageIssueCode.ApplicationSchemaVersionInvalid`. No upgrade runs, no Map opens, nothing is auto-corrected, rewritten or treated as version `0`. The diagnostic identifies the ledger key and the failing condition but never logs map content. |
| A step fails (SQL error, I/O error) | The step's transaction rolls back; package open fails with `ApplicationSchemaApplyFailed`; the version key is unchanged; no partial schema. |
| Application schema current but a later Domain migration fails | Package open fails; the Application table and version key already written are harmless (idempotent DDL) and are reused on the next open. |

**No degraded mode.** If the schema cannot be ensured, the package does not open. This includes an illegal version value: fail-closed means the package is refused, not silently repaired to `0`, not upgraded, and not overwritten with `Current`. A "theme-less degraded open" would be a second code path that hides a storage failure which, in the same database file, would equally break Domain writes; the repository's fail-closed discipline (AF-02 staged validation, CD-01-F1) forbids masking it. Consequently the question "may a Map open in degraded mode" has two answers: **schema failure (including illegal version text)** — no, the package never opens; **unresolvable saved ThemeId** — yes, the Map opens normally with Neutral and a visible diagnostic (§11.4), because selection data is non-authoritative and must never block opening a Map. A selection **read** failure (not "absent") is a failure: the workspace reports it through the existing failure state with retry; it is never reported as "no selection".

### 12.5 Version upgrade

Steps are an ordered list in Infrastructure; step *N* upgrades from *N − 1* to *N* and is the only place that may change Application-owned tables. V1 contains one step. A future version adds a step; there are no down-migrations (a downgrade is refused by the newer-version rule). No migration framework is introduced: the mechanism is one version key and a list of SQL scripts.

## 13. Theme Switching, Neutral Identity and Failure Handling (R1-06, R1-07)

### 13.1 Neutral identity (R1-06)

| Question | Answer |
|---|---|
| Do "no selection" and "explicit Neutral" have the same effective identity? | **Yes.** `EffectiveThemeId` maps an absent selection to `builtin.neutral`; both therefore use the same definition and derive the same StyleToken (THM-V2). |
| Default for a new Map | **Neutral.** No row is written at creation. This is a fixed system fallback, not a Project-configurable default. |
| May the user select Neutral explicitly? | **Yes.** It writes the row with `builtin.neutral`. The effective theme and token are unchanged, so by SCENE rule S1 **no scene request is issued** — no pointless rebuild. |
| Recorded difference | The row distinguishes "unset" from "explicit Neutral" (the UI shows "(default)" vs the chosen name); presentation is identical. |

**No meaningless rebuilds.** A scene request is issued iff the desired `SceneContentIdentity` differs from the published one or the latest in-flight request (SCENE rule S1). With identity defined on the validated model: selecting the already-selected theme, selecting Neutral on an unset Map, a definition update that changes only `displayName` (THM-V5b), or re-opening a project all leave the token unchanged and issue no theme-driven request.

**ThemeVersion-only change (R2-04) — the one deliberate rebuild with identical visuals.** A ThemeVersion-only bump is *not* in the no-rebuild list above: by the §8.5 version-identity policy it changes `DefinitionFingerprint` and `StyleToken`, therefore changes `SceneContentIdentity`, therefore issues exactly **one** scene request and rebuilds the Scene Snapshot. This is a presentation-only rebuild: every resolved `SceneStyle` and the background token are byte-identical to the previous version (THM-V7 vs THM-V1), and no Domain object, geometry, Geometry Asset, revision, cursor, history entry or World State changes. The old complete snapshot stays published until the new one passes validation and publishes atomically (§13.3); theme switching behaviour and the Snapshot consistency guarantees are unchanged. There is no second rule saying "only a visual change rebuilds": the single rule is `SceneContentIdentity` change, and `themeVersion` is a declared identity input. Material style changes behave the same way through THM-V6. A `displayName`-only change (THM-V5b) and a ThemeVersion-only change (THM-V7) are therefore deliberately different cases.

### 13.2 Saved selection versus presented theme (R1-07)

Two different states, never conflated:

- **Saved selection** — durable, Application-owned: the stored ThemeId, or none.
- **Presented theme** — transient: the theme of the snapshot that is currently published. It is read from the published snapshot's own context (`SceneSnapshot.Context.StyleToken`), identified through the catalog (`ThemeCatalog.IdentifyStyleToken`), and is **never inferred from the saved selection**.

Per open Map workspace the Desktop keeps a small non-persisted state:

```text
SavedThemeId      : ThemeId?          from Application
EffectiveThemeId  : ThemeId           saved ?? builtin.neutral; Neutral when unresolved
DesiredToken      : StyleToken        derived from the effective theme at the last context build
PresentedToken    : StyleToken?       published snapshot's context token for the current semantic identity (none = no snapshot)
LastRequest       : None | InFlight | Failed(code)
```

| Status (derived) | Condition | UI shows |
|---|---|---|
| `Synchronized` | `PresentedToken == DesiredToken` | saved selection = presented theme |
| `Applying` | tokens differ, request in flight or about to be issued | "applying <effective>…", still drawing the previous complete snapshot |
| `Failed` | tokens differ, last request for `DesiredToken` failed | "could not apply <effective>; showing <presented>" + **Retry**; with no snapshot at all, the existing open-failure overlay with Retry |
| `Unresolved` (orthogonal) | saved ThemeId not in the catalog | warning "saved theme <id> is unavailable; showing Neutral" |

The UI must never claim the new theme is shown before its snapshot has published.

### 13.3 Switching flow

1. The user picks a theme from the catalog-admitted list for the open Map.
2. Application `SetMapThemeSelection(mapId, themeId)` validates and commits the row (no Domain call anywhere).
3. The workspace rebuilds the effective theme and derives the new `DesiredToken` (Presentation).
4. If `DesiredToken` equals the presented token: nothing further happens (§13.1).
5. Otherwise the semantic identity (Map, Branch, RootHistory, HistoricalTime) is unchanged, so this is an in-place refresh, not a context switch (M1 Profile §6.4): the new `SceneContentIdentity` differs and exactly one scene request is issued. The projection re-resolves every item; the background result re-derives its token (§14).
6. Assembly validates both results against the new ContextFingerprint; publication is atomic. **The previous (old-theme) snapshot stays displayed, complete and unmixed, until the new one passes all checks.**
7. Failure at step 5–6: status `Failed`; the saved selection remains committed (it is the user's choice); Retry re-issues the request for the same desired context (rule S1 permits it: the desired identity differs from the published one and no request is in flight). No automatic retry loop; choosing another theme supersedes.
8. Failure at step 2: the selection is unchanged, the UI reports the storage failure, presentation continues unchanged.

Retry is user-triggered and re-uses the ordinary content-refresh path; no new mechanism is introduced (PRA-01 §5.4: retry is controlled by the coordinator, never by a render callback).

### 13.4 Rapid switching and no-mixing guarantees

A → B → C in quick succession: the request for B is superseded by C (latest-request-wins); if B completes before C is requested it publishes as a complete B snapshot and C then replaces it; otherwise A stays until C publishes. **Different themes are never mixed in one snapshot**, guaranteed by four independent properties:

1. One StyleToken per context; the token is derived in one place from one definition (§11.2).
2. The background result and the content result must both be stamped with the request's ContextFingerprint (DESIGN-SCENE §6.1, S3).
3. Each item's style comes from the request's single resolved definition.
4. Publication is one atomic reference exchange of a complete snapshot (PRA-01 §6.2).

### 13.5 Non-events of a switch

No Domain object, geometry, revision, cursor or history change (THM-004 … 006); no Domain Command (THM-007); no undo/redo entry (THM-008); no effect on any other Map (THM-003); no user confirmation and no preview state (baseline §2.2).

## 14. Background Integration

The background is presentation-only (`BlankBackgroundItem`). DESIGN-SCENE §5.6 encodes its body as a length-prefixed UTF-8 token with no style block, and the renderer maps tokens to colors; the theme therefore supplies a token:

- Token grammar: `theme-background/1/<rrggbbaa>` — ASCII, 8 lowercase hex digits, derived from the validated `background.fill` (alpha always `ff`, §7.2).
- Renderer interpretation: an exact-grammar match parses to `SKColor(r, g, b, a)`; anything else falls back to the existing neutral constant. Tokens are produced only from catalog-validated definitions, so the fallback is defense, not behavior. No legacy-token compatibility branch is added: `builtin-neutral-background/v1` is simply no longer produced (plan.md §2.3); it remains valid as the SCN-V2 test constant.
- Neutral's background `#e8e9ebff` equals today's renderer constant `SKColor(0xE8, 0xE9, 0xEB)`, so an unset Map looks exactly as it does now.
- `BlankBackgroundItem.ItemId` stays `scene.item.background.neutral.v1` — an identity constant (DESIGN-SCENE §5.1) whose precise semantics are fixed in §14.1; its **content fingerprint** follows the token (THM-BG1 … 3).
- The token is derived by whoever produces the background item from the request's resolved definition, on every assembler path — one derivation function. With the theme package integrated, the M1 literal `BuiltinNeutralStyle/v1` and `builtin-neutral-background/v1` are no longer produced by production code; existing pinned context vectors remain valid because they pin constructed contexts (§20 C-4, C-2).

### 14.1 Identity semantics of `scene.item.background.neutral.v1` (R2-03)

The string `scene.item.background.neutral.v1` is a stable **background Item type identity**: the hand-assigned presentation-only item constant by which the background layer identifies this kind of item (DESIGN-SCENE §5.1). It is **not**:

- a Neutral theme identity (it is used unchanged by `builtin.neutral`, `builtin.natural-geography` and `builtin.fantasy-cartography`);
- a statement of background visual semantics, a color, or a promise of a "neutral" appearance;
- a theme selection, a StyleToken, or a persistence value.

The literal word `neutral` is part of the historical constant name and carries no theme meaning in V0.3. Theme background presentation is determined **only** by the Theme Definition's `background.fill` through the background token and the Presentation Resolution path (§8.6, §14). Consequently the **same ItemId resolves to different visual presentations under different themes**: THM-BG1 … 3 pin three distinct background tokens and three distinct `SceneContentFingerprint` values for that one ItemId. Identity and presentation are separate values; no consumer may infer the theme or color from the ItemId.

This contract does **not** modify DESIGN-SCENE or its ItemId system. DESIGN-SCENE §5.1 states that presentation-only items keep explicit hand-assigned constant IDs of the `scene.item.*.v1` form, which is compatible with the type-identity reading; it does not yet explicitly say that such constants are theme-agnostic. Ratification by the DESIGN-SCENE contract owner is therefore an **explicit OPEN coordination item C-13** (§20). No coordination is presumed complete and no DESIGN-SCENE text is changed here. If the owner determines the constant is bound to Neutral visual semantics, this contract must be revised; it must not be assumed that the conflict does not exist.

## 15. Built-in Themes

The three built-ins are ordinary definitions under the identical schema, catalog, resolver and rendering path; they differ only in values. Normative artifacts: `theme-builtins/*.theme.json` (22 rules each: 18 semantic rules covering all twelve registry types and their kinds, three geometry-kind defaults, one theme default).

| | Neutral | Natural Geography | Fantasy Cartography |
|---|---|---|---|
| ThemeId | `builtin.neutral` | `builtin.natural-geography` | `builtin.fantasy-cartography` |
| Purpose | clear geometry, neutral fills, diagnostics | natural-color terrain, water, vegetation | traditional fantasy-map tone |
| Background | `#e8e9ebff` (today's renderer constant) | `#dfeaf0ff` | `#efe3c8ff` |
| Landmass fill / stroke | `#d9dbdfff` / `#9aa0a6ff` | `#e8e4d8ff` / `#8a9a7bff` | `#e6d7b0ff` / `#6d5a3cff` |
| River stroke / width | `#7a8a99ff` / 1.0 | `#6f9dc8ff` / 1.2 | `#4f7fa8ff` / 1.5 |
| Lake fill | `#ccd5ddff` | `#bcd6e8ff` | `#a9c6dcff` |
| Mountain range (area / ridge) | `#cfd3d7ff` / `#7d8388ff` | `#cdbfa8ff` / `#8a7a62ff` | `#cdb98cff` / `#5f4a2aff` |
| Peak marker radius | 1.5 | 2.0 | 2.5 |
| Settlement marker radius | 2.5 | 2.5 | 3.0 |
| Road stroke / width | `#8a9096ff` / 0.8 | `#b0926bff` / 0.8 | `#8a6d4aff` / 1.0 |
| Political boundary | outline `#a06a5aff` / 1.0 | outline `#b08a7aff` / 0.6 | outline `#9c5a44ff` / 1.2 |
| Terrain region fill (alpha cc) | `#d5dad5ff` | `#dce8d4cc` | `#a8b884cc` |
| Theme default stroke / width | `#6b7075ff` / 1.0 | `#5b6770ff` / 0.8 | `#4a3826ff` / 1.0 |

All dimensions are map-space units — a SCENE V1 property (symbols scale with zoom; constant-screen sizing is deferred there). Within the SCENE V1 style vocabulary the three themes are distinguished by palette, stroke widths and marker radii; Fantasy Cartography's symbol character (baseline §13) becomes expressible when the Scene schema gains symbol items (§7.9).

## 16. V1 Implementation Boundary

In scope for the future implementation package:

1. Presentation `Themes` namespace: definition model and validator (Schema V1), semantic catalog and mapper, resolver, `TDEF/1`/`THID/1` encoders, token derivation, `PresentationContextFactory` integration, catalog.
2. `IThemeDefinitionSource` port and the composition-root implementation delivering the three embedded built-ins.
3. Application: `MapThemeSelection`, `ApplicationSchemaVersion`, the store port, the `Get`/`Set` use cases, the two new `PackageIssueCode` members, the package-open/validate integration.
4. Infrastructure: `SqliteMapThemeSelectionStore`, `SqliteApplicationSchema` (one step).
5. Projection integration: per-item semantic mapping and resolution feeding SCENE `SceneStyle`; background token derivation. **Sequenced after WP-40-B1** (§24).
6. Desktop: theme picker, saved-vs-presented state and Retry (§13.2–13.3); the renderer's background-token interpretation (§14) — the only renderer change.
7. The THM-001 … THM-038 evidence, including every pinned vector on Windows/macOS, Debug/Release.

Out of scope (V1): Theme Editor, theme store, user themes, import/export, scripts, textures/materials, GPU-specific paths, symbols and symbol layout, typography and label layout, LOD/chunking/simplification, layer visibility/opacity/blend, Project-level defaults, Map-level overrides (identity-ready, not built). Extension points are recorded where each capability re-enters (§7.9, §8.4).

## 17. Runtime Diagnostics

Definition- and catalog-rejection codes are listed in §7.8. Runtime diagnostics (typed, stable, bounded, never logging map content):

| Condition | Code | Behaviour |
|---|---|---|
| Projected component whose `type_key` has no semantic catalog entry | `theme_semantic_unknown(<typeKey>)` | Levels 3/4 resolution; scene publishes; diagnostic surfaced |
| Stored ThemeId not in the catalog | `theme_selection_unresolved(<themeId>)` | Neutral presented; row untouched; UI warning |
| ThemeId fails the storage-sanity rule at `Set` | `theme_selection_id_invalid` | Typed rejection; nothing written |
| Selection read failure | `theme_selection_read_failed` | Workspace failure state with retry; never "no selection" |
| Application schema version text is illegal (not `0` or `[1-9][0-9]*`) | `PackageIssueCode.ApplicationSchemaVersionInvalid` | Package open and validation fail closed; no fallback to `0`, no automatic repair or overwrite (R2-02) |
| Application schema newer than supported | `PackageIssueCode.ApplicationSchemaUnsupported` | Package open refused |
| Application schema step failure | `PackageIssueCode.ApplicationSchemaApplyFailed` | Transaction rolled back; package open refused |
| New-theme snapshot could not be built | (request failure of the owning subsystem) | Status `Failed`; previous snapshot retained; Retry offered |

## 18. Platform, Culture and Determinism

- Definitions are embedded resources addressed by logical name; no run-time path parsing; byte-identical on Windows and macOS. Identity is independent of line endings and formatting (§7.6, §8.3).
- All parsing is culture-invariant: JSON numbers by correctly rounded conversion, colors by ordinal hex parsing, the schema version key by `NumberStyles.None` with the invariant culture, string comparisons ordinal. No `CurrentCulture` anywhere in the theme path; culture and time-zone changes cannot alter tokens, fingerprints or styles.
- No Windows-only or macOS-only API, registry or resource type; no distributed system, remote theme service or message infrastructure. The catalog is an immutable in-memory collection; any cache is derived and disposable.
- Resolver, mapper, encoders and the validator are pure functions callable from any thread; the catalog is immutable after construction; selection persistence is the only mutable state and lives behind Application use cases on the single coordinated connection.

## 19. Acceptance Matrix

THM-001 … THM-018 correspond one-to-one, in order, to the eighteen acceptance scenarios of the design baseline §16; THM-019 onward pin the mechanisms introduced by this contract. "Projection" means the WP-40-B1 content projection with theme integration.

| ID | Scenario | Expected |
|---|---|---|
| THM-001 | One Map switches across the three built-in themes | each switch: new StyleToken, one content request, atomic publication |
| THM-002 | Two Maps in one Project select different themes; reopen | selections persist independently and restore |
| THM-003 | Change Map A's theme while Map B is open | Map B's snapshot, token and selection row unchanged |
| THM-004 | Theme switch with Domain state captured | no `core_*` change; Domain fingerprints identical |
| THM-005 | Theme switch with geometry captured | Assets and memberships byte-identical |
| THM-006 | Theme switch with history captured | revision count, cursor and baseline identity unchanged |
| THM-007 | Theme switch | no Domain Command created |
| THM-008 | Theme switch, then undo/redo inspection | stack unchanged; theme absent from the stack |
| THM-009 | Same definition and inputs resolved repeatedly and on both platforms | identical `SceneStyle` and `resolutionFingerprint` |
| THM-010 | Definition content changed | `DefinitionFingerprint` changes (THM-V6); scene rebuilds once |
| THM-011 | `ResolverVersion` bumped, definition unchanged | StyleToken changes (THM-V8) |
| THM-012 | Invalid-definition matrix | every NEG-01 … NEG-44 rejected with its stable code; never selectable |
| THM-013 | Component with an unknown `type_key` projected | deterministic level-3/4 resolution + `theme_semantic_unknown`; scene publishes |
| THM-014 | Missing symbol resource diagnostic | **DEFERRED** with the symbol capability (R1-05; §20 C-11) — no resource references exist in Schema V1 |
| THM-015 | Theme switch while the previous snapshot is displayed | old complete snapshot retained; nothing partial or mixed |
| THM-016 | Theme active: pan, zoom, resize, DPI change | no content request; snapshot and item fingerprints unchanged; frame carries the new generation (THM-CTX1 … 3: same SceneContentIdentity for generations 7 and 8) |
| THM-017 | Same definitions and selection on Windows and macOS | identical tokens, fingerprints, styles and background tokens |
| THM-018 | Architecture test over the theme path | one resolver, one catalog, one rendering path for all three themes; no theme-conditional code outside definition data |
| THM-019 | ThemeId persistence round trip | set → close project → restart → the stored ThemeId is read back verbatim; the token is re-derived and equals THM-V2 … V4 |
| THM-020 | Definition updated after a selection was stored | stored ThemeId still resolves (§11.3); at most one rebuild; a ThemeVersion-only bump rebuilds once with byte-identical appearance (§13.1, R2-04); no selection is lost or rewritten |
| THM-021 | StyleToken is a full 256-bit SHA-256 | 64 lowercase hex digits; grammar, length and case exactly as §8.5; THM-V2 … V4 byte-exact |
| THM-022 | Canonicalization vectors | THM-V1 full TDEF/1 (95 bytes) and THID/1 (103 bytes) streams byte-exact; THM-V5 … V8 relations hold; TOVR/1 constant equals THM-V0 |
| THM-023 | Schema positive set | three built-ins + POS-04 + POS-05 admitted |
| THM-024 | Schema negative set | NEG-01 … NEG-44 and CAT-01/02 rejected, each with its expected code; every code of §7.8 covered |
| THM-025 | Duplicate and ambiguous rules | two default rules, two point kind defaults, two rules with one match key but different bodies, byte-identical rules → `theme_rule_duplicate_match` |
| THM-026 | Neutral identity consistency | unset and explicit Neutral produce the same StyleToken (THM-V2); explicitly selecting Neutral on an unset Map writes the row and issues **no** scene request |
| THM-027 | New Map defaults to Neutral | no selection row written at creation; context token equals THM-V2 |
| THM-028 | Switch failure | candidate fails to build → previous snapshot retained and complete; status `Failed`; UI shows saved ≠ presented; Retry publishes the new theme; no mixing |
| THM-029 | Rapid A → B → C switching | latest-request-wins; every published snapshot is single-theme |
| THM-030 | Unresolvable stored ThemeId | Map opens with Neutral + `theme_selection_unresolved`; row preserved |
| THM-031 | Application / Presentation dependency boundary | architecture test: Application, Domain and Infrastructure reference no presentation project; theme types live only in Presentation and the selection type only in Application |
| THM-032 | Application does not parse StyleToken | no Application source references the token grammar or `BuiltinNeutralStyle`; `Set` accepts any sanity-valid ThemeId |
| THM-033 | Application schema lifecycle | new package → version 1 at creation; existing package without the key → upgraded on open; version 2 → refused; illegal version text → `ApplicationSchemaVersionInvalid`, fail closed with no fallback or repair; injected step failure → rollback, open refused, version unchanged |
| THM-034 | Selection I/O failures | read failure → workspace failure state (never "no selection"); write failure → selection unchanged, presentation unchanged |
| THM-035 | Windows / macOS resource consistency | identical logical resource names; a CRLF/LF-only difference in source files yields identical fingerprints and tokens (conformance self-test S7) |
| THM-036 | Background tokens | THM-BG1 … 3 byte-exact; Neutral background equals the current renderer color; malformed token falls back to neutral |
| THM-037 | Existing pinned vectors unchanged | the context vector `8d59a564…`, SCID-V1 … V4 and SCN-V1 … V3 all pass unchanged (no SCENE or canonicalizer byte changed) |
| THM-038 | Item-level identity | THM-ITM1 … 5: resolved styles and item content fingerprints byte-exact; the same geometry has different content fingerprints under different themes |
| THM-039 | ResolutionFingerprint fixed vectors (R2-01) | THM-RF1 and THM-RF2: all seven field encodings, the uninterrupted `THRF/1` stream and the full 256-bit SHA-256 digest match the pinned values; `resolverVersion` is `i32 LE`, `kind` is `01`/`02`/`03`; the verifier hashes the declared bytes |
| THM-040 | Application Schema Version matrix (R2-02) | missing key and `0` upgrade; `1` is current; negative, non-integer, whitespace, non-decimal and empty values fail closed with `ApplicationSchemaVersionInvalid`; legal integers above `1` fail closed with `ApplicationSchemaUnsupported`; no illegal value becomes `0` |
| THM-041 | Background ItemId type identity (R2-03) | all three background vectors use `scene.item.background.neutral.v1` while their tokens and fingerprints differ; no theme identity or color is inferred from the ItemId; C-13 coordination status remains explicitly OPEN until the DESIGN-SCENE owner ratifies it |
| THM-042 | ThemeVersion-only rebuild policy (R2-04) | THM-V7 vs THM-V1: identical resolved styles and background token; different DefinitionFingerprint, StyleToken and ResolutionFingerprint; exactly one presentation-only Scene Snapshot rebuild; no Domain/Geometry/World-State change; no conflicting "visual-change-only" rule remains |

## 20. Contract Conflicts and Coordination Points

No other contract is modified by this document.

| # | Point | Status / required action |
|---|---|---|
| C-1 | DESIGN-SCENE r8 and DESIGN-EXTENT r8 are proposed, not accepted. Every SCENE fact cited here (SceneStyle, SCID/1, S1–S4, the §5.6 encodings) is a proposal citation. | Hard sequencing: re-diff this contract against the accepted SCENE/EXTENT text before the implementation package starts. The SCENE-dependent vectors (THM-BG/CTX/ITM) are re-pinned if SCID/1 or §5.6 changes. The implementation inherits SCENE's WP-40-B1 precondition chain (M1 Profile §3.2 amendment, PROPOSED — NOT APPLIED). |
| C-2 | Background token grammar `theme-background/1/<rrggbbaa>` is new vocabulary on SCENE's opaque background token; no SCENE byte changes; SCN-V2 stays valid as a constant. | SCENE owner to ratify the vocabulary. |
| C-3 | SCENE §5.7 ties `FillColor` to polygons while the kind-1 encoding carries a fill flag; point-marker interior color is undefined upstream. | Theme point rules declare no `fill` (§7.4). If SCENE later defines point fill, a theme schema version may enable it. |
| C-4 | M1 Profile §3.4 gives `BuiltinNeutralStyle/v1` as an *example* built-in token. With the theme package integrated, production contexts carry theme-derived tokens on every path, including the blank-scene path (§14). | One-line M1 Profile note when the theme package lands (documentation; no invariant changes — the token remains explicit, named and versioned). Existing pinned context vectors are constructed contexts and stay valid. |
| C-5 | PRA v0.2 §3.1 names the field `StyleRevision`; the code names it `StyleToken`. | This contract follows the code fact. |
| C-6 | Baseline §12 lists six scale contexts; the LOD Contract fixes four world levels plus separate interior scenes. | Moot in V1: no scale profiles and no scale context exist (R1-05). Scale-conditioned styling re-enters with PRA-05 through a schema version. |
| C-7 | ME-01-05 §10.2 names two "Presentation Profiles". | This contract is their formal Presentation-layer realization; layer/visibility semantics stay with the Phase 7 workspace. |
| C-8 | Theme resource storage versus the Core Asset Store (ME-05-05 §2). | No resources in V1, so no storage question arises. When symbols arrive, resources reuse Core Asset Store mechanics, never a parallel store. |
| C-9 | DESIGN-EXTENT. | No contact: themes read and write no extent. |
| C-10 | AF-02 package format: an Application-owned table is added to the project database without bumping `database_format_version`. | Additive and non-authoritative; older pre-release builds ignore the table. The AF-02 owner should confirm no package-format bump is desired (pre-release packages carry no compatibility obligation, plan.md §2.3). |
| C-11 | Baseline acceptance scenario 14 (missing symbol resource diagnostic) and baseline §14 item "基础资源引用与校验". | **Deferred** by R1-05 with the symbol capability (PRA-08 scope). THM-014 is kept as a placeholder and marked DEFERRED. |
| C-12 | Baseline §7 resolver outputs list Symbol / Typography references "能力支持时". | Not supported in V1 — no output. |
| C-13 | `scene.item.background.neutral.v1` is used by all three themes and its name contains "neutral" (R2-03, §14.1). DESIGN-SCENE §5.1 permits hand-assigned presentation-only constant IDs of the `scene.item.*.v1` form, which can carry a theme-agnostic Item type identity, but does not explicitly ratify theme-agnostic semantics for this constant. | **OPEN — coordination required with the DESIGN-SCENE contract owner.** This contract declares the type-identity interpretation and changes no DESIGN-SCENE text. No conflict was found in the current SCENE text, but coordination is **not** assumed complete; implementation must not proceed on this point until the owner confirms it. If the owner rules that the constant is Neutral-bound, V0.3 must be revised. |

## 21. Non-goals (V1)

No Theme Editor, store, user themes, import/export, scripts or expression languages, remote theme services; no textures, materials, GPU-specific styling, symbols, patterns or dashes; no typography, label layout or CJK shaping (PRA-04); no LOD selection, chunking, simplification or spatial indexing (PRA-05); no layer visibility, opacity, blend modes or selection styling (Phase 7 / PRA-03); no Project-level defaults or inheritance; no Map-level overrides; no persistence of anything derived into any store; no change to `PresentationContextCanonicalizer`, SCID/1, the SCENE encodings or any other contract's text.

## 22. Open Decisions for the Product Owner

| # | Decision | Recommendation |
|---|---|---|
| O-1 | Confirm the selection store: Application-owned `app_map_theme_selection` holding ThemeId only, with the Application schema version kept in the existing `wv_bootstrap_metadata` ledger (§12) | **Recommended** — no new version table, no new mechanism; mirrors the bootstrap precedent exactly |
| O-2 | Confirm fail-closed package open on Application-schema failure, with no degraded mode (§12.4) | **Recommended** |
| O-3 | Implementation placement: a dedicated package after WP-40-B1 (recommended) rather than folded into WP-40-B1 | **Dedicated, after WP-40-B1** — WP-40-B1 ships the projection with the neutral baseline; the theme package then swaps the style source behind an unchanged scene contract |
| O-4 | AF-02 coordination: no `database_format_version` bump for the Application table (C-10) | **Recommended** |
| O-5 | Theme picker UI surface and shortcuts | Decided in the implementation package's UX work; the behavioural decisions (immediate, no confirmation, saved-vs-presented display, Retry) are fixed here |

Closed by this revision: V0.1 O-4 (new Maps default to Neutral) is decided by R1-06; V0.1 O-1's token-as-selection design is superseded by R1-01.

## 23. Revision History and Review Disposition

### 23.1 V0.1 → V0.2 change summary

| Section | V0.1 | V0.2 |
|---|---|---|
| Selection persistence | `style_token` column; Application validated token grammar | `theme_id` column; Application sanity-checks ThemeId only (R1-01, R1-02) |
| Assembly boundary | prose only | reference table with csproj evidence; responsibility split; architecture test (R1-02) |
| Definition schema | field sketch; `palette`, `geometryStyles`/`styleRef`, `symbolResources`, `typography`, `scaleProfiles`, `resources`, `scaleProfile` conditions | complete Schema V1 as strict JSON Schema; removed fields rejected as unknown; field tables, conflict rules, serialization rules, 24 stable codes (R1-03, R1-05) |
| Identity | newline-delimited text; 64-bit truncated token; source-byte fingerprint | `TDEF/1`/`THID/1` binary encodings; full 256-bit token; model-based fingerprint (platform-independent); pinned vectors THM-V0 … V8 (R1-04) |
| Matching | four levels plus scale conditions | four levels, geometry-kind refinement, mandatory point default, totality proof (R1-05) |
| Neutral identity | unset = M1 literal token ≠ explicit Neutral token | identical effective identity (R1-06) |
| Switching / failure | seven-step happy path | state model, saved vs presented, Retry, no-mixing guarantees (R1-07) |
| Application schema | one DDL statement | version key in the bootstrap ledger, ownership, sequencing, failure and upgrade rules (R1-08) |
| Background | token grammar | unchanged grammar; token now derived from the validated model |
| Vectors | none | 44 negatives, 9 identity vectors, 3 background, 3 context, 5 item vectors; executed 91/91; verifier self-test 8/8 |
| Acceptance | THM-001 … 023 | THM-001 … 038 (R1 §6 coverage listed in §23.3) |

### 23.2 Disposition of review findings

| Finding | Disposition | Where |
|---|---|---|
| R1-01 Theme selection persistence | Accepted. ThemeId is the only persisted value; StyleToken derived at context construction; definition updates never invalidate a selection; absent selection → Neutral. | §11, §13.1 |
| R1-02 Application–Presentation coupling | Accepted. Application parses no token and knows no token grammar; catalog, validation and derivation are Presentation-only; dependency directions stated with evidence and enforced by an architecture test. | §5 |
| R1-03 Complete Schema V1 | Accepted. Strict JSON Schema plus field tables, value domains, match structure, mutual-exclusion rules, serialization rules, staged validation and a stable code for every failure; machine-verified. | §7 |
| R1-04 Full SHA-256 StyleToken | Accepted. 256-bit digest over byte-exact `THID/1`; conventions, vectors, and the relationship of DefinitionFingerprint, EffectiveOverrideFingerprint and StyleToken defined. | §8 |
| R1-05 Converge V1 schema | Accepted. Symbols, typography, scale profiles, resources, scale-conditioned rules and authoring conveniences removed; baseline items that depended on them deferred and recorded. | §7.9, §20 C-11/C-12 |
| R1-06 Neutral identity | Accepted. Same effective identity for unset and explicit Neutral; new Maps default to Neutral; explicit Neutral allowed and rebuild-free. | §13.1 |
| R1-07 Switch failure | Accepted. Saved vs presented distinction, old snapshot retained, UI states, manual Retry, no-mixing guarantees. | §13.2–13.4 |
| R1-08 Application table lifecycle | Accepted. Version in the existing bootstrap ledger, DDL ownership and sequencing, fail-closed behaviour, upgrade path; no migration framework. | §12 |

### 23.3 Acceptance coverage required by the revision task (§6)

| Required coverage | Scenarios |
|---|---|
| ThemeId persistence and reload | THM-019, THM-020, THM-027, THM-030, THM-034 |
| Selection survives a definition update | THM-020 |
| StyleToken full SHA-256 | THM-021, THM-011 |
| Fixed canonicalization vectors | THM-022, THM-036, THM-038 |
| All required and illegal schema fields | THM-023, THM-024 |
| Duplicate and ambiguous rules | THM-025, THM-018 |
| Neutral identity consistency | THM-026, THM-027 |
| Switch failure and old snapshot retention | THM-028, THM-029, THM-015 |
| Application / Presentation dependency boundary | THM-031, THM-032, THM-033 |
| Windows / macOS file and resource path consistency | THM-035, THM-017 |
| ResolutionFingerprint deterministic encoding (R2) | THM-039, THM-009 |
| Application Schema Version illegal values (R2) | THM-040, THM-033 |
| Background ItemId type identity (R2) | THM-041, THM-036 |
| ThemeVersion-only rebuild policy (R2) | THM-042, THM-020, THM-011 |

### 23.4 V0.2 → V0.3 change summary

| Section | V0.2 | V0.3 |
|---|---|---|
| Header / status | V0.2 READY FOR INDEPENDENT DESIGN REVIEW | V0.3 READY FOR INDEPENDENT DESIGN REVIEW; V0.2 marked SUPERSEDED and retained unchanged as history (only its status line was annotated) |
| §10.1 / new §10.4 | `string(resolverVersion)`, implicit integer encoding and kind values, no fixed vector | `THRF/1` seven-field byte table, `i32 LE` resolver version, fixed `kind` map, two full pinned vectors THM-RF1/RF2 with field bytes and SHA-256, executed by the verifier |
| §12.2–12.4 | absent key vs newer version; malformed text undefined | canonical decimal grammar, four-way classification, `ApplicationSchemaVersionInvalid`, fail-closed with no repair/fallback/overwrite, overflow-safe comparison, 14-case matrix |
| §14 / new §14.1 | background ItemId described only as an identity constant | explicit background Item **type identity** semantics, theme-agnostic visual resolution, same-ID/different-presentation proof, OPEN DESIGN-SCENE coordination C-13 |
| §8.5, §9, §13.1, §19 | THM-V7 pinned but rebuild policy implicit | explicit version-identity policy; one presentation-only rebuild; identical styles and no Domain/Geometry/World-State change; single `SceneContentIdentity` rule, no contradiction |
| §7.10, §17, §20, §19, §25 | 91/91 checks, 38 acceptance scenarios, 12 coordination points | new verifier groups K–N, THM-039 … 042, C-13, new diagnostic row, revision row; Schema V1 unchanged (see below) |
| Schema file | `DESIGN-THEME-schema-v1.json` V1 | **Unchanged.** No Theme Definition field, value domain, match shape or diagnostic code changes; R2 findings concern the resolution fingerprint, the Application ledger value grammar, a cross-contract identity statement and a rebuild policy — none of which is expressed in the definition JSON Schema. Changing it would add a version bump without a semantic need. |

### 23.5 Disposition of R2 findings

| Finding | Disposition | Where |
|---|---|---|
| R2-01 ResolutionFingerprint encoding | Accepted. `THRF/1` byte protocol; `resolverVersion` as `i32 LE`; fixed `kind` map; full SHA-256 preserved; two complete fixed vectors and real verification. | §10.1, §10.4, §7.10, THM-RF1/RF2 |
| R2-02 Application Schema Version | Accepted. Four-way classification, canonical decimal grammar, stable `ApplicationSchemaVersionInvalid`, fail-closed refusal, no fallback/repair/overwrite, positive and negative vectors executed. | §12.2–12.4, §17, THM-040 |
| R2-03 Background ItemId | Accepted as a type identity, with DESIGN-SCENE owner coordination explicitly OPEN (C-13). DESIGN-SCENE is not modified and no coordinated outcome is assumed. | §14.1, §20 C-13, THM-041 |
| R2-04 ThemeVersion-only policy | Accepted as an intentional version-identity policy: identity changes and one presentation-only rebuild occur while visual styles and all Domain/Geometry/World-State facts remain identical. All related statements reconciled. | §8.5, §9, §10.4, §13.1, §19, THM-042 |

### 23.6 R1 decisions not reopened

ThemeId-only persistence (not StyleToken); Application does not parse Presentation StyleToken; full 256-bit SHA-256 fingerprints; Schema V1 field boundary; unset and explicit Neutral have the same effective identity; new Maps default to Neutral; theme switching creates no Domain Command and no undo/redo entry; a failed new Snapshot leaves the old complete Snapshot published; the Application schema version reuses `wv_bootstrap_metadata`; the three built-ins use one Schema, Catalog and Resolver path. These remain exactly as accepted in V0.2 (§23.2). No direct conflict with R2 was found during this revision.

## 24. Roadmap Proposal (plan.md is not modified by this delivery)

To be accepted explicitly before plan.md is edited:

1. After DESIGN-EXTENT + DESIGN-SCENE acceptance and WP-40-B1 integration: **DESIGN-THEME (this contract) acceptance**, then a dedicated **theme implementation package** (proposed id THEME-IMP-01; scope = §16).
2. THEME-IMP-01 requires (a) DESIGN-SCENE accepted at WP-40-B1's implemented shape, (b) WP-40-B1 integrated, (c) this contract accepted with C-1 re-diff. It does not require PRA-03/04/05.

## 25. Document Revisions

| Rev | Date | Content |
|---|---|---|
| 0.1 (r1) | 2026-12-01 | Initial contract (`686e0b2`). |
| 0.2 (r1) | 2026-12-01 | Revision for the first independent design review: R1-01 … R1-08 (§23.2). Added the normative JSON Schema, the three built-in definition files, the conformance vectors and the design-time verifier; introduced `TDEF/1`/`THID/1`, the ThemeId-only selection, the Application schema lifecycle and the switching state model. Now superseded by 0.3. |
| 0.3 (r2) | 2026-12-01 | Closed the four residual independent-review findings: deterministic `THRF/1` ResolutionFingerprint with fixed vectors (R2-01), fail-closed Application Schema Version classification (R2-02), background Item type identity with OPEN DESIGN-SCENE coordination (R2-03), and the explicit ThemeVersion-only version-identity/rebuild policy (R2-04). Schema V1 unchanged. Windows conformance re-executed; macOS not available (NOT RUN). |

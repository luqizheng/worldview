# PRA-04 — Text Shaping and Viewport-wide Label Layout Contract V0.1 — Design Acceptance Review V0.1

- Date: 2026-12-17
- Review instance: design acceptance review (Candidate A), executed on explicit product-owner instruction
- Reviewed document: `docs/map-engine/PRA-04-TEXT-SHAPING-LABEL-LAYOUT-CONTRACT-v0.1.md` (status in that document: **DESIGN DRAFT — READY FOR DESIGN REVIEW; NOT ACCEPTED**)
- Review disposition: **RECOMMENDATION: ACCEPT WITH CONDITIONS** — see §6. This review does **not** itself accept the Contract; final acceptance rests with the product owner. The Contract document status is left unchanged by this review.
- Honesty note (per `PRA-04-IMPLEMENTATION-BOUNDARY-v0.1.md` §5): this is a single-maintainer-context review of documentation/evidence only; it is recorded as such and is not represented as an independent multi-party review. It made no production code, test, package, font, schema or UI change.

## 1. Review scope and baseline

### 1.1 Baseline re-verification (executed fresh for this review, not taken from prior records)

| Item | Verified value | Method |
|---|---|---|
| Local branch | `docs/pra-04-text-label-design-v0.1` | `git status` |
| Local HEAD | `774e9190adcaabb88bb0948ee9f3f223ba7de019` | `git rev-parse HEAD` |
| Origin branch sync | local == `origin/docs/pra-04-text-label-design-v0.1` after `git fetch origin` | `git status -sb` |
| PR #133 | OPEN, **Draft**, MERGEABLE, head `774e9190adcaabb88bb0948ee9f3f223ba7de019` (exact match) | `gh pr view 133` |
| PR #133 CI | `windows-latest / Debug` SUCCESS; `windows-latest / Release` SUCCESS | `gh pr view 133 --json statusCheckRollup` |
| P1 spike disposition | PASS (per archived report §0/§15; unchanged) | archived report |
| Archived report integrity | `PRA-04-P1-WINDOWS-SPIKE-RESULT-v0.1.md` SHA-256 `5477bbaa6750724da6a00bca1b5c86161e037df11d07af38f505ee3294150b57` — recomputed locally, **matches** the value recorded in `EVIDENCE-INDEX-v0.1.md` §1 and `plan.md` §10.115 | `sha256sum` |
| Evidence archive completeness | 50 physical files under `PRA-04-P1-WINDOWS-SPIKE-EVIDENCE-v0.1/` = 49 manifest entries (26 evidence records + 20 curated PNGs + 3 font license texts) + `EVIDENCE-INDEX-v0.1.md` itself (not self-hashed) — **consistent** | `find … \| wc -l`, manifest count |

### 1.2 Documents reviewed

- Repository-root `plan.md` — Phase 6, progress line for PRA-04, phase table row 15, §10.110–§10.115.
- `docs/map-engine/PRA-04-TEXT-SHAPING-LABEL-LAYOUT-CONTRACT-v0.1.md` (the review target).
- `docs/map-engine/PRA-04-TEXT-SHAPING-SOURCE-AUDIT-v0.1.md` (incl. §6 P0 addendum, §7 P1 addendum, §8 identity/invalidation follow-up).
- `docs/map-engine/PRA-04-TEXT-SHAPING-TECHNOLOGY-SPIKE-v0.1.md` (preliminary §1–7 + executed §8 addendum).
- `docs/map-engine/PRA-04-IMPLEMENTATION-BOUNDARY-v0.1.md`.
- `docs/map-engine/PRA-04-P1-WINDOWS-TEXT-SHAPING-SPIKE-TASKBOOK-v0.1.md`.
- `docs/map-engine/PRA-04-P1-WINDOWS-SPIKE-RESULT-v0.1.md` (archived, byte-identical verified).
- `docs/map-engine/PRA-04-P1-WINDOWS-SPIKE-EVIDENCE-v0.1/EVIDENCE-INDEX-v0.1.md`; spot-checked archived artifacts: `evidence/20-glyph-dtos.json`, `evidence/21-glyph-dtos.md`.

Out of scope for this review: production implementation, PR merge, Draft→Ready transition, P2 authorization, macOS validation, PRA-05.

## 2. Product-owner decisions — per-decision verdicts

| # | Decision | Verdict | Summary rationale |
|---|---|---|---|
| D1 | Windows V1 prefers Candidate A (Avalonia `TextLayout` → `GlyphRun` → renderer-neutral glyph DTO) | **ACCEPT** | Executed spike proves every required capability through public APIs |
| D2 | Presentation must not depend on Avalonia, SkiaSharp or UI | **ACCEPT** | Contract mandates it; verified statically (project references) and dynamically (DTO purity audit) |
| D3 | Shaped-run cache is a mandatory architecture requirement | **ACCEPT** | No-cache model measured as categorically unviable (~18–19.7 ms/label, ~10.7 GB alloc/1000 labels); capacity/eviction mechanics deferred to P2/P6 with mandatory boundedness evidence (§11.4) |
| D4 | Font fallback must be deterministic and reproducible | **ACCEPT** | Contract forbids OS implicit fallback; spike proved pinned-font fallback with SHA-256-verified resolution, zero non-pinned resolutions |
| D5 | ~16.4 MB full font package evaluated independently; not auto-selected as final delivery | **ACCEPT** | Contract names no production fonts; spike fonts are proof vehicles; subset/tiering explicitly a separate design decision |
| D6 | Candidate B (direct `SkiaSharp.HarfBuzz`) is not the current implementation route | **ACCEPT** | Executed, glyph-identical, but rejected on evidence: new production dependency + HarfBuzzSharp patch bump, no paragraph bidi, no capability gain |
| D7 | Real-window compositor, `liga` toggle behavior, font subsetting remain unverified | **ACCEPT** | All three honestly recorded as NOT-VERIFIED in the spike report §12 and carried into every downstream document; no document overstates them |
| D8 | macOS deferred | **ACCEPT** | Contract non-goal §2; DTO kept pure data (nothing Windows-bound assumed); macOS rendering explicitly unproven |

### D1 — Candidate A for Windows V1: ACCEPT

Evidence:

- Contract §12 (executed outcome): spike items 1–6 satisfied for the Avalonia path — exact resolved graph captured, neutral glyph/run metrics via public APIs, same-frame rendering proven for both the leased `SKCanvas` (public `SKTextBlobBuilder`) and the `DrawGlyphRun` overlay, paragraph bidi/CJK/deterministic pinned-font fallback/CPU pixel output/exactly-once device scaling proven, packaging/licenses/size/performance recorded.
- Spike report §4 capability table: glyph IDs (`GlyphInfo.GlyphIndex`), clusters (`GlyphCluster`), advances (`GlyphAdvance`), offsets (`GlyphOffset`), bidi level/direction (`BiDiLevel`/`IsLeftToRight`), conservative extents (`Bounds`/`InkBounds`/`GlyphRunMetrics`), resolved font identity incl. hashable font bytes (`GlyphTypeface.PlatformTypeface.TryGetStream`) — **all available-public**; no reflection needed in production design.
- Spike report §5: all nine corpus cases PASS (ZH-01/02, LA-01, LA-02, AR-01, MIX-01, CM-01, PU-01, FB-01), deterministic across 3 in-process repeats and independent processes; CJK glyph IDs cross-checked against the font cmap; FB-01 fallback boundary cmap-proven.
- Spike report §6: same-frame integration 22/22 checks PASS for both Option A and Option B; RenderScaling 1.0/1.25/1.5/2.0 applied exactly once at the device boundary (§8: device dimensions exactly logical×scaling; logical ink width constant ≈89.6–90).
- The spike recommended Option B (DTO → `SKTextBlob` on the leased canvas) as the production glyph path (report §8/§14) — see Condition C3.

### D2 — Presentation renderer-neutrality: ACCEPT

Evidence:

- Contract §3.2/§3.5: label candidates and shaped runs are renderer-neutral immutable values; "Avalonia/Skia objects must not cross into Presentation"; glyph backend is a Desktop-only adapter.
- Spike report §3: `WorldView.Presentation.csproj` references only `WorldView.Application`; transitive package list contains no Avalonia/SkiaSharp/HarfBuzzSharp; no `Avalonia*`/`SkiaSharp*` namespace in any Presentation `.cs` file.
- Spike report §5: **DTO purity audit PASS** — `DtoAudit` walks the entire reachable object graph and finds no Avalonia/SkiaSharp/HarfBuzzSharp types (recorded at the top of `evidence/21-glyph-dtos.md`, re-verified by this review from the archived artifact).
- Boundary §4: Presentation ownership explicitly excludes Avalonia/Skia/database references.

### D3 — Shaped-run cache mandatory: ACCEPT

Evidence:

- Contract §8: separate shaped-run cache with key = (exact text, language/script/direction, resolved font identities/versions, shaping features, shaping-engine version); entries immutable and disposable; pan invalidates viewport placement but not reusable shaped runs; font/text/style changes invalidate affected entries; RenderScaling changes invalidate device raster only.
- Contract §11.4: "Report cache bounds/eviction behavior; caches must be bounded and disposable" — boundedness is a mandatory acceptance-evidence item.
- Spike report §9: no-cache reshape model ≈18–19.7 ms/label and ≈10.7 GB allocations per 1000 labels — categorically unacceptable, empirically confirming the contract's cache requirement; retained shaped-DTO cache ≈3.0 MB GC / 3.9 MB serialized per 1000 entries (~4 KB/entry) — bounded and small.
- **Note (→ Condition C2)**: the contract fixes the key composition and invalidation rules and mandates boundedness, but does not state numeric capacity/eviction policy. That is acceptable at this design level only if P2 states explicit capacity/eviction mechanics and P6 proves them (contract §11.4 already requires the evidence).

### D4 — Deterministic font fallback: ACCEPT

Evidence:

- Contract §4: fallback must be deterministic within supported Windows V1; chosen font files, family/style identity and versions explicit and reproducible; "OS-dependent implicit fallback is not an acceptable basis for deterministic pixel-oracle tests"; fallback may split a label into multiple runs; shaping/collision measurement must use the same resolved runs as rendering; missing-glyph behavior explicit, no invisible zero-advance fallback.
- Spike report §7: fallback pinned per Unicode range via public `FontManagerOptions.FontFallbacks` (`0x2E80–0x9FFF` → pinned CJK, `0x0600–0x06FF`+`0xFB50–0xFEFF` → pinned Arabic); **every run's resolved font bytes were hashed and matched the pinned file SHA-256**; a `NON-PINNED-RESOLUTION` sentinel existed and never fired; OS implicit fallback was not used as acceptance evidence (the pre-pinning contrast case — CJK resolving via OS `Microsoft YaHei UI` — is recorded as exactly what the contract forbids).
- Font identity: font bytes read back through `GlyphTypeface.PlatformTypeface.TryGetStream` and hashed — a stronger identity witness than file paths; Inter 3.019 (`41ab0f70…`), Noto Sans CJK SC 2.004 (`2c76254f…`), Noto Sans Arabic 2.012 (`252629ca…`), all SIL OFL 1.1, licenses archived.
- FB-01 coverage proof is cmap-based (`evidence/70-font-identity-cmap.txt`): Inter genuinely lacks U+9EC4/U+0645, so the fallback boundary was legitimately forced, not staged.

### D5 — 16.4 MB font payload independently evaluated: ACCEPT

Evidence:

- The Contract does not select any production font. §4 requires explicit, reproducible chosen files but names none; §12 explicitly says "No shaping or font package is selected by this contract."
- Spike report §11/§12.9: the pinned CJK/Arabic fonts were spike proof vehicles; "if PRA-04 later pins the spike's fonts, +16.6 MB of font assets (subset strategy open)"; "Subset/size strategy for CJK fonts (16.4 MB) is a future design decision; no font subsetting was attempted."
- Evidence index §2: font binaries deliberately **not** archived; identity preserved as SHA-256/version/license records — no font payload has entered the repository.
- **Note (→ Condition C4 / Open question O4)**: the production font set (full Noto Sans CJK SC, a subset, a different/tiered package) is an open decision that must be made with explicit size/coverage/license justification before P3 (font resolver phase). The contract is consistent with, but does not itself resolve, this decision.

### D6 — Candidate B not the current route: ACCEPT

Evidence:

- Spike report §10 (executed, not inferred): an exact compatible set exists (`SkiaSharp.HarfBuzz 3.119.4` + `SkiaSharp 3.119.4` + `HarfBuzzSharp 8.3.1.5` — a patch bump of the baseline 8.3.1.3) and restores with zero conflicts; cross-engine glyph equality proven (`مرحبا` → identical glyph sequence `[9,315,16,27,31,79]`, clusters `[4,3,3,2,1,0]`, RTL); `HarfBuzzSharp.Buffer` exposes **no bidi API** (reflection check + upstream documentation cited in technology spike §4).
- Rejection rationale (report §0/§10, contract §12): adds a new direct production dependency plus a HarfBuzzSharp patch bump while duplicating shaping Avalonia already provides; no paragraph bidi; no capability gain. The latest 4.x line remains incompatible with the Avalonia 12.1.6 graph, exactly as the source audit §2.2 predicted.
- The knowledge remains recorded (report §12.3) for any future revisit, which is the correct disposition — rejected, not deleted.

### D7 — Unverified items honestly preserved: ACCEPT

Evidence:

- Spike report §12 lists all eleven open/NOT-VERIFIED items, including the three named by the product owner: (1) real-window compositor frame not exercised — CPU-raster proofs only, real-window E2E is an implementation-phase acceptance item; (2) ligature feature toggling NOT VERIFIED — `FontFeature`/`FontFeatureCollection` API exists and is public, but an explicit liga-off run was never executed (LA-02 recorded default-feature behavior honestly: no ligature formed); (3) font subsetting not attempted (16.4 MB subset strategy is a future decision).
- These are consistently preserved downstream: technology spike §8 addendum ("NOT-VERIFIED limits preserved"), implementation boundary §3 ("The report's §12 NOT-VERIFIED items remain open records and carry into any P2+ design acceptance"), evidence index §5, and `plan.md` §10.115.
- The single PASS claim anywhere is the P1 spike disposition (report §0/§15), which is justified strictly by taskbook §14 criteria and explicitly does not extend to design acceptance or implementation authorization. Contract §12's "Items 1–6 are satisfied" claim was checked item-by-item against the archived evidence and is accurate. No document converts a NOT-VERIFIED item into a PASS.

### D8 — macOS deferred: ACCEPT

Evidence:

- Contract §2 non-goal: "No macOS V1 validation. Windows is the V1 platform; keep abstractions portable so macOS can follow later."
- Spike report §12.10: macOS deferred by product policy; DTO design is pure data with nothing Windows-bound assumed; macOS rendering unproven and explicitly recorded as such.
- Boundary §4 excludes macOS release validation from scope.
- The renderer-neutral DTO requirement (D2) is exactly the portability mechanism the contract retains; no contract clause binds the design to Windows-only APIs in Presentation.

## 3. Contract detailed checklist

| Check item | Contract location | Verdict | Evidence / notes |
|---|---|---|---|
| Font identity, version, hash, fallback strategy | §3.3, §4, §8 | **CONSISTENT** | Contract requires resolved typeface identity/version in every run, explicit reproducible font files, cache keys keyed by font identity/version; spike demonstrated SHA-256 font-byte identity, name-table versions, pinned per-range fallback (§7). See C4 for the open production font-set selection. |
| Glyph DTO fully renderer-neutral | §3.2, §3.5 | **CONSISTENT** | DTO purity audit PASS over the full reachable object graph; Presentation dependency boundary statically verified (D2 evidence). |
| Glyph ID / cluster / direction / advance / offset / extent completeness | §3.3, §11.1 | **CONSISTENT, one P2 gap** | All listed fields exposed and captured in the spike DTO (glyph index, cluster, advance, offset, bidi level/direction, baseline, widths, ink bounds, run metrics). **Gap (→ O1/C1)**: the spike DTO has no explicit `script`/`language` field (it records bidi level, culture and `TextStart`); Contract §3.3 requires runs to record script and language. P2's shaped-run contract must add them (or the explicit upstream segmentation input, as the taskbook §5.3 permitted). |
| Shaped-run cache key / capacity / eviction / release / invalidation | §8, §11.4 | **CONSISTENT, mechanics deferred** | Key composition fully specified; invalidation conditions fully specified (pan vs font/text/style vs RenderScaling); immutability/disposability required; boundedness mandated as acceptance evidence. Numeric capacity/eviction policy not stated — must be made explicit in P2 and proven in P6 (C2). |
| Logical vs device pixel boundary | §5 | **CONSISTENT** | Map anchors binary64 → captured `ViewportTransform` → shaping font-space → logical-pixel extents via zoom/font-size policy → collision in logical pixels; RenderScaling applied only at the Desktop device boundary. Spike §6/§8 proves exactly-once scaling at 1.0/1.25/1.5/2.0 with device dims exactly logical×scaling and constant logical ink width; matches production `MapSceneRenderer` device-boundary math. |
| HarfBuzz vs paragraph bidi responsibility boundary | §4, §12(4) | **CONSISTENT** | Contract explicitly forbids assuming HarfBuzz implements paragraph bidi and requires bidi resolution + script segmentation as explicit steps. Spike proves HarfBuzzSharp has no bidi API and that the Avalonia TextLayout path performs correct bidi segmentation (MIX-01: Arabic segment bidi level 1 + Latin/digits level 0, correct visual order; AR-01 contextual forms + visual RTL). Production fixtures must keep proving this per §11.1. |
| LabelSourceFingerprint vs geometry fingerprint isolation | §3.1 | **CONSISTENT** | Separate deterministic label-content identity over (stable Object identity + exact canonical text + label-affecting policy/version), ordered by stable identity; explicitly kept distinct from geometry fingerprints; included in publication/snapshot key and layout cache keys; SCID/2 must not be overloaded or silently redefined. Matches source audit §2.3/§8 and `plan.md` §10.113: SCID/2 and `SceneContentFingerprint` demonstrably omit current Definition today, so the separate fingerprint is necessary, not optional. |
| Definition read coherence and label snapshot publication identity | §3.1 | **CONSISTENT** | Application capture must carry each validated `DefinitionHash` with the copied canonical name and verify set stability across the complete source read (coherent read transaction or deterministic final re-read); the existing Map/Initial State cursor recheck alone does not detect a concurrent Definition edit. Implementation mechanism choice is an authorized-implementation decision (O10). |
| Viewport-wide collision layout determinism | §6, §7, §11.2 | **CONSISTENT** | Stable lexicographic ordering (tier/priority → source priority → scale suitability → canonical stable identity), no opaque weighted score, touching-bounds collision, accept/reject per label (no partial clipping), label-to-label collision prohibited, dedup per source identity, byte-equivalent placement regardless of enumeration order, bounded non-authoritative hysteresis. §11.2 requires permutation, collision and chunk-boundary fixtures. |
| P1 unverified items not misrepresented as PASS | all docs | **CONSISTENT** | Verified across contract §12, technology spike §8, boundary §3, evidence index §5, `plan.md` §10.115 (D7 evidence). |

Additional consistency checks performed:

- Contract §9 (PRA-03/PRA-05 integration): label extraction has its own conservative viewport query (fail-open), labels are viewport-wide before chunk-local batching, one identity/one placement owner across chunks, PRA-05 must not reshape unchanged text per chunk — compatible with the G5 broad-phase culling contract (labels are a later presentation pass; no geometry draw-order change).
- Contract §13 (authorization gate) and boundary §6: implementation remains NOT AUTHORIZED / NOT STARTED; design acceptance does not authorize P2. This review preserves that gate (see §6 conditions).
- Contract §3.1 P0 binding: `canonical_name` via `ICoreDomainDatabase.ReadObjectDefinition`, `ObjectIdentityId` as stable source identity, no `ObjectTypeRecord.DisplayName` substitution, no synthesized text, current-definition (not historical) semantics, localization deferred — matches the resolved P0 record (`plan.md` §10.111) and source audit §2.3/§6.

## 4. Findings summary

**No REJECT findings.** The Contract is internally consistent, consistent with all eight product-owner decisions, consistent with the executed spike evidence, and honest about its limits.

Findings that become acceptance conditions (§6): script/language carriage in the shaped-run contract (O1), cache capacity/eviction mechanics (O2→C2), glyph-path standardization (O3→C3), production font-set selection (O4→C4), unverified-item carry-over (O5–O7→C5).

## 5. Open questions and impact on P2

| # | Open question | Source | Impact on P2+ |
|---|---|---|---|
| O1 | Shaped-run contract must explicitly carry script and language (or the documented upstream segmentation input); spike DTO carried bidi level/culture/`TextStart` but not script/language fields | Contract §3.3 vs spike DTO (`evidence/20-glyph-dtos.json`) | P2 shaped-run model spec must add the fields; golden-corpus fixtures must cover them |
| O2 | Run source ranges must be propagated from the layout stage, not derived by `IndexOf` (duplicate-run ambiguity) | Spike report §12.7 | P2 shaped-run contract must define exact run source-range semantics |
| O3 | Production glyph rasterization path must be standardized — Option A and Option B are individually deterministic but differ pixel-wise from each other; spike recommends Option B (DTO → public `SKTextBlobBuilder` on the leased `SKCanvas`) | Spike report §12.4/§8/§14 | Binding decision in P2 design; the CPU pixel oracle (§11.3) and the measurement/raster agreement guarantee depend on it |
| O4 | Production font set undecided: full pinned spike fonts (~16.6 MB, OFL) vs subset/tiering vs alternative packaging | Spike report §11/§12.9; product decision D5 | Must be selected with size/coverage/license justification **before P3** (font resolver phase); independent of contract acceptance |
| O5 | Ligature feature toggling (`FontFeatureCollection`) not exercised; LA-02 recorded honest default-feature behavior | Spike report §12.2 | If the label design requires deterministic ligature control, a targeted P3 probe must execute explicit liga-off/on cases before relying on it |
| O6 | Real-window compositor frame not exercised (CPU raster targets only) | Spike report §12.1 | Mandatory implementation-phase acceptance item at P5/P7 (Desktop E2E infrastructure already exists in-repo) |
| O7 | Per-label culture policy open (spike pinned `InvariantCulture`) | Spike report §12.5 | P2/P3 must pin an explicit per-label culture policy (`TextRunProperties.CultureInfo` is public) |
| O8 | `TextLayout`/`GlyphRun` disposal ownership per frame/cache policy | Spike report §12.8 | P2 cache/lifetime design must own disposal explicitly |
| O9 | Definition-read coherence mechanism: coherent read transaction vs deterministic final re-read | Contract §3.1 | Application implementation decision when PRA-04 implementation is authorized; both mechanisms satisfy the contract |
| O10 | macOS rendering unproven (deferred); DTO portability retained | Contract §2; spike §12.10 | No V1 action; keep DTO and Presentation pure data so macOS later reuses the same contract |

## 6. Final recommendation

**ACCEPT WITH CONDITIONS** — recommendation only. The Label Layout Contract V0.1 is approved by this review as the design direction for PRA-04 V1, subject to the conditions below. **Final acceptance is the product owner's decision; until they confirm it, the Contract remains DESIGN DRAFT / NOT ACCEPTED and P2+ remains unauthorized** (Contract §13, boundary §6).

Binding conditions on all subsequent PRA-04 phases:

- **C1 (P2 model)**: the renderer-neutral shaped-run contract must explicitly carry script and language (or the documented upstream segmentation input) and exact run source ranges propagated from the layout stage (O1, O2) — completing Contract §3.3 as written.
- **C2 (P2/P6 cache)**: the P2 design must state explicit shaped-run/layout/raster cache capacity and eviction policy; P6 must deliver the §11.4 boundedness/eviction evidence. No unbounded cache may ship.
- **C3 (P2/P5 rendering)**: one glyph rasterization path must be standardized for production (spike recommendation: Option B — shaped DTO → public `SKTextBlobBuilder` on the leased `SKCanvas`), so collision measurement and rendered pixels agree; the pixel oracle tests the standardized path (O3).
- **C4 (before P3 fonts)**: the production font set — identity, version, SHA-256, license/redistribution, and size (full ~16.6 MB vs subset/tiering vs alternative) — must be selected and recorded as a separate, explicitly justified decision; the spike's pinned fonts are proof vehicles, not a production selection (D5, O4).
- **C5 (carried unverified items)**: real-window compositor E2E (P5/P7 acceptance), explicit ligature-toggle probe if deterministic ligature control is required (P3), per-label culture policy, disposal ownership, and Definition-read coherence mechanism choice remain mandatory open items to close in their respective phases (O5–O9); none may be retroactively claimed as proven.
- **C6 (authorization gate unchanged)**: this acceptance recommendation does not authorize any production code, test, package, font, Domain, UI or PRA-05 change, and does not authorize P2. Implementation requires explicit product-owner authorization per Contract §13 and boundary §6.

## 7. Declarations

- This review made documentation changes only (this document and `plan.md` review-progress updates). No production source, test, package, font, schema or UI file was touched.
- PR #133 remains OPEN/Draft; no merge and no Draft→Ready transition was performed.
- The Contract status line remains **DESIGN DRAFT — NOT ACCEPTED**; final acceptance is deferred to the product owner.
- macOS validation, PRA-05, and P2 implementation remain out of scope and unauthorized.

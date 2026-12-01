# DESIGN-THEME-01-R2 — Verification and Delivery Report

- Version: 0.1 (2026-12-01)
- Status: READY FOR INDEPENDENT DESIGN REVIEW. The v0.3 contract is **not** accepted and no implementation is authorized by this report.
- Contract: [DESIGN-THEME-contract-v0.3.md](DESIGN-THEME-contract-v0.3.md), superseding V0.2 in full.
- Work package: DESIGN-THEME-01-R2.
- Baseline commit: `f6f82502722e3114433a037bea80fa0be7a96fe8` (DESIGN-THEME V0.2).
- Contract commit: `2bd58faf53efd5ea705c2a47b4c3b1ba8a1f8650` (`docs(map-engine): DESIGN-THEME V0.3 - close R2-01..R2-04 contract findings`). The final delivery HEAD is reported in the delivery message after this report is committed.

## 1. Execution prerequisites (re-checked, not inferred from historical reports)

| Check | Result |
|---|---|
| Repository | `origin = git@github.com:luqizheng/worldview.git`, confirmed from both `C:/projects/world-view` and the new worktree |
| Root `plan.md` | Read in full (V2.3). Design-first sequencing, one work package at a time, independent Windows/macOS acceptance, and "a document's existence does not prove implementation" govern this work. `plan.md` was not modified. |
| Source working tree | `C:/projects/world-view` remained on `research/extent-n2-n3-signoff-01` with its pre-existing untracked files (`docs/map-engine/DESIGN-EXTENT-DECISIONS-01-DELIVERY.md`, logs, `.workbuddy/`). Nothing there was changed, staged or discarded. |
| Branch HEADs before work | local `design/theme-system-contract` = remote `origin/design/theme-system-contract` = baseline `f6f8250`; worktree clean after checkout. |
| Worktree | `git worktree add C:/projects/theme-contract-r2 design/theme-system-contract`; initial status clean at `f6f8250`. |
| R1 deliverables | `DESIGN-THEME-contract-v0.2.md`, `DESIGN-THEME-schema-v1.json`, `DESIGN-THEME-conformance-vectors-v1.json`, three `theme-builtins/*.theme.json` and `theme-conformance/verify_theme_conformance.py` all present at the baseline commit. |
| Baseline verification | `python -I verify_theme_conformance.py` → **91/91**, exit code 0, before any edit. |
| Divergence | None. No WIP was overwritten, discarded or rebased. |

## 2. R2 findings and contract disposition

| Finding | Contract location | Disposition |
|---|---|---|
| R2-01 | v0.3 §10.1, new §10.4, §7.10 group K, THM-RF1/RF2 | `THRF/1` seven-field byte protocol; `resolverVersion` as `i32 LE`; `kind` fixed to `point=1, line=2, polygon=3`; no implicit serialization; two full fixed vectors and real hashing in the verifier. Full 256-bit SHA-256 strategy unchanged. |
| R2-02 | v0.3 §12.2–12.4, §17, §7.10 group L, ASV-01…14 | Canonical version text `0` or `[1-9][0-9]*`; missing key is the only route to version 0; illegal values fail closed with `PackageIssueCode.ApplicationSchemaVersionInvalid`; newer canonical integers fail closed with `ApplicationSchemaUnsupported`; no fallback, repair, trim or overwrite; overflow-safe comparison. |
| R2-03 | v0.3 new §14.1, §20 C-13, §7.10 group M | `scene.item.background.neutral.v1` is a stable background Item **type identity**, not a Neutral theme identity or visual semantic. Presentation comes from the Theme Definition. The same ID produces three distinct pinned presentations. DESIGN-SCENE owner coordination is explicitly **OPEN**; DESIGN-SCENE was not edited and no coordination is presumed complete. |
| R2-04 | v0.3 §8.5, §9, §8.8, §10.4, §13.1, §19, §7.10 group N, THM-TVO1 | Declared version-identity policy: ThemeVersion-only change changes DefinitionFingerprint, StyleToken and ResolutionFingerprint and triggers exactly one presentation-only Scene Snapshot rebuild; all resolved styles, the background token, Domain, Geometry and World State stay unchanged. Single rebuild rule (`SceneContentIdentity` change); no contradictory "visual-change-only" rule remains. |

Schema V1 was **not** changed. None of the four findings alters a Theme Definition field, value domain, match shape or definition diagnostic; changing the schema would create a version bump without a semantic need.

## 3. ResolutionFingerprint fixed vectors and independent recomputation

| ID | Definition | semantic / kind | Field encoding highlights | Stream bytes | SHA-256 |
|---|---|---|---|---:|---|
| THM-RF1 | THM-V1 minimal | `watercourse.river` / line | `54485246` ‖ `01000000` ‖ `01000000` ‖ `11000000`+17 UTF-8 bytes ‖ `02` ‖ 32-byte DefinitionFingerprint `3cc77802…a14a` ‖ 22-byte style block `0001000000ff000000000000f03f0000000000000000` | 88 | `d1d7b67dc13087e2626762474efd2702b7e9f3b48959e523c3112f731ae27eec` |
| THM-RF2 | THM-V1 minimal | `unknown` / point | `54485246` ‖ `01000000` ‖ `01000000` ‖ `07000000`+`756e6b6e6f776e` ‖ `01` ‖ same 32-byte DefinitionFingerprint ‖ style block `0001000000ff000000000000f03f000000000000f03f` | 78 | `67b6a8e95e26f130bb09cad486be8b0b2a8c7170984f5fcfd4f38cf135471573` |

Independent recomputation used the raw stream hex, not the encoder:

```text
printf '%s' '<streamHex>' | xxd -r -p | sha256sum
```

Both external results matched the pinned digests exactly. The verifier additionally re-derives the resolved style from the pinned definition, re-encodes all seven fields, compares every declared field hex, re-assembles the stream from the declared bytes, and hashes those bytes. Non-decimal resolution: the two digests differ, so tampering with the published bytes is detected.

## 4. Application Schema Version coverage

| Case | Values | Expected outcome |
|---|---|---|
| Positive | ledger key absent (`ASV-01`), `"0"` (`ASV-02`) | valid version 0, upgraded on write paths |
| Positive | `"1"` (`ASV-03`) | current, no upgrade |
| Negative | `"-1"`, `"1.0"`, `" 1"`, `"1 "`, Arabic-Indic `"١"`, `"0x1"`, `""`, `"01"`, `"1\n"` (`ASV-04…11`, `ASV-14`) | `ApplicationSchemaVersionInvalid`, fail closed, no upgrade/fallback/repair |
| Negative | `"2"` (`ASV-12`), 32-digit canonical integer (`ASV-13`) | `ApplicationSchemaUnsupported`, fail closed, no downgrade |

Nine illegal vectors are asserted never to produce `upgrade`/`current` or numeric 0. Both newer-version vectors are asserted to remain refused. Outcome coverage for `upgrade`, `current`, `invalid` and `unsupported` is itself checked.

## 5. Verification execution and platform evidence

| Item | Value |
|---|---|
| Environment | Windows (win32), Python `3.13.14`, `jsonschema` `4.23.0` (Draft 2020-12), 2026-12-01 |
| Working directory | `C:/projects/theme-contract-r2/docs/map-engine/theme-conformance` |
| Baseline command | `python -I verify_theme_conformance.py` (before edits) |
| Baseline result | `91/91 checks passed`, exit code 0 |
| Final command | `python -I verify_theme_conformance.py` (after all edits, from the committed tree) |
| Final result | `124/124 checks passed`, exit code 0; groups A–J unchanged at 91 checks, new groups K(3) + L(21) + M(3) + N(6) = 33 |
| macOS | **NOT RUN** — no macOS environment available in this session. No result was inferred or claimed. |
| R1 negative self-test | 8/8 historical R1 evidence; not re-run in R2 and not claimed as R2 evidence. |

## 6. Changed files and diff statistics (contract commit `2bd58fa`)

| File | Change |
|---|---|
| `docs/map-engine/DESIGN-THEME-contract-v0.3.md` | new, 1043 lines; full v0.2 content preserved with targeted R2 revisions |
| `docs/map-engine/DESIGN-THEME-contract-v0.2.md` | 2 lines (status line annotated as superseded; body untouched) |
| `docs/map-engine/DESIGN-THEME-conformance-vectors-v1.json` | +214 / -4 lines; new pinned groups and background ItemId annotations |
| `docs/map-engine/theme-conformance/verify_theme_conformance.py` | +174 / -4 lines; THRF/1 encoder, ASV classifier and groups K–N |
| `docs/map-engine/DESIGN-THEME-schema-v1.json` | unchanged |
| Three built-in theme definitions | unchanged |

Total for the contract commit: 4 files changed, 1425 insertions, 8 deletions. This report file is committed separately.

## 7. Scope declaration

No production code, Renderer implementation, database schema or migration, `plan.md`, PRA-01, DESIGN-SCENE contract or DESIGN-EXTENT contract was modified. No implementation PR was created and no branch was merged into master. The DESIGN-SCENE coordination point C-13 remains open and is not treated as resolved.

## 8. Git delivery proof

- Branch: `design/theme-system-contract`, worktree `C:/projects/theme-contract-r2`.
- Contract commit pushed: `2bd58faf53efd5ea705c2a47b4c3b1ba8a1f8650`; after push, local HEAD and `origin/design/theme-system-contract` both resolved to that SHA.
- The final delivery HEAD after this report commit is verified and reported in the final delivery message; local and remote are checked again after the last push.

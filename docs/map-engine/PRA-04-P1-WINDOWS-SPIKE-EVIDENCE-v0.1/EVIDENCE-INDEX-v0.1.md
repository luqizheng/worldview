# PRA-04 P1 Windows Spike — Archived Evidence Index V0.1

- Date: 2026-12-17
- Purpose: repository archive of the local Windows text shaping spike evidence, so the P1 result survives the ephemeral `%TEMP%` spike root.
- Spike result report: `../PRA-04-P1-WINDOWS-SPIKE-RESULT-v0.1.md` (archived **byte-identical**, see §1)
- Original spike root (unarchived, ephemeral): `C:\Users\Administrator\AppData\Local\Temp\worldview-pra04-spike\`
- Taskbook: `../PRA-04-P1-WINDOWS-TEXT-SHAPING-SPIKE-TASKBOOK-v0.1.md` (commit `08543a4c`)
- Archival commit performed on branch `docs/pra-04-text-label-design-v0.1` (PR #133), starting from exact remote HEAD `917604c48534a8a84f9b195ac784cfb274a38295`
- Archival mode: documentation/evidence only. The spike itself made no production source, package, font, schema, UI or Git change (see report §15).

## 1. Report integrity

The archived report is a **byte-identical copy** of the original local report:

| Item | SHA-256 |
|---|---|
| Original `…\worldview-pra04-spike\PRA-04-P1-WINDOWS-SPIKE-RESULT-v0.1.md` | `5477bbaa6750724da6a00bca1b5c86161e037df11d07af38f505ee3294150b57` |
| Archived `docs/map-engine/PRA-04-P1-WINDOWS-SPIKE-RESULT-v0.1.md` | `5477bbaa6750724da6a00bca1b5c86161e037df11d07af38f505ee3294150b57` |

Consequence: relative artifact paths inside the report (`evidence/…`, `artifacts/…`, `fonts/…`) refer to the original spike root layout. In this archive the same names live under `evidence/`, `artifacts/` and `fonts/` beside this index. The report text was not edited to rewrite those paths, precisely so the hash equality above proves provenance.

## 2. Selection policy (long-term review value)

**Archived in full — all 26 `evidence/` text/machine records.** They are the spike's designed evidence set (taskbook §13 deliverables 1–11): baseline capture, restore graph, package/native asset authority, API capability dump, glyph DTOs, scaling/same-frame/candidate-B/pixel/perf logs, font identity/cmap/license proofs. The `%TEMP%` root is ephemeral; everything not copied here would be silently lost, so nothing from the designed evidence set was dropped. This includes `evidence/fatal.txt` (an intermediate crash kept as an honesty record, resolved and rerun) and `evidence/50-perf.log` (stub pointer; real content in `probe-perf.log`).

**Curated subset — 20 of 93 `artifacts/*.png`.** Pixel determinism is proven by the logged BGRA hashes (`probe-render.log`, `probe-scale.log`), not by the images; the curated set preserves one visual witness per distinct evidence class:

- `A-*.png` (9): Option A corpus — one per case ZH-01, ZH-02, LA-01, LA-02, AR-01, MIX-01, CM-01, PU-01, FB-01 (repeat `-0` of 3 identical repeats);
- `B-AR-01-0.png`, `B-FB-01-0.png`: Option B samples evidencing the recorded A/B rasterization difference (report §8, §12.4);
- `F-optionA-drawglyphrun-f1/-f2-pan`, `F-optionB-leased-canvas-f1/-f2-pan`: same-frame viewport proof — anchor and camera-follow (pan) frames for both integration options;
- `F-scaled-1.5.png`, `S-scale-1-0/1.25-0/1.5-0/2-0.png`: RenderScaling 1.0/1.25/1.5/2.0 device-output witnesses (exactly-once scaling).

The other 73 PNGs are byte-identical repeats or redundant frames of the above classes (3 identical repeats per corpus case per option, `-1/-2`, plus scale repeats) and are not archived.

**Archived — 3 font license texts** (`fonts/LICENSE-noto-cjk.txt`, `fonts/LICENSE-noto-arabic.txt`, `fonts/LICENSE-noto-arabic-npm.txt`): required by taskbook §8/§11 license inventory.

**Deliberately NOT archived:**
- **Font binaries** (`fonts/*.ttf/otf`, incl. the 16.4 MB Noto Sans CJK SC): no production font asset may enter the repository by taskbook prohibition and the archival task order. Their identity is fully preserved as SHA-256 + version + size + license in `evidence/font-sha256.txt`, report §7, and `evidence/70-font-identity-cmap.txt`.
- **Spike throwaway project sources** (`avalonia-textlayout/`, `sameframe/`, `candidate-b/`, `reflprobe/`), `publish-desktop/`, `fontrepos/` caches: disposable experiment scaffolding; the archived logs and DTO dumps are the review evidence. `bin/`-style outputs carry no review value.
- The 73 redundant PNG repeats described above.

## 3. SHA-256 manifest of archived evidence (49 files)

Hashes were computed at the archived destination immediately after copy (Git Bash `sha256sum`, repo-root relative paths).

```
7f6aa6db7000fc93499091c4d5fb6c86346bf465817f732ee30c1b36bc3c265b  PRA-04-P1-WINDOWS-SPIKE-EVIDENCE-v0.1/evidence/00-git-baseline.txt
b3038c56c8b674fd7eddcbcd1505ae2578ebf72d58c87f62cdd4a5831b8a56c1  PRA-04-P1-WINDOWS-SPIKE-EVIDENCE-v0.1/evidence/01-dotnet-info.txt
49febfe1e055a7c7773003171da61e9a5b9076a15432117309633081dbbac523  PRA-04-P1-WINDOWS-SPIKE-EVIDENCE-v0.1/evidence/02-restore.log
f7950d21c84a811f63cd332894d77d10fe4d2f4a3a074912c6e67700d0c7bab5  PRA-04-P1-WINDOWS-SPIKE-EVIDENCE-v0.1/evidence/03-desktop-packages.txt
3a9ca715d339c6802d67cb25e872e6f7486585300867817235db3884b40d5095  PRA-04-P1-WINDOWS-SPIKE-EVIDENCE-v0.1/evidence/04-Desktop-project.assets.json
ebd2cdbdca11dad40ea747814d83ef93cce56f7b4b230dddd46866926b51d056  PRA-04-P1-WINDOWS-SPIKE-EVIDENCE-v0.1/evidence/05-baseline-builds.log
5b97f788f09f5d0fd858534eb98e2f8287683fd19be0a1d494f87d898095f96b  PRA-04-P1-WINDOWS-SPIKE-EVIDENCE-v0.1/evidence/10-api-capability.json
aa56d2afed38d4072515066a2de6c10bb2bc4f40870e89e1041a8ee955978c09  PRA-04-P1-WINDOWS-SPIKE-EVIDENCE-v0.1/evidence/10-api-capability.md
55067a4d3fbd655ecc29e659b6aa49d69ac3e2f503f24ee35110e3edc43d9326  PRA-04-P1-WINDOWS-SPIKE-EVIDENCE-v0.1/evidence/20-glyph-dtos.json
04231cf5a16513f26ef85d14c6f816941fdd143462c40fb7cdf7334ac13e987c  PRA-04-P1-WINDOWS-SPIKE-EVIDENCE-v0.1/evidence/21-glyph-dtos.md
413e4ba30504bca43a913ff6929499c763ccb25502bdf3ac6061592f35ff7ad2  PRA-04-P1-WINDOWS-SPIKE-EVIDENCE-v0.1/evidence/30-scaling.log
927da90e5967bc6701de14bb489e489d0949974168761b4283f68cb22647f0af  PRA-04-P1-WINDOWS-SPIKE-EVIDENCE-v0.1/evidence/35-lease-availability.txt
2501b6c95a1b3d41d0d1f9ed794f208a75c525c4ebd00742e2cee9cc3ea973db  PRA-04-P1-WINDOWS-SPIKE-EVIDENCE-v0.1/evidence/40-sameframe.log
4f7751ae32ebbf10297406395de2a7f239899c8f657578aa7e01abe5f92f1ae1  PRA-04-P1-WINDOWS-SPIKE-EVIDENCE-v0.1/evidence/50-perf.log
2a6cd44202787cfbeedf8c41e5626692f7bb0ce8a063af8d0e041227604ef3ab  PRA-04-P1-WINDOWS-SPIKE-EVIDENCE-v0.1/evidence/60-candidate-b.log
db934caca8875f149c0d095290ffc30a86388c1c57a2e893d9aeb5dca375fe78  PRA-04-P1-WINDOWS-SPIKE-EVIDENCE-v0.1/evidence/61-candidate-b-assets.json
1d5194622c2a8ee0a37387d6054ad031fd9e626a4bb6ea2dae597417b63aebe4  PRA-04-P1-WINDOWS-SPIKE-EVIDENCE-v0.1/evidence/70-font-identity-cmap.txt
b4e8e8a82ced6c7e73f3a0d1fef7fa2b11e85e97d128962ee07ab8d5dbd34422  PRA-04-P1-WINDOWS-SPIKE-EVIDENCE-v0.1/evidence/fatal.txt
efc8d29a1f8daaaf5f72382d379fe22d0d3f6ab0a5fadbf5759980dc1d5701c0  PRA-04-P1-WINDOWS-SPIKE-EVIDENCE-v0.1/evidence/font-sha256.txt
bfaa928a4cecb6f6f9b74deec91a8414d28f6ea0bed7ae3fd5bad6f118d24273  PRA-04-P1-WINDOWS-SPIKE-EVIDENCE-v0.1/evidence/probe-api.log
27e11fde295f1c8ad88f8c27537ef9196859729d07a2022b86f08f6d3606e1a0  PRA-04-P1-WINDOWS-SPIKE-EVIDENCE-v0.1/evidence/probe-fontprobe.log
ed819640138d046ed32989095441e2034676d24a2ed7d1e1611aae45673835d0  PRA-04-P1-WINDOWS-SPIKE-EVIDENCE-v0.1/evidence/probe-perf.log
0db9160361b502ebec4d42405d59c9b6ddec09a9474769ab6d9222be3d101446  PRA-04-P1-WINDOWS-SPIKE-EVIDENCE-v0.1/evidence/probe-render.log
6817f18d2a58c64ecdef79945b5af79c56741e32255c79392dbb3ae0679b0dfe  PRA-04-P1-WINDOWS-SPIKE-EVIDENCE-v0.1/evidence/probe-scale.log
853dc697b56357788ca2838e0d740035572093b202bc7d4983da1180ab0054fd  PRA-04-P1-WINDOWS-SPIKE-EVIDENCE-v0.1/evidence/probe-shape.log
a2d8d267106478f75cf78dedf63887d3e922f451d95693f7e710a303aedc1708  PRA-04-P1-WINDOWS-SPIKE-EVIDENCE-v0.1/evidence/probe-smoke.log
ae54492fc39a2e894d2c2c36875372b7575158d173478b9d57f4bee704f86cdc  PRA-04-P1-WINDOWS-SPIKE-EVIDENCE-v0.1/artifacts/A-AR-01-0.png
b62ec448a1061d967e04bb499f2fbbff6ef856d8f946ef80c19a45f360e90764  PRA-04-P1-WINDOWS-SPIKE-EVIDENCE-v0.1/artifacts/A-CM-01-0.png
f610a8287184caa7b72e62df6804efcf3372470b6af93e7d1d4160163e9f46f7  PRA-04-P1-WINDOWS-SPIKE-EVIDENCE-v0.1/artifacts/A-FB-01-0.png
cf64832535b5ecfbe64e2830b6dbfe5a4a8e94226dcafd9dc90a6488b4d83f0d  PRA-04-P1-WINDOWS-SPIKE-EVIDENCE-v0.1/artifacts/A-LA-01-0.png
ddee416f94a4894840f11293f58c0a0f4ef9a79a46ca90e3d282ca56d6244cad  PRA-04-P1-WINDOWS-SPIKE-EVIDENCE-v0.1/artifacts/A-LA-02-0.png
c47eb5919a5fc725ff91584a375d0929d41f65fc16ab1d763d41b4bbfe80297f  PRA-04-P1-WINDOWS-SPIKE-EVIDENCE-v0.1/artifacts/A-MIX-01-0.png
5b94a2aed5d2824e14ddab7ed3c37da885fcdf653f59580c99f37982ab02efee  PRA-04-P1-WINDOWS-SPIKE-EVIDENCE-v0.1/artifacts/A-PU-01-0.png
dc97a9dd2b65d335b4ff1ddf8d3d2cbddaf48c6958568a78f6af004bebed9a89  PRA-04-P1-WINDOWS-SPIKE-EVIDENCE-v0.1/artifacts/A-ZH-01-0.png
8142933e7755a7a9fe34eb48f67a426b3ede7bb500987e6660361340d9b5ca4e  PRA-04-P1-WINDOWS-SPIKE-EVIDENCE-v0.1/artifacts/A-ZH-02-0.png
f015fa5543efc71f5db48bdc15c9df0f2f8a235357b197300514a4c8a332eeda  PRA-04-P1-WINDOWS-SPIKE-EVIDENCE-v0.1/artifacts/B-AR-01-0.png
8881d7788c40abca1341332fd22652d63c5307a178d317e41bb7e969e4691100  PRA-04-P1-WINDOWS-SPIKE-EVIDENCE-v0.1/artifacts/B-FB-01-0.png
212be1c6622d37d034c729a7e6cd156c4259e18eca8cfb2ada6b89f6133a5fdb  PRA-04-P1-WINDOWS-SPIKE-EVIDENCE-v0.1/artifacts/F-optionA-drawglyphrun-f1.png
fc63c68d2ad21744a09d639c5ecbb6d5f4fd0a315e0fe5c4b7069e1634072287  PRA-04-P1-WINDOWS-SPIKE-EVIDENCE-v0.1/artifacts/F-optionA-drawglyphrun-f2-pan.png
49854b88cba2c9a4464a2674ec2e28ca6990287f104179bc02ac2fb25821e386  PRA-04-P1-WINDOWS-SPIKE-EVIDENCE-v0.1/artifacts/F-optionB-leased-canvas-f1.png
1c65106fc2afe7f221f2a396ae972caf7cfe9b40cf2c7c122e2a4d58c0a7db19  PRA-04-P1-WINDOWS-SPIKE-EVIDENCE-v0.1/artifacts/F-optionB-leased-canvas-f2-pan.png
acfa906f0d21bf02aa4abe54f7ac6732b309557ecbc3dfbae21867c569187d8c  PRA-04-P1-WINDOWS-SPIKE-EVIDENCE-v0.1/artifacts/F-scaled-1.5.png
127ba7c5c19f984c20d9d8f3972fe0af2f099db7e60da49a39ee3bb255cdddcb  PRA-04-P1-WINDOWS-SPIKE-EVIDENCE-v0.1/artifacts/S-scale-1-0.png
07f2c2d13587b8d3dff610732ed719ce4cfa9fd6e5505017073f510fefa28272  PRA-04-P1-WINDOWS-SPIKE-EVIDENCE-v0.1/artifacts/S-scale-1.25-0.png
005fa22765c0acca3d094da82e5990a55ec9f8f732ef9db3ba453a0c59cb6a1f  PRA-04-P1-WINDOWS-SPIKE-EVIDENCE-v0.1/artifacts/S-scale-1.5-0.png
8f68ea1cf1b6cb47bdabfd35e40753f86b4155c4eac2d2a9d18ea86414eee988  PRA-04-P1-WINDOWS-SPIKE-EVIDENCE-v0.1/artifacts/S-scale-2-0.png
f81a99a72ec5e64e3f74fad0db3df27ab69ab0edd4878368f83379d3e4fc9313  PRA-04-P1-WINDOWS-SPIKE-EVIDENCE-v0.1/fonts/LICENSE-noto-arabic-npm.txt
07fc70bfeb985cc1a87a8587d0a0c80bab11c86c9dc3fd95b6f0cb332f983e96  PRA-04-P1-WINDOWS-SPIKE-EVIDENCE-v0.1/fonts/LICENSE-noto-arabic.txt
88f117575237307bdd86a17ef15e21790fc9a662fe4dfb103ca1ca077f0d9982  PRA-04-P1-WINDOWS-SPIKE-EVIDENCE-v0.1/fonts/LICENSE-noto-cjk.txt
```

## 4. Deliverable → archived file map (taskbook §13)

| Taskbook deliverable | Original spike-root path | Archived path |
|---|---|---|
| 1. HEAD/status before+after | `evidence/00-git-baseline.txt` | `evidence/00-git-baseline.txt` |
| 2. Windows/SDK/runtime | `evidence/01-dotnet-info.txt` | `evidence/01-dotnet-info.txt` |
| 3. Dependency graph + native assets | `evidence/02-restore.log`, `03-desktop-packages.txt`, `04-Desktop-project.assets.json`, `05-baseline-builds.log`, `61-candidate-b-assets.json` | same names under `evidence/` |
| 4. API capability table | `evidence/10-api-capability.json/.md`, `probe-smoke.log`, `probe-fontprobe.log`, `probe-api.log` | same names under `evidence/` |
| 5. Candidate A prototype | `evidence/probe-shape.log`, `probe-render.log` | same names under `evidence/` |
| 6. Same-frame proof | `evidence/40-sameframe.log`, `35-lease-availability.txt`, `artifacts/F-*.png` | same names; `F-…f1/-f2-pan` for both options + `F-scaled-1.5.png` |
| 7. Glyph DTO examples | `evidence/20-glyph-dtos.json`, `21-glyph-dtos.md` | same names under `evidence/` |
| 8. Fallback + licenses | `evidence/70-font-identity-cmap.txt`, `font-sha256.txt`, `fonts/LICENSE-*` | same names under `evidence/` and `fonts/` |
| 9. CPU pixel / RenderScaling | `evidence/30-scaling.log`, `probe-scale.log`, `artifacts/S-scale-*.png`, `A-*.png`, `B-*.png` | logs under `evidence/`; curated PNG subset under `artifacts/` |
| 10. Candidate B decision | `evidence/60-candidate-b.log` | `evidence/60-candidate-b.log` |
| 11. Performance | `evidence/probe-perf.log`, `50-perf.log` | same names under `evidence/` |
| 12. Risks/recommendation | report §12, §0 | in the archived report |
| Spike throwaway source | `avalonia-textlayout/`, `sameframe/`, `candidate-b/`, `reflprobe/` | **not archived** (§2) |
| Fonts (pinned, OFL) | `fonts/*.ttf/.otf` | **not archived**; identity recorded in `evidence/font-sha256.txt` + report §7 |
| Published Desktop output | `publish-desktop/` | **not archived**; sizes recorded in report §11 |

## 5. Unverified / limitation records preserved

All report §12 risk and NOT-VERIFIED items remain part of the archived report and stay open records: real-window compositor frame not exercised, ligature feature toggle not verified, Candidate B patch-bump note, A/B rasterization difference, culture policy, single-line scope, `TextStart` derivation, disposal ownership, CJK subset strategy, macOS deferral. Design acceptance must weigh these; nothing in this archive upgrades P1 evidence into design acceptance or implementation authorization.

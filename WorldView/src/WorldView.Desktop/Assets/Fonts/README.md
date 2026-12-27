# Pinned PRA-04 map label fonts

These font binaries are embedded in `WorldView.Desktop` and referenced by exact bytes
(`TypefaceIdentity.ContentSha256`). Font selection and fallback are deterministic and never rely
on OS-installed fonts.

| File | Source | Version / license | Bytes | SHA-256 |
| --- | --- | --- | --- | --- |
| `NotoSansCJKsc-Regular.otf` | `https://github.com/notofonts/noto-cjk/raw/main/Sans/OTF/SimplifiedChinese/NotoSansCJKsc-Regular.otf` | Noto Sans CJK SC Regular 2.004; SIL OFL 1.1 (`OFL-NotoSansCJK.txt`) | 16,437,364 | `2c76254f6fc379fddfce0a7e84fb5385bb135d3e399294f6eeb6680d0365b74b` |
| `NotoSansArabic-Variable.ttf` | `https://raw.githubusercontent.com/google/fonts/main/ofl/notosansarabic/NotoSansArabic%5Bwdth%2Cwght%5D.ttf` | Noto Sans Arabic variable (default instance = Regular); SIL OFL 1.1 (`OFL-NotoSansArabic.txt`) | 844,676 | `63111b5b2e074dd48cc67692e0a2726d86ee94c1c37fe8598257b7b4e87e869e` |

Latin/default glyphs come from the Inter Regular face that ships in the pinned
`Avalonia.Fonts.Inter` 12.1.6 package (registered by `InterFontCollection`); its identity is
computed from the exact face bytes exposed by the resolved `GlyphTypeface`.

Resolver keys (`pra04-fontset-v1`):

- `pra04:inter-regular` → Inter Regular (NuGet `Avalonia.Fonts.Inter` 12.1.6)
- `pra04:noto-sans-cjk-sc-regular` → `NotoSansCJKsc-Regular.otf`
- `pra04:noto-sans-arabic-regular` → `NotoSansArabic-Variable.ttf` (default instance)

Fallback order for a code point not covered by the primary face: CJK → Arabic → Inter.
Font binaries are checked in because the pinned hashes are part of the shaping identity.
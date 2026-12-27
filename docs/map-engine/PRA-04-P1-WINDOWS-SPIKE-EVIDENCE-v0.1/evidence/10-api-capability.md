# PRA-04 P1 — Avalonia 12.1.6 API capability table (reflection dump)

## Avalonia.Media.TextFormatting.TextLayout — available-public

**Public properties:** 
- `Double LineHeight {get;}`
- `Double MaxWidth {get;}`
- `Double MaxHeight {get;}`
- `Int32 MaxLines {get;}`
- `Double LetterSpacing {get;}`
- `IReadOnlyList`1 TextLines {get;}`
- `Double Height {get;}`
- `Double Extent {get;}`
- `Double Baseline {get;}`
- `Double OverhangAfter {get;}`
- `Double OverhangLeading {get;}`
- `Double OverhangTrailing {get;}`
- `Double Width {get;}`
- `Double WidthIncludingTrailingWhitespace {get;}`

**Public methods:** 
- `Void Draw(DrawingContext context, Point origin)`
- `Rect HitTestTextPosition(Int32 textPosition)`
- `IEnumerable`1 HitTestTextRange(Int32 start, Int32 length)`
- `TextHitTestResult HitTestPoint(Point& point)`
- `Int32 GetLineIndexFromCharacterIndex(Int32 charIndex, Boolean trailingEdge)`
- `Void Dispose()`

**Public constructors:** 
- `(String text, Typeface typeface, Double fontSize, IBrush foreground, TextAlignment textAlignment, TextWrapping textWrapping, TextTrimming textTrimming, TextDecorationCollection textDecorations, FlowDirection flowDirection, Double maxWidth, Double maxHeight, Double lineHeight, Double letterSpacing, Int32 maxLines, FontFeatureCollection fontFeatures, IReadOnlyList`1 textStyleOverrides, TextRunCache textRunCache)`
- `(String text, Typeface typeface, Double fontSize, IBrush foreground, TextAlignment textAlignment, TextWrapping textWrapping, TextTrimming textTrimming, TextDecorationCollection textDecorations, FlowDirection flowDirection, Double maxWidth, Double maxHeight, Double lineHeight, Double letterSpacing, Int32 maxLines, FontFeatureCollection fontFeatures, IReadOnlyList`1 textStyleOverrides)`
- `(ITextSource textSource, TextParagraphProperties paragraphProperties, TextTrimming textTrimming, Double maxWidth, Double maxHeight, Int32 maxLines, TextRunCache textRunCache)`
- `(ITextSource textSource, TextParagraphProperties paragraphProperties, TextTrimming textTrimming, Double maxWidth, Double maxHeight, Int32 maxLines)`

## Avalonia.Media.TextFormatting.TextLine — available-public

**Public properties:** 
- `IReadOnlyList`1 TextRuns {get;}`
- `Int32 FirstTextSourceIndex {get;}`
- `Int32 Length {get;}`
- `TextLineBreak TextLineBreak {get;}`
- `Double Baseline {get;}`
- `Double Extent {get;}`
- `Boolean HasCollapsed {get;}`
- `Boolean HasOverflowed {get;}`
- `Double Height {get;}`
- `Int32 NewLineLength {get;}`
- `Double OverhangAfter {get;}`
- `Double OverhangLeading {get;}`
- `Double OverhangTrailing {get;}`
- `Double Start {get;}`
- `Int32 TrailingWhitespaceLength {get;}`
- `Double Width {get;}`
- `Double WidthIncludingTrailingWhitespace {get;}`

**Public methods:** 
- `Void Draw(DrawingContext drawingContext, Point lineOrigin)`
- `TextLine Collapse(TextCollapsingProperties[] collapsingPropertiesList)`
- `Void Justify(JustificationProperties justificationProperties)`
- `CharacterHit GetCharacterHitFromDistance(Double distance)`
- `Double GetDistanceFromCharacterHit(CharacterHit characterHit)`
- `CharacterHit GetNextCaretCharacterHit(CharacterHit characterHit)`
- `CharacterHit GetPreviousCaretCharacterHit(CharacterHit characterHit)`
- `CharacterHit GetBackspaceCaretCharacterHit(CharacterHit characterHit)`
- `IReadOnlyList`1 GetTextBounds(Int32 firstTextSourceCharacterIndex, Int32 textLength)`
- `Void Dispose()`

**Public constructors:** —

## Avalonia.Media.TextFormatting.TextRun — available-public

**Public properties:** 
- `Int32 Length {get;}`
- `ReadOnlyMemory`1 Text {get;}`
- `TextRunProperties Properties {get;}`

**Public methods:** —

**Public constructors:** —

## Avalonia.Media.TextFormatting.TextCharacters — available-public

**Public properties:** 
- `Int32 Length {get;}`
- `ReadOnlyMemory`1 Text {get;}`
- `TextRunProperties Properties {get;}`

**Public methods:** —

**Public constructors:** 
- `(String text, TextRunProperties textRunProperties)`
- `(ReadOnlyMemory`1 text, TextRunProperties textRunProperties)`

## Avalonia.Media.TextFormatting.ShapedTextCharacters — unavailable

**Public properties:** —

**Public methods:** —

**Public constructors:** —

## Avalonia.Media.TextFormatting.TextRunProperties — available-public

**Public properties:** 
- `Typeface Typeface {get;}`
- `Double FontRenderingEmSize {get;}`
- `TextDecorationCollection TextDecorations {get;}`
- `IBrush ForegroundBrush {get;}`
- `IBrush BackgroundBrush {get;}`
- `CultureInfo CultureInfo {get;}`
- `FontFeatureCollection FontFeatures {get;}`
- `BaselineAlignment BaselineAlignment {get;}`

**Public methods:** 
- `Boolean Equals(TextRunProperties other)`
- `Boolean Equals(Object obj)`
- `Int32 GetHashCode()`

**Public constructors:** —

## Avalonia.Media.TextFormatting.GenericTextRunProperties — available-public

**Public properties:** 
- `Typeface Typeface {get;}`
- `Double FontRenderingEmSize {get;}`
- `TextDecorationCollection TextDecorations {get;}`
- `IBrush ForegroundBrush {get;}`
- `IBrush BackgroundBrush {get;}`
- `FontFeatureCollection FontFeatures {get;}`
- `BaselineAlignment BaselineAlignment {get;}`
- `CultureInfo CultureInfo {get;}`

**Public methods:** 
- `Boolean Equals(TextRunProperties other)`
- `Boolean Equals(Object obj)`
- `Int32 GetHashCode()`

**Public constructors:** 
- `(Typeface typeface, Double fontRenderingEmSize, TextDecorationCollection textDecorations, IBrush foregroundBrush, IBrush backgroundBrush, BaselineAlignment baselineAlignment, CultureInfo cultureInfo, FontFeatureCollection fontFeatures)`

## Avalonia.Media.TextFormatting.TextParagraphProperties — available-public

**Public properties:** 
- `FlowDirection FlowDirection {get;}`
- `TextAlignment TextAlignment {get;}`
- `Double LineHeight {get;}`
- `Boolean FirstLineInParagraph {get;}`
- `Boolean AlwaysCollapsible {get;}`
- `TextRunProperties DefaultTextRunProperties {get;}`
- `TextDecorationCollection TextDecorations {get;}`
- `TextWrapping TextWrapping {get;}`
- `Double Indent {get;}`
- `Double ParagraphIndent {get;}`
- `Double DefaultIncrementalTab {get;}`
- `Double LetterSpacing {get;}`

**Public methods:** —

**Public constructors:** —

## Avalonia.Media.TextFormatting.GenericTextParagraphProperties — available-public

**Public properties:** 
- `FlowDirection FlowDirection {get;}`
- `TextAlignment TextAlignment {get;}`
- `Double LineHeight {get;}`
- `Boolean FirstLineInParagraph {get;}`
- `Boolean AlwaysCollapsible {get;}`
- `TextRunProperties DefaultTextRunProperties {get;}`
- `TextWrapping TextWrapping {get;}`
- `Double Indent {get;}`
- `Double LetterSpacing {get;}`
- `TextDecorationCollection TextDecorations {get;}`
- `Double ParagraphIndent {get;}`
- `Double DefaultIncrementalTab {get;}`

**Public methods:** —

**Public constructors:** 
- `(TextRunProperties defaultTextRunProperties, TextAlignment textAlignment, TextWrapping textWrapping, Double lineHeight, Double letterSpacing)`
- `(FlowDirection flowDirection, TextAlignment textAlignment, Boolean firstLineInParagraph, Boolean alwaysCollapsible, TextRunProperties defaultTextRunProperties, TextWrapping textWrapping, Double lineHeight, Double indent, Double letterSpacing)`
- `(TextParagraphProperties textParagraphProperties)`

## Avalonia.Media.TextFormatting.TextShaper — available-public

**Public properties:** 
- `TextShaper Current {get;}`

**Public methods:** 
- `ShapedBuffer ShapeText(ReadOnlyMemory`1 text, TextShaperOptions options)`
- `ShapedBuffer ShapeText(String text, TextShaperOptions options)`

**Public constructors:** 
- `(ITextShaperImpl platformImpl)`

## Avalonia.Media.TextFormatting.TextShaperOptions — available-public

**Public properties:** 
- `GlyphTypeface GlyphTypeface {get;}`
- `Double FontRenderingEmSize {get;}`
- `SByte BidiLevel {get;}`
- `CultureInfo Culture {get;}`
- `Double IncrementalTabWidth {get;}`
- `Double LetterSpacing {get;}`
- `IReadOnlyList`1 FontFeatures {get;}`

**Public methods:** 
- `String ToString()`
- `Int32 GetHashCode()`
- `Boolean Equals(Object obj)`
- `Boolean Equals(TextShaperOptions other)`

**Public constructors:** 
- `(GlyphTypeface typeface, Double fontRenderingEmSize, SByte bidiLevel, CultureInfo culture, Double incrementalTabWidth, Double letterSpacing, IReadOnlyList`1 fontFeatures)`

## Avalonia.Media.TextFormatting.TextLineBreak — available-public

**Public properties:** 
- `TextEndOfLine TextEndOfLine {get;}`
- `FlowDirection FlowDirection {get;}`
- `Boolean IsSplit {get;}`

**Public methods:** —

**Public constructors:** 
- `(TextEndOfLine textEndOfLine, FlowDirection flowDirection, Boolean isSplit)`

## Avalonia.Media.GlyphRun — available-public

**Public properties:** 
- `GlyphTypeface GlyphTypeface {get;}`
- `Double FontRenderingEmSize {get;set;}`
- `Rect Bounds {get;}`
- `Rect InkBounds {get;}`
- `GlyphRunMetrics Metrics {get;}`
- `Point BaselineOrigin {get;set;}`
- `ReadOnlyMemory`1 Characters {get;set;}`
- `IReadOnlyList`1 GlyphInfos {get;set;}`
- `Int32 BiDiLevel {get;set;}`
- `Boolean IsLeftToRight {get;}`

**Public methods:** 
- `Geometry BuildGeometry()`
- `Double GetDistanceFromCharacterHit(CharacterHit characterHit)`
- `CharacterHit GetCharacterHitFromDistance(Double distance, Boolean& isInside)`
- `CharacterHit GetNextCaretCharacterHit(CharacterHit characterHit)`
- `CharacterHit GetPreviousCaretCharacterHit(CharacterHit characterHit)`
- `Int32 FindGlyphIndex(Int32 characterIndex)`
- `CharacterHit FindNearestCharacterHit(Int32 index, Double& width)`
- `Void Dispose()`
- `IReadOnlyList`1 GetIntersections(Single lowerLimit, Single upperLimit)`
- `IImmutableGlyphRunReference TryCreateImmutableGlyphRunReference()`

**Public constructors:** 
- `(GlyphTypeface glyphTypeface, Double fontRenderingEmSize, ReadOnlyMemory`1 characters, IReadOnlyList`1 glyphIndices, Nullable`1 baselineOrigin, Int32 biDiLevel)`
- `(GlyphTypeface glyphTypeface, Double fontRenderingEmSize, ReadOnlyMemory`1 characters, IReadOnlyList`1 glyphInfos, Nullable`1 baselineOrigin, Int32 biDiLevel)`

## Avalonia.Media.GlyphTypeface — available-public

**Public properties:** 
- `String FamilyName {get;}`
- `String TypographicFamilyName {get;}`
- `IReadOnlyDictionary`2 FamilyNames {get;}`
- `IReadOnlyDictionary`2 FaceNames {get;}`
- `CharacterToGlyphMap CharacterToGlyphMap {get;}`
- `FontMetrics Metrics {get;}`
- `FontWeight Weight {get;}`
- `FontStyle Style {get;}`
- `FontStretch Stretch {get;}`
- `FontSimulations FontSimulations {get;}`
- `Int32 GlyphCount {get;}`
- `IReadOnlyList`1 SupportedFeatures {get;}`
- `UnicodeRange SupportedUnicodeRange {get;}`
- `FontCodePageCoverage CodePageCoverage {get;}`
- `ReadOnlySpan`1 DesignLanguages {get;}`
- `ReadOnlySpan`1 SupportedLanguages {get;}`
- `IPlatformTypeface PlatformTypeface {get;}`
- `ITextShaperTypeface TextShaperTypeface {get;}`

**Public methods:** 
- `Boolean DeclaresLanguageCoverage(CultureInfo culture)`
- `Boolean SupportsScript(Script script)`
- `Boolean CanShapeScript(Script script)`
- `Boolean TryGetHorizontalGlyphAdvance(UInt16 glyphId, UInt16& advance)`
- `Boolean TryGetHorizontalGlyphAdvances(ReadOnlySpan`1 glyphIds, Span`1 advances)`
- `Boolean TryGetGlyphMetrics(UInt16 glyph, GlyphMetrics& metrics)`
- `Boolean TryGetGlyphMetrics(ReadOnlySpan`1 glyphIds, Span`1 metrics)`
- `Void Dispose()`

**Public constructors:** 
- `(IPlatformTypeface typeface, FontSimulations fontSimulations)`

## Avalonia.Media.IGlyphTypeface — unavailable

**Public properties:** —

**Public methods:** —

**Public constructors:** —

## Avalonia.Media.FontMetrics — available-public

**Public properties:** 
- `UInt16 DesignEmHeight {get;set;}`
- `Boolean IsFixedPitch {get;set;}`
- `Int32 Ascent {get;set;}`
- `Int32 Descent {get;set;}`
- `Int32 LineGap {get;set;}`
- `Int32 LineSpacing {get;}`
- `Int32 UnderlinePosition {get;set;}`
- `Int32 UnderlineThickness {get;set;}`
- `Int32 StrikethroughPosition {get;set;}`
- `Int32 StrikethroughThickness {get;set;}`

**Public methods:** 
- `String ToString()`
- `Int32 GetHashCode()`
- `Boolean Equals(Object obj)`
- `Boolean Equals(FontMetrics other)`

**Public constructors:** —

## Avalonia.Media.GlyphMetrics — available-public

**Public properties:** 
- `Int32 XBearing {get;set;}`
- `Int32 YBearing {get;set;}`
- `UInt16 Width {get;set;}`
- `UInt16 Height {get;set;}`

**Public methods:** 
- `String ToString()`
- `Int32 GetHashCode()`
- `Boolean Equals(Object obj)`
- `Boolean Equals(GlyphMetrics other)`

**Public constructors:** —

## Avalonia.Media.FontManager — available-public

**Public properties:** 
- `FontManager Current {get;}`
- `FontFamily DefaultFontFamily {get;}`
- `IFontCollection SystemFonts {get;}`

**Public methods:** 
- `Boolean TryGetGlyphTypeface(Typeface typeface, GlyphTypeface& glyphTypeface)`
- `Void AddFontCollection(IFontCollection fontCollection)`
- `Void RemoveFontCollection(Uri key)`
- `Boolean TryMatchCharacter(Int32 codepoint, FontStyle fontStyle, FontWeight fontWeight, FontStretch fontStretch, FontFamily fontFamily, CultureInfo culture, Typeface& typeface)`

**Public constructors:** 
- `(IFontManagerImpl platformImpl)`

## Avalonia.Media.FontManagerOptions — available-public

**Public properties:** 
- `String DefaultFamilyName {get;set;}`
- `IReadOnlyList`1 FontFallbacks {get;set;}`
- `IReadOnlyDictionary`2 FontFamilyMappings {get;set;}`

**Public methods:** —

**Public constructors:** 
- `()`

## Avalonia.Media.FontFallback — available-public

**Public properties:** 
- `FontFamily FontFamily {get;set;}`
- `UnicodeRange UnicodeRange {get;set;}`

**Public methods:** —

**Public constructors:** 
- `()`

## Avalonia.Media.FontFamily — available-public

**Public properties:** 
- `FontFamily Default {get;}`
- `String Name {get;}`
- `FamilyNameCollection FamilyNames {get;}`
- `FontFamilyKey Key {get;}`
- `IReadOnlyList`1 FamilyTypefaces {get;}`

**Public methods:** 
- `FontFamily Parse(String s)`
- `FontFamily Parse(String s, Uri baseUri)`
- `String ToString()`
- `Int32 GetHashCode()`
- `Boolean Equals(Object obj)`

**Public constructors:** 
- `(String name)`
- `(Uri baseUri, String name)`

## Avalonia.Media.Typeface — available-public

**Public properties:** 
- `Typeface Default {get;}`
- `FontFamily FontFamily {get;}`
- `FontStyle Style {get;}`
- `FontWeight Weight {get;}`
- `FontStretch Stretch {get;}`
- `GlyphTypeface GlyphTypeface {get;}`

**Public methods:** 
- `Boolean Equals(Object obj)`
- `Boolean Equals(Typeface other)`
- `Int32 GetHashCode()`
- `Typeface Normalize(String& normalizedFamilyName)`
- `String ToString()`

**Public constructors:** 
- `(FontFamily fontFamily, FontStyle style, FontWeight weight, FontStretch stretch)`
- `(String fontFamilyName, FontStyle style, FontWeight weight, FontStretch stretch)`

## Avalonia.Media.Fonts.PinnedFontCollection — unavailable

**Public properties:** —

**Public methods:** —

**Public constructors:** —

## Avalonia.Media.Fonts.EmbeddedFontCollection — available-public

**Public properties:** 
- `Uri Key {get;}`
- `Int32 Count {get;}`
- `FontFamily Item {get;}`

**Public methods:** 
- `Boolean TryMatchCharacter(Int32 codepoint, FontStyle style, FontWeight weight, FontStretch stretch, String familyName, CultureInfo culture, Typeface& match)`
- `Boolean TryCreateSyntheticGlyphTypeface(GlyphTypeface glyphTypeface, FontStyle style, FontWeight weight, FontStretch stretch, GlyphTypeface& syntheticGlyphTypeface)`
- `IEnumerator`1 GetEnumerator()`
- `Boolean TryGetGlyphTypeface(String familyName, FontStyle style, FontWeight weight, FontStretch stretch, GlyphTypeface& glyphTypeface)`
- `Boolean TryGetFamilyTypefaces(String familyName, IReadOnlyList`1& familyTypefaces)`
- `Boolean TryGetNearestMatch(String familyName, FontStyle style, FontWeight weight, FontStretch stretch, GlyphTypeface& glyphTypeface)`
- `Boolean TryAddGlyphTypeface(GlyphTypeface glyphTypeface)`
- `Boolean TryAddGlyphTypeface(GlyphTypeface glyphTypeface, FontCollectionKey key)`
- `Boolean TryAddGlyphTypeface(Stream stream, GlyphTypeface& glyphTypeface)`
- `Boolean TryAddFontSource(Uri source)`

**Public constructors:** 
- `(Uri key, Uri source)`

## Avalonia.Media.Fonts.IFontCollection — available-public

**Public properties:** 
- `Uri Key {get;}`

**Public methods:** 
- `Boolean TryGetGlyphTypeface(String familyName, FontStyle style, FontWeight weight, FontStretch stretch, GlyphTypeface& glyphTypeface)`
- `Boolean TryMatchCharacter(Int32 codepoint, FontStyle fontStyle, FontWeight fontWeight, FontStretch fontStretch, String familyName, CultureInfo culture, Typeface& typeface)`
- `Boolean TryGetFamilyTypefaces(String familyName, IReadOnlyList`1& familyTypefaces)`
- `Boolean TryCreateSyntheticGlyphTypeface(GlyphTypeface glyphTypeface, FontStyle style, FontWeight weight, FontStretch stretch, GlyphTypeface& syntheticGlyphTypeface)`
- `Boolean TryGetNearestMatch(String familyName, FontStyle style, FontWeight weight, FontStretch stretch, GlyphTypeface& glyphTypeface)`

**Public constructors:** —

## Avalonia.Media.TextDirection — unavailable

**Public properties:** —

**Public methods:** —

**Public constructors:** —

## Avalonia.Media.FlowDirection — available-public

**Public properties:** —

**Public methods:** 
- `Boolean HasFlag(Enum flag)`
- `Boolean Equals(Object obj)`
- `Int32 GetHashCode()`
- `Int32 CompareTo(Object target)`
- `String ToString()`
- `String ToString(String format)`
- `String ToString(IFormatProvider provider)`
- `String ToString(String format, IFormatProvider provider)`
- `TypeCode GetTypeCode()`

**Public constructors:** —

## Avalonia.Media.Immutable.ImmutableGlyphRunReference — unavailable

**Public properties:** —

**Public methods:** —

**Public constructors:** —

## Avalonia.Media.TextAlignment — available-public

**Public properties:** —

**Public methods:** 
- `Boolean HasFlag(Enum flag)`
- `Boolean Equals(Object obj)`
- `Int32 GetHashCode()`
- `Int32 CompareTo(Object target)`
- `String ToString()`
- `String ToString(String format)`
- `String ToString(IFormatProvider provider)`
- `String ToString(String format, IFormatProvider provider)`
- `TypeCode GetTypeCode()`

**Public constructors:** —

## Avalonia.Skia.SkiaFontManagerImpl — unavailable

**Public properties:** —

**Public methods:** —

**Public constructors:** —

## Avalonia.Skia.SKTypeface — unavailable

**Public properties:** —

**Public methods:** —

**Public constructors:** —

## Avalonia.Skia.GlyphRunImpl — available-public

**Public properties:** 
- `Double FontRenderingEmSize {get;}`
- `Point BaselineOrigin {get;}`
- `Rect Bounds {get;}`

**Public methods:** 
- `SKTextBlob GetTextBlob(TextOptions textOptions, RenderOptions renderOptions)`
- `Void Dispose()`
- `IReadOnlyList`1 GetIntersections(Single lowerLimit, Single upperLimit)`

**Public constructors:** 
- `(GlyphTypeface glyphTypeface, Double fontRenderingEmSize, IReadOnlyList`1 glyphInfos, Point baselineOrigin)`

## Avalonia.Skia.DrawingContextImpl — available-public

**Public properties:** 
- `GRContext GrContext {get;}`
- `SKCanvas Canvas {get;}`
- `SKSurface Surface {get;}`
- `RenderOptions RenderOptions {get;set;}`
- `TextOptions TextOptions {get;set;}`
- `Matrix Transform {get;set;}`

**Public methods:** 
- `Void Clear(Color color)`
- `Void DrawBitmap(IBitmapImpl source, Double opacity, Rect sourceRect, Rect destRect)`
- `Void DrawBitmap(IBitmapImpl source, IBrush opacityMask, Rect opacityMaskRect, Rect destRect)`
- `Void DrawLine(IPen pen, Point p1, Point p2)`
- `Void DrawGeometry(IBrush brush, IPen pen, IGeometryImpl geometry)`
- `Void DrawRectangle(IExperimentalAcrylicMaterial material, RoundedRect rect)`
- `Void DrawRectangle(IBrush brush, IPen pen, RoundedRect rect, BoxShadows boxShadows)`
- `Void DrawRegion(IBrush brush, IPen pen, IPlatformRenderInterfaceRegion region)`
- `Void DrawEllipse(IBrush brush, IPen pen, Rect rect)`
- `Void DrawGlyphRun(IBrush foreground, IGlyphRunImpl glyphRun)`
- `IDrawingContextLayerImpl CreateLayer(PixelSize size)`
- `Void PushClip(Rect clip)`
- `Void PushClip(RoundedRect clip)`
- `Void PushClip(IPlatformRenderInterfaceRegion region)`
- `Void PopClip()`
- `Void PushLayer(Rect bounds)`
- `Void PopLayer()`
- `Void PushOpacity(Double opacity, Nullable`1 bounds)`
- `Void PopOpacity()`
- `Void PushRenderOptions(RenderOptions renderOptions)`
- `Void PushTextOptions(TextOptions textOptions)`
- `Void PopRenderOptions()`
- `Void PopTextOptions()`
- `Void Dispose()`
- `Void PushGeometryClip(IGeometryImpl clip)`
- `Void PopGeometryClip()`
- `Void PushOpacityMask(IBrush mask, Rect bounds)`
- `Void PopOpacityMask()`
- `Object GetFeature(Type t)`
- `Void PushEffect(Nullable`1 effectClipRect, IEffect effect)`
- `Void PopEffect()`

**Public constructors:** 
- `(CreateInfo createInfo, IDisposable[] disposables)`

## Avalonia.Skia.ISkiaSharpApiLeaseFeature — available-public

**Public properties:** —

**Public methods:** 
- `ISkiaSharpApiLease Lease()`

**Public constructors:** —


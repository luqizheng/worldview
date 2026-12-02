using System;
using System.Text;
using System.Text.Json;
using WorldView.Domain.Assets;
using WorldView.Domain.Geometry;
using WorldView.Domain.Maps;
using WorldView.Domain.Persistence;
using Xunit;

namespace WorldView.Domain.Tests.Geometry;

/// <summary>
/// PA-05 — 精确 Decimal geometry 序列化与 B3/B4′ 的 Domain 边界测试（任务书 §6.7）：
/// 无指数 token 解析、binary64 碰撞向量、B3 网格/系数上界、B4′ 相等边界、
/// 环闭合精确判断、writer→reader 往返、Extent 外坐标合法性（Extent 不是 fence）。
/// </summary>
public sealed class ExactGeometryCoordinatesTests
{
    private const string ProfileId = "test-pa05:precision-v1";

    private static CoordinatePrecisionProfileRecord Profile(
        int pStar = 2,
        decimal q = 0.05m) => new()
    {
        ProfileId = ProfileId,
        Version = 1,
        CoordinateUnit = "world-unit",
        AxisOrder = SpatialAxisOrder.XY,
        NumericRepresentation = $"decimal-fixed/{pStar}",
        MaximumAbsoluteQuantizationError = q,
        RoundingMode = MidpointRounding.ToEven,
        MinimumAuthoringTolerance = q * 10m,
        SmallestMeaningfulFeatureSize = q * 20m,
    };

    private static void Envelope(
        string body,
        Action<string> assert)
    {
        var json = "{\"format_id\":\"" + GeometryAssetEnvelope.FormatId + "\",\"format_version\":1,"
            + "\"spatial_reference_id\":\"sr\",\"axis_order\":\"XY\",\"unit\":\"world-unit\","
            + "\"coordinate_precision_profile_id\":\"" + ProfileId + "\","
            + "\"geometry_family\":\"point\",\"dimension\":2,\"body\":" + body + "}";
        assert(json);
    }

    private static void AcceptsBody(string body, CoordinatePrecisionProfileRecord? profile = null) =>
        Envelope(body, json => GeometryAssetEnvelope.ValidateAndDescribe(json, profile ?? Profile()));

    private static CoreDomainDataException RejectsBody(string body, CoordinatePrecisionProfileRecord? profile = null) =>
        Assert.Throws<CoreDomainDataException>(() =>
            Envelope(body, json => GeometryAssetEnvelope.ValidateAndDescribe(json, profile ?? Profile())));

    // ---- 无指数 token 解析 ----

    [Theory]
    [InlineData("0")]
    [InlineData("-0")]
    [InlineData("1")]
    [InlineData("-1")]
    [InlineData("0.5")]
    [InlineData("-0.05")]
    [InlineData("79228162514264337593543950335")]
    [InlineData("-79228162514264337593543950335")]
    [InlineData("0.0000000000000000000000000001")]
    public void NumberToken_AcceptsCanonicalJsonDecimalLexemes(string token)
    {
        Assert.True(ExactGeometryCoordinates.TryParseNumberToken(token, out var value));
        Assert.Equal(decimal.Parse(token, System.Globalization.CultureInfo.InvariantCulture), value);
    }

    [Theory]
    [InlineData("1e5")]
    [InlineData("1E-5")]
    [InlineData("1e400")]
    [InlineData("+1")]
    [InlineData("01")]
    [InlineData("00.5")]
    [InlineData("1.")]
    [InlineData(".5")]
    [InlineData("1.2.3")]
    [InlineData(" 1")]
    [InlineData("1 ")]
    [InlineData("NaN")]
    [InlineData("Infinity")]
    [InlineData("")]
    public void NumberToken_RejectsExponentAndNonV1LexicalForms(string token)
    {
        Assert.False(ExactGeometryCoordinates.TryParseNumberToken(token, out _));
    }

    [Fact]
    public void NumberToken_DistinctDecimalsThatCollapseInBinary64_StayDistinct()
    {
        Assert.True(ExactGeometryCoordinates.TryParseNumberToken("1", out var one));
        Assert.True(ExactGeometryCoordinates.TryParseNumberToken("1.0000000000000001", out var collision));
        // 两个 Decimal 在 binary64 中折叠为同一 double，但精确解析保持不同。
        Assert.Equal(1.0000000000000001m, collision);
        Assert.NotEqual(one, collision);
        Assert.Equal((double)one, (double)collision); // binary64 视角确实无法区分
    }

    // ---- FIX1：原始 token 的 BigInteger 精确解析（不经 decimal.TryParse 舍入）----

    [Fact]
    public void NumberToken_TwentyNineSignificantDigits_ParseExactly_AndB3SeesTheRawValue()
    {
        // 28 位小数（29 位有效数字，系数 10^28+1 @ scale 28）恰好可表示：精确解析
        // 原样保留全部有效数字；B3 针对原始精确值执行，不经过任何舍入。
        const string token = "1.0000000000000000000000000001";
        Assert.True(ExactGeometryCoordinates.TryParseNumberToken(token, out var value));

        var parts = ExactDecimalText.GetParts(value);
        Assert.Equal(
            System.Numerics.BigInteger.Parse("10000000000000000000000000001", System.Globalization.CultureInfo.InvariantCulture),
            parts.Coefficient);
        Assert.Equal(28, parts.Scale);
        Assert.Equal(token, ExactDecimalText.Format(value));

        // B3（p*=0）：精确值 1+10^-28 不在整数网格 → 拒绝（B3 必须看到原始值）。
        Assert.Throws<CoreDomainDataException>(() =>
            ExactGeometryCoordinates.RequireOnGridWithinCoefficient(value, 0));
        // 对照：在 p*=28 网格上（scale 28）→ 通过。
        ExactGeometryCoordinates.RequireOnGridWithinCoefficient(value, 28);
    }

    [Theory]
    [InlineData("1.000000000000000000000000000001")]   // scale 29（尾随数字非零，规范化无效）
    [InlineData("0.0000000000000000000000000000001")]  // scale 31；旧实现会舍入成 0
    [InlineData("0.00000000000000000000000000000001")] // scale 32；规范化后仍 > 28
    [InlineData("79228162514264337593543950336")]      // 系数 = 2^96 > 2^96−1
    [InlineData("-1.000000000000000000000000000001")]  // 负号 + 超精度
    public void NumberToken_NotExactlyRepresentable_IsRejectedWithoutRounding(string token)
    {
        Assert.False(ExactGeometryCoordinates.TryParseNumberToken(token, out _));
    }

    [Fact]
    public void NumberToken_TrailingZeros_NormalizeExactly()
    {
        Assert.True(ExactGeometryCoordinates.TryParseNumberToken("1.2300", out var trailing));
        Assert.Equal(1.23m, trailing);
        Assert.True(ExactGeometryCoordinates.TryParseNumberToken("1.00000000000000000000000000000", out var zeroRun));
        Assert.Equal(1m, zeroRun);
        Assert.True(ExactGeometryCoordinates.TryParseNumberToken("-0.000", out var negativeZero));
        Assert.Equal(0m, negativeZero); // 负零单表示（§8.5）：解析规范为无符号零
        Assert.True(ExactGeometryCoordinates.TryParseNumberToken("-1.2300", out var negativeTrailing));
        Assert.Equal(-1.23m, negativeTrailing);
        Assert.True(ExactGeometryCoordinates.TryParseNumberToken("0.5000000000000000000000000000", out var padded));
        Assert.Equal(0.5m, padded);
    }

    [Fact]
    public void NumberToken_DecimalBoundaryVectors_AcceptExactAndRejectBeyond()
    {
        // 最大系数（= decimal.MaxValue，scale 0）精确接受；+1 拒绝。
        Assert.True(ExactGeometryCoordinates.TryParseNumberToken("79228162514264337593543950335", out var max));
        Assert.Equal(decimal.MaxValue, max);
        Assert.False(ExactGeometryCoordinates.TryParseNumberToken("79228162514264337593543950336", out _));
        Assert.True(ExactGeometryCoordinates.TryParseNumberToken("-79228162514264337593543950335", out var min));
        Assert.Equal(decimal.MinValue, min);

        // scale 28 合法边界：M_max(28) = (2^96−1)·10^-28 精确接受（29 位有效数字）。
        Assert.True(ExactGeometryCoordinates.TryParseNumberToken("7.9228162514264337593543950335", out var maxScale28));
        Assert.Equal(28, ExactDecimalText.GetParts(maxScale28).Scale);
        Assert.Equal("7.9228162514264337593543950335", ExactDecimalText.Format(maxScale28));

        // scale 28 最小幅度的镜像 -10^-28 精确接受。
        Assert.True(ExactGeometryCoordinates.TryParseNumberToken("-0.0000000000000000000000000001", out var minScale28));
        Assert.Equal(-0.0000000000000000000000000001m, minScale28);
    }

    [Fact]
    public void Envelope_RoundingOntoGridToken_CannotBypassB3()
    {
        // 回归核心（复审 P1 原例）：token "1.00000000000000000000000000001" 为 29 位
        // 小数、不可精确表示。旧实现 decimal.TryParse 静默舍入为 scale-28 的
        // 1.0000000000000000000000000000（规范化后恰为 1，落在任意 p* 网格上）
        // → B3 通过、坐标被静默接受。精确解析 fail-closed：token 层即拒绝。
        var error = RejectsBody("[1.00000000000000000000000000001,0]");
        Assert.Contains("不是 V1 支持", error.Message);

        // 超精度小坐标同理（10^-31；旧实现舍入成 0 → 任意 p* 网格通过）。
        var tiny = RejectsBody("[0.0000000000000000000000000000001,0]");
        Assert.Contains("不是 V1 支持", tiny.Message);

        // 对照：数学值相同的合法 token（整数 1）精确解析后按真实值上网格 → 通过。
        AcceptsBody("[1,0]");
    }

    [Fact]
    public void Envelope_BeyondSignificanceToken_IsRejectedNotRoundedOntoGrid()
    {
        // 旧实现将 29 位小数 token 舍入成 scale-28 全零小数（规范化 = 1）——在 p*=1
        // 网格上恰好合法且通过 B4′；精确解析 fail-closed，绝不放行舍入值。
        var error = RejectsBody("[1.00000000000000000000000000001,0]", Profile(pStar: 1, q: 0.05m));
        Assert.Contains("不是 V1 支持", error.Message);
    }

    // ---- p* 解析 ----

    [Fact]
    public void DecimalPlaces_ParsesExactFixedToken()
    {
        Assert.Equal(0, ExactGeometryCoordinates.ParseDecimalPlaces("decimal-fixed/0"));
        Assert.Equal(28, ExactGeometryCoordinates.ParseDecimalPlaces("decimal-fixed/28"));
    }

    [Theory]
    [InlineData("decimal")]
    [InlineData("decimal-fixed/")]
    [InlineData("decimal-fixed/29")]
    [InlineData("decimal-fixed/007")]
    [InlineData("decimal-fixed/-1")]
    [InlineData("decimal-fixed/1.5")]
    [InlineData("decimal-fixed/x")]
    [InlineData("")]
    public void DecimalPlaces_FailsClosedOnNonCanonicalTokens(string token)
    {
        Assert.Throws<CoreDomainDataException>(() => ExactGeometryCoordinates.ParseDecimalPlaces(token));
    }

    // ---- B3：网格与系数上界 ----

    [Fact]
    public void B3_RejectsOffGridCoordinate()
    {
        // p*=2：0.001 不在 10^-2 网格上（scale 3 > 2）。
        var error = RejectsBody("[0.001,0]");
        Assert.Contains("网格", error.Message);
    }

    [Fact]
    public void B3_AcceptsCoefficientAtUpperBound_AndRejectsOneUnitBeyond()
    {
        // decimal.MaxValue 精确等于 2^96−1（scale 0）：p*=0 时 k 恰在上界，接受。
        ExactGeometryCoordinates.RequireOnGridWithinCoefficient(decimal.MaxValue, 0);

        // p*=1：(2^96−1)/10 的最近网格点仍在上界内（k = 2^96−1）。
        ExactGeometryCoordinates.RequireOnGridWithinCoefficient(7922816251426433759354395033.5m, 1);

        // 一个单位越界：k = 2^96−9 > 2^96−1（该 Decimal 合法但缩放系数越界）→ 拒绝。
        Assert.Throws<CoreDomainDataException>(() =>
            ExactGeometryCoordinates.RequireOnGridWithinCoefficient(7922816251426433759354395033.6m, 1));
    }

    [Fact]
    public void B3_RejectsCoordinateBeyondCoefficientBound()
    {
        // p*=28 时最大幅度是 2^96−1 个 10^-28；Magnitude 29 位且 scale>0 必然越界。
        Assert.Throws<CoreDomainDataException>(() =>
            ExactGeometryCoordinates.RequireOnGridWithinCoefficient(7.9228162514264337593543950336m, 28));
    }

    // ---- B4′：逐坐标转换预算 ----

    [Fact]
    public void B4_AcceptsExactBoundaryEquality()
    {
        // Q=0.05：|x| ≤ 0.05·2^53 = 450359962737049.6（§8.3 例）；等式边界 450359962737049.6 接受。
        var boundary = 450359962737049.6m;
        ExactGeometryCoordinates.RequireWithinConversionBudget(boundary, 1, 0.05m);
        AcceptsBody($"[{boundary},0]", Profile(pStar: 1, q: 0.05m));
    }

    [Fact]
    public void B4_RejectsOneQuantumBeyondBoundary()
    {
        // 450359962737049.7 = 边界 + 0.1（p*=1 的一个量化单位）→ 拒绝。
        var beyond = 450359962737049.7m;
        Assert.Throws<CoreDomainDataException>(() =>
            ExactGeometryCoordinates.RequireWithinConversionBudget(beyond, 1, 0.05m));
        var error = RejectsBody($"[{beyond},0]", Profile(pStar: 1, q: 0.05m));
        Assert.Contains("B4", error.Message);
        // B3 层面同一坐标在网格上——拒绝只能来自 B4′ 预算。
        ExactGeometryCoordinates.RequireOnGridWithinCoefficient(beyond, 1);
    }

    [Fact]
    public void B4_EvaluatesEachCoordinateIndependently()
    {
        // 同一 position 内 x 在预算内、y 超出 → 拒绝（逐坐标，不做整体包络）。
        var error = RejectsBody("[0,450359962737049.7]", Profile(pStar: 1, q: 0.05m));
        Assert.Contains("B4", error.Message);
    }

    // ---- Extent 不是 geometry fence ----

    [Fact]
    public void CoordinateOutsideAnyDeclaredExtent_PassesWhenB3B4Hold()
    {
        // 校验器从不接收/检查 Extent；只要 B3/B4′ 成立，任意远处坐标合法。
        AcceptsBody("[450359962737049.6,0]", Profile(pStar: 1, q: 0.05m));
        AcceptsBody("[1000000000,1000000000]", Profile(pStar: 2, q: 0.05m));
    }

    // ---- 环闭合：精确判断 ----

    [Fact]
    public void PolygonRingClosure_IsDecidedExactly_NotByBinary64Collision()
    {
        // 碰撞对：450359962737049.61 与 .62 都落在同一 binary64 值上（该幅度的 ulp = 0.03125），
        // 但作为 Decimal 相差一个 p*=2 量化单位。Q=1000 保证 B4′ 不先拒绝。
        var profile = Profile(pStar: 2, q: 1000m);
        const string firstX = "450359962737049.61";
        const string lastX = "450359962737049.62";
        Assert.Equal((double)decimal.Parse(firstX), (double)decimal.Parse(lastX));
        Assert.NotEqual(decimal.Parse(firstX), decimal.Parse(lastX));

        string Ring(string first, string last) =>
            "{\"format_id\":\"" + GeometryAssetEnvelope.FormatId + "\",\"format_version\":1,"
            + "\"spatial_reference_id\":\"sr\",\"axis_order\":\"XY\",\"unit\":\"world-unit\","
            + "\"coordinate_precision_profile_id\":\"" + ProfileId + "\","
            + "\"geometry_family\":\"polygon\",\"dimension\":2,"
            + "\"body\":[[[" + first + ",0],[0,0],[0,10],[" + last + ",0]]]}";

        // 首尾精确相等 → 闭合。
        GeometryAssetEnvelope.ValidateAndDescribe(Ring(firstX, firstX), profile);

        // 首尾 binary64 相等但精确不等 → 未闭合（精确判断，不用 binary64）。
        var error = Assert.Throws<CoreDomainDataException>(() =>
            GeometryAssetEnvelope.ValidateAndDescribe(Ring(firstX, lastX), profile));
        Assert.Contains("未闭合", error.Message);
    }

    // ---- Writer → Reader 往返 ----

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(6)]
    [InlineData(28)]
    public void Writer_ProducesCanonicalTokens_ThatRoundTripExactly(int pStar)
    {
        var scale = pStar;
        var x = scale == 0 ? 1234567890m : 1234567890m / (decimal)DecimalPow(scale);
        var y = scale == 0 ? -987654321m : -987654321m / (decimal)DecimalPow(scale);

        var json = ExactGeometryEnvelopeWriter.WriteLineString(
            "sr", "XY", "world-unit", ProfileId,
            [new ExactGeometryPoint(x, y), new ExactGeometryPoint(0m, 0m)]);

        // 坐标 token 是 canonical fixed-point（与共享 formatter 逐字符一致，无指数/冗余零）。
        using var document = JsonDocument.Parse(json);
        var body = document.RootElement.GetProperty("body");
        Assert.Equal(
            ExactDecimalText.Format(x),
            body[0][0].GetRawText());
        Assert.Equal(
            ExactDecimalText.Format(y),
            body[0][1].GetRawText());

        // reader 往返：同一 profile 精确验证通过。
        GeometryAssetEnvelope.ValidateAndDescribe(json, Profile(pStar: pStar, q: 1m));
    }

    [Fact]
    public void Writer_CollapsingDecimals_ProduceDifferentBytesAndFingerprints()
    {
        var first = ExactGeometryEnvelopeWriter.WritePoint("sr", "XY", "world-unit", ProfileId, new ExactGeometryPoint(1m, 0m));
        var second = ExactGeometryEnvelopeWriter.WritePoint("sr", "XY", "world-unit", ProfileId, new ExactGeometryPoint(1.0000000000000001m, 0m));

        Assert.NotEqual(first, second);
        Assert.Contains("[1,0]", first);
        Assert.Contains("1.0000000000000001", second);
        Assert.NotEqual(
            AssetRules.Sha256Hex(System.Text.Encoding.UTF8.GetBytes(first)),
            AssetRules.Sha256Hex(System.Text.Encoding.UTF8.GetBytes(second)));
    }

    [Fact]
    public void Writer_NegativeZero_CanonicalizesToPlainZero()
    {
        var json = ExactGeometryEnvelopeWriter.WritePoint("sr", "XY", "world-unit", ProfileId, new ExactGeometryPoint(-0.000m, 0m));
        Assert.Contains("[0,0]", json);
    }

    [Fact]
    public void Writer_RequiresTrustedProfileShapeOnReadBack()
    {
        // 写出的 envelope 用 "decimal" 这类非 r10 token 的 profile 无法通过 v2 验证（fail-closed）。
        var json = ExactGeometryEnvelopeWriter.WritePoint("sr", "XY", "world-unit", ProfileId, new ExactGeometryPoint(1m, 2m));
        Assert.Throws<CoreDomainDataException>(() =>
            GeometryAssetEnvelope.ValidateAndDescribe(json, Profile() with { NumericRepresentation = "decimal" }));
    }

    private static decimal DecimalPow(int exponent)
    {
        checked
        {
            decimal result = 1m;
            for (var i = 0; i < exponent; i++)
            {
                result *= 10m;
            }

            return result;
        }
    }
}

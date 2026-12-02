using System;
using System.Globalization;
using System.Numerics;
using System.Text.Json;

using WorldView.Domain.Persistence;

namespace WorldView.Domain.Geometry;

/// <summary>
/// DESIGN-EXTENT §8.3 B3/B4′ 的精确逐坐标校验与 canonical JSON number token 读写。
/// 决策路径零 binary64：坐标从原始 JSON number token 解析为 System.Decimal；
/// B3 用整数系数/网格判定，B4′ 用 §8.3 的精确整数比较（相等接受，超一个量化单位拒绝）。
/// Gate M 不是 B3/B4′——Extent 不是 geometry fence；坐标在 Extent 外只要通过
/// B3/B4′ 仍然合法。持久化 canonical 文本统一经 <see cref="Maps.ExactDecimalText"/>。
/// </summary>
public static class ExactGeometryCoordinates
{
    private static readonly BigInteger MaxCoefficient = (BigInteger.One << 96) - BigInteger.One;
    private static readonly BigInteger TwoTo53 = BigInteger.One << 53;

    /// <summary>
    /// 从原始 JSON number token 解析精确 Decimal。V1 契约：只接受无指数的
    /// JSON 数字词法（可选负号、无前导零整数位、可选小数位）；
    /// 指数形式、前导正号、前导零（"01"）、空白、超出 Decimal 表示范围的
    /// token 一律拒绝，绝不经过 double。数值构造统一经共享
    /// <see cref="Maps.ExactDecimalText.TryCreateFromDigitRuns"/> 的 BigInteger
    /// 精确核心——绝不经过 <c>decimal.TryParse</c>（.NET 解析器对 29 位以上有效
    /// 数字会静默舍入，令 B3 针对舍入值而非原始值执行）。
    /// </summary>
    public static bool TryParseNumberToken(string rawToken, out decimal value)
    {
        value = default;
        if (string.IsNullOrEmpty(rawToken) || rawToken.Length > 42)
            return false;

        var index = 0;
        var negative = false;
        if (rawToken[0] == '-')
        {
            negative = true;
            index = 1;
        }

        // 整数位：0 或无前导零的非空十进制串。
        var intStart = index;
        if (index >= rawToken.Length || rawToken[index] is < '0' or > '9')
            return false;
        if (rawToken[index] == '0')
        {
            index++;
            if (index < rawToken.Length && rawToken[index] is >= '0' and <= '9')
                return false; // 前导零（"01"、"00.5"）
        }
        else
        {
            while (index < rawToken.Length && rawToken[index] is >= '0' and <= '9')
                index++;
        }

        var intDigits = rawToken.AsSpan(intStart, index - intStart);
        // 小数位：可选 "." + 至少一位数字。
        ReadOnlySpan<char> fractionDigits = [];
        if (index < rawToken.Length)
        {
            if (rawToken[index] != '.')
                return false;
            index++;
            var fractionStart = index;
            while (index < rawToken.Length && rawToken[index] is >= '0' and <= '9')
                index++;
            if (index == fractionStart)
                return false; // "1." 非法
            fractionDigits = rawToken.AsSpan(fractionStart, index - fractionStart);
        }

        if (index != rawToken.Length)
            return false; // 指数（e/E）、空白、尾随垃圾一律拒绝

        // 精确 Decimal 构造（不经 decimal.TryParse、不经 binary64）：规范化后
        // 系数 > 2^96−1 或 scale > 28 的 token 返回 false，绝不舍入接受。
        return Maps.ExactDecimalText.TryCreateFromDigitRuns(negative, intDigits, fractionDigits, out value);
    }

    /// <summary>
    /// 从 Profile 的 NumericRepresentation token 精确提取 p*。V1 仅接受
    /// <c>decimal-fixed/&lt;p*&gt;</c>，p* ∈ [0, 28]；任何其他形状 fail-closed。
    /// </summary>
    public static int ParseDecimalPlaces(string numericRepresentation)
    {
        if (string.IsNullOrWhiteSpace(numericRepresentation)
            || !numericRepresentation.StartsWith("decimal-fixed/", StringComparison.Ordinal))
            throw new CoreDomainDataException(
                $"numeric representation \"{numericRepresentation}\" 不是 decimal-fixed/<p*>（fail-closed）。");

        var suffix = numericRepresentation["decimal-fixed/".Length..];
        if (suffix.Length == 0 || suffix.Length > 2 || !IsAsciiDigits(suffix)
            || (suffix.Length > 1 && suffix[0] == '0'))
            throw new CoreDomainDataException(
                $"numeric representation \"{numericRepresentation}\" 的 p* 不是 0..28 的无前导零十进制整数（fail-closed）。");

        if (!int.TryParse(suffix, NumberStyles.None, CultureInfo.InvariantCulture, out var pStar) || pStar > 28)
            throw new CoreDomainDataException(
                $"numeric representation \"{numericRepresentation}\" 的 p* 超出 [0, 28]（fail-closed）。");

        return pStar;
    }

    /// <summary>
    /// B3（§8.3）：x 必须位于 p 网格（|x|·10^p 为整数）且缩放后的整数系数
    /// ≤ 2^96−1。违反即拒绝（argument 形态的失败在上游已排除）。
    /// </summary>
    public static void RequireOnGridWithinCoefficient(decimal x, int pStar)
    {
        var parts = Maps.ExactDecimalText.GetParts(x);
        if (parts.Scale > pStar)
            throw new CoreDomainDataException(
                $"coordinate {Maps.ExactDecimalText.Format(x)} 不在 decimal-fixed/{pStar} 网格上（B3，fail-closed）。");

        var coefficient = parts.Coefficient * BigInteger.Pow(10, pStar - parts.Scale);
        if (coefficient > MaxCoefficient)
            throw new CoreDomainDataException(
                $"coordinate {Maps.ExactDecimalText.Format(x)} 的缩放系数超出 2^96−1（B3，fail-closed）。");
    }

    /// <summary>
    /// B4′（§8.3）：逐坐标精确整数比较 <c>|nX|·10^(p−sX)·10^sQ ≤ nQ·2^53·10^p</c>。
    /// x 必须已在 p 网格上（先过 B3）。相等边界接受；超出一个量化单位拒绝。
    /// Q·2^53 永不物化——只形成两侧整数乘积。
    /// </summary>
    public static void RequireWithinConversionBudget(decimal x, int pStar, decimal maximumAbsoluteQuantizationError)
    {
        var xParts = Maps.ExactDecimalText.GetParts(x);
        if (xParts.Scale > pStar)
            throw new CoreDomainDataException(
                $"coordinate {Maps.ExactDecimalText.Format(x)} 不在 decimal-fixed/{pStar} 网格上（B3，fail-closed）。");

        var qParts = Maps.ExactDecimalText.GetParts(maximumAbsoluteQuantizationError);
        if (qParts.Coefficient.IsZero || qParts.IsNegative || qParts.Scale < 0 || qParts.Scale > 28)
            throw new CoreDomainDataException("profile 的 MaximumAbsoluteQuantizationError 不是合法正 Decimal（fail-closed）。");

        var left = BigInteger.Abs(xParts.Coefficient)
            * BigInteger.Pow(10, pStar - xParts.Scale)
            * BigInteger.Pow(10, qParts.Scale);
        var right = qParts.Coefficient * TwoTo53 * BigInteger.Pow(10, pStar);
        if (left > right)
            throw new CoreDomainDataException(
                $"coordinate {Maps.ExactDecimalText.Format(x)} 超出 profile 的逐坐标转换预算（B4′，fail-closed）："
                + "u·|x| ≤ Q 被精确整数比较拒绝。");
    }

    private static bool IsAsciiDigits(string value)
    {
        foreach (var character in value)
        {
            if (character is < '0' or > '9')
                return false;
        }

        return true;
    }
}

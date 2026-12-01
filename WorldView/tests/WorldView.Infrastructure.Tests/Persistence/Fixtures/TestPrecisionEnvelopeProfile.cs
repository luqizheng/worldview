using WorldView.Domain.Maps;

namespace WorldView.Infrastructure.Tests.Persistence.Fixtures;

/// <summary>
/// PA-05：validator v2 的可信 r10 形状 Precision Profile 测试工厂（decimal-fixed/&lt;p*&gt;）。
/// 坐标族 0..1000 在 p*=2 / Q=0.05 下全部通过 B3（网格内）与 B4′（u·|x| ≤ Q）。
/// </summary>
internal static class TestPrecisionEnvelopeProfile
{
    public static CoordinatePrecisionProfileRecord Create(
        string profileId,
        int decimalPlaces = 2,
        decimal maximumAbsoluteQuantizationError = 0.05m) => new()
    {
        ProfileId = profileId,
        Version = 1,
        CoordinateUnit = "world-unit",
        AxisOrder = SpatialAxisOrder.XY,
        NumericRepresentation = $"decimal-fixed/{decimalPlaces}",
        MaximumAbsoluteQuantizationError = maximumAbsoluteQuantizationError,
        RoundingMode = MidpointRounding.ToEven,
        MinimumAuthoringTolerance = maximumAbsoluteQuantizationError * 10m,
        SmallestMeaningfulFeatureSize = maximumAbsoluteQuantizationError * 20m,
    };
}

namespace WorldView.TestFixtures.Pra05;

/// <summary>
/// Frozen PRA-05 representative fixture catalog. Every definition names its seed, extent, exact
/// formal-object composition and contract §12.1 workload requirements. These are benchmark fixtures,
/// not production chunk/LOD parameters.
/// </summary>
public static class Pra05FixtureCatalog
{
    public const string GeneratorVersion = "pra05-fixtures-v1";

    public static readonly Pra05MapExtent CanonicalExtent = new(-10000, -10000, 10000, 10000);
    public static readonly Pra05MapExtent DenseUrbanExtent = new(-1000, -640, 1000, 640);
    public static readonly Pra05MapExtent MultilingualExtent = new(-2000, -1250, 2000, 1250);
    public static readonly Pra05MapExtent AuthoredDenseCityExtent = new(-600, -400, 600, 400);

    public static readonly Pra05FixtureDefinition Sweep100K = Sweep(100_000, 20261227);
    public static readonly Pra05FixtureDefinition Sweep300K = Sweep(300_000, 20261228);
    public static readonly Pra05FixtureDefinition Sweep500K = Sweep(500_000, 20261229);

    public static readonly Pra05FixtureDefinition DenseUrban20K = new(
        id: "dense-urban-20k",
        title: "稠密城市建筑与路网（20,000 个 V1 形式对象）",
        kind: Pra05FixtureKind.SyntheticScene,
        scenario: Pra05FixtureScenario.DenseUrban,
        seed: 20261230,
        extent: DenseUrbanExtent,
        composition: new Pra05FixtureComposition(pointCount: 500, lineCount: 3_500, polygonCount: 16_000, labelCount: 500),
        contractRequirements: new[]
        {
            "§12.1 dense urban building/road networks",
            "§12.1 high label density (500 urban labels)",
        },
        notes: "建筑/道路为 V1 类型替身：建筑=小型 landmass 多边形，道路=river 线项，POI=500 个带标签的 point_of_interest；不新增 Domain 类型。");

    public static readonly Pra05FixtureDefinition LongCorridors = new(
        id: "long-corridors-1152",
        title: "跨多分块的长河流与长道路（128 条长线 + 1,024 稀疏点）",
        kind: Pra05FixtureKind.SyntheticScene,
        scenario: Pra05FixtureScenario.LongCorridors,
        seed: 20261231,
        extent: CanonicalExtent,
        composition: new Pra05FixtureComposition(pointCount: 1_024, lineCount: 128, polygonCount: 0, labelCount: 128),
        contractRequirements: new[]
        {
            "§12.1 long rivers/roads crossing many chunks",
            "§5.4 Large Feature candidate path",
        },
        notes: "64 条 33 顶点蜿蜒长河贯穿整幅地图，64 条 9 顶点长道路横/纵贯穿地图；河流/道路各 64 个标签锚定中点。");

    public static readonly Pra05FixtureDefinition LargePolygonsSparse = new(
        id: "large-polygons-sparse-2144",
        title: "大面与稀疏大要素（32 大面 + 64 长线 + 2,048 稀疏点）",
        kind: Pra05FixtureKind.SyntheticScene,
        scenario: Pra05FixtureScenario.LargePolygonsSparse,
        seed: 20261232,
        extent: CanonicalExtent,
        composition: new Pra05FixtureComposition(pointCount: 2_048, lineCount: 64, polygonCount: 32, labelCount: 32),
        contractRequirements: new[]
        {
            "§12.1 large polygons and sparse large features",
            "§5.4 Large Feature candidate path",
        },
        notes: "32 个 8–16 顶点、半径 700–1,200 世界单位的星形内凹大面（各带 1 个标签）与稀疏点/线混合。");

    public static readonly Pra05FixtureDefinition MultilingualLabels = new(
        id: "multilingual-labels-2k",
        title: "高密度多语言标签（2,048 个标签 + 512 上下文对象）",
        kind: Pra05FixtureKind.SyntheticScene,
        scenario: Pra05FixtureScenario.MultilingualLabels,
        seed: 20261233,
        extent: MultilingualExtent,
        composition: new Pra05FixtureComposition(pointCount: 2_048, lineCount: 256, polygonCount: 256, labelCount: 2_048),
        contractRequirements: new[]
        {
            "§12.1 high label density and multilingual labels",
            "§8 viewport-wide label layout over dense candidates",
        },
        notes: "2,048 个带标签 POI 排列为 64×32 抖动网格，文本覆盖拉丁、简体中文、阿拉伯语及混排（PRA-04 内嵌字体集合支持的脚本）；优先级/来源优先级按确定性规则分层。");

    public static readonly Pra05FixtureDefinition MixedVectorRaster = new(
        id: "mixed-vector-raster-25k",
        title: "混合 vector + Field raster 替身（25,000 向量对象 + 16×16 栅格覆盖）",
        kind: Pra05FixtureKind.SyntheticScene,
        scenario: Pra05FixtureScenario.MixedVectorRaster,
        seed: 20261234,
        extent: CanonicalExtent,
        composition: new Pra05FixtureComposition(pointCount: 15_000, lineCount: 6_250, polygonCount: 3_750, labelCount: 250),
        contractRequirements: new[]
        {
            "§12.1 mixed vector and Field Package raster content",
            "§9 Raster/Field LOD interaction (stand-in descriptor only)",
        },
        notes: "向量部分与 count sweep 同生成器（25,000 对象）；栅格部分仅为 contract-level stand-in 描述符（16×16 显示 tile 覆盖、含 NoData/ValidZero 模式、固定 Field Revision 指纹占位），不实现光栅呈现；范围待产品负责人确认。");

    public static readonly Pra05FixtureDefinition AuthoredDenseCityDefinition = new(
        id: "authored-dense-city-1200",
        title: "Authored 稠密城市 .wvproject 配方（1,200 个 V1 形式对象，77 个标签）",
        kind: Pra05FixtureKind.AuthoredPackageRecipe,
        scenario: Pra05FixtureScenario.AuthoredDenseCity,
        seed: 20261235,
        extent: AuthoredDenseCityExtent,
        composition: new Pra05FixtureComposition(pointCount: 60, lineCount: 123, polygonCount: 1_017, labelCount: 77),
        contractRequirements: new[]
        {
            "§12.1 authored dense map (.wvproject): buildings/roads/river/labels at scale",
            "§12.1 dense urban building/road networks (authored package path)",
        },
        notes: "配方：1,000 建筑 landmass 多边形 + 120 道路 river 线 + 3 河流 river 线 + 60 带 canonical_name 的 POI + 17 带 canonical_name 的大 landmass；建筑/道路仍是 V1 对象类型替身。");

    public static readonly Pra05AuthoredFixtureRecipe AuthoredDenseCity = new()
    {
        Id = "authored-dense-city-1200",
        Seed = AuthoredDenseCityDefinition.Seed,
        Extent = AuthoredDenseCityDefinition.Extent,
        BuildingPolygons = 1_000,
        RoadLines = 120,
        RiverLines = 3,
        LandmarkPoints = 60,
        LargeLandmassPolygons = 17,
        LabeledObjectCount = 77,
        Definition = AuthoredDenseCityDefinition,
    };

    public static IReadOnlyList<Pra05FixtureDefinition> SyntheticDefinitions { get; } = new[]
    {
        Sweep100K,
        Sweep300K,
        Sweep500K,
        DenseUrban20K,
        LongCorridors,
        LargePolygonsSparse,
        MultilingualLabels,
        MixedVectorRaster,
    };

    public static IReadOnlyList<Pra05FixtureDefinition> AllDefinitions { get; } = SyntheticDefinitions
        .Append(AuthoredDenseCityDefinition)
        .ToArray();

    public static Pra05FixtureDefinition Find(string id)
        => TryFind(id) ?? throw new KeyNotFoundException($"Unknown PRA-05 fixture id '{id}'.");

    public static Pra05FixtureDefinition? TryFind(string id)
    {
        foreach (var definition in AllDefinitions)
        {
            if (string.Equals(definition.Id, id, StringComparison.Ordinal))
                return definition;
        }

        return null;
    }

    private static Pra05FixtureDefinition Sweep(int count, int seed)
    {
        // 12/20 points, 5/20 lines, 3/20 polygons; 1% label sources (points).
        var points = count * 12 / 20;
        var lines = count * 5 / 20;
        var polygons = count - points - lines;
        var labels = count / 100;
        return new Pra05FixtureDefinition(
            id: $"formal-vectors-{count / 1000}k",
            title: $"形式向量对象计数扫描（{count:N0} 个对象）",
            kind: Pra05FixtureKind.SyntheticScene,
            scenario: Pra05FixtureScenario.CountSweep,
            seed: seed,
            extent: CanonicalExtent,
            composition: new Pra05FixtureComposition(points, lines, polygons, labels),
            contractRequirements: new[]
            {
                $"§12.1 formal vector object count sweep: {count.ToString(System.Globalization.CultureInfo.InvariantCulture)} formal vector objects",
                "§12.1 dense/mixed distribution: 70% urban clusters, 22% rural scatter, 8% long corridors/large polygons",
            },
            notes: "每 20 个对象固定 12 点/5 线/3 面；1% 点对象带标签（混排多语言文本）；同一确定性生成器在 100k/300k/500k 间只变计数。");
    }
}
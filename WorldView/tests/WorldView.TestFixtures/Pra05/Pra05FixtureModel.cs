namespace WorldView.TestFixtures.Pra05;

/// <summary>Whether a PRA-05 fixture is an in-memory synthetic SceneSnapshot or an authored package recipe.</summary>
public enum Pra05FixtureKind
{
    SyntheticScene,
    AuthoredPackageRecipe,
}

/// <summary>Contract §12.1 workload family covered by a fixture definition.</summary>
public enum Pra05FixtureScenario
{
    CountSweep,
    DenseUrban,
    LongCorridors,
    LargePolygonsSparse,
    MultilingualLabels,
    MixedVectorRaster,
    AuthoredDenseCity,
}

/// <summary>Deterministic map-space extent used by a fixture (axis-aligned, finite, non-empty).</summary>
public sealed record Pra05MapExtent
{
    public Pra05MapExtent(double minX, double minY, double maxX, double maxY)
    {
        if (!double.IsFinite(minX) || !double.IsFinite(minY) || !double.IsFinite(maxX) || !double.IsFinite(maxY))
            throw new ArgumentOutOfRangeException(nameof(minX), "Fixture extent coordinates must be finite.");
        if (minX >= maxX || minY >= maxY)
            throw new ArgumentException("Fixture extent must have positive width and height.");
        MinX = minX;
        MinY = minY;
        MaxX = maxX;
        MaxY = maxY;
    }

    public double MinX { get; }
    public double MinY { get; }
    public double MaxX { get; }
    public double MaxY { get; }
    public double Width => MaxX - MinX;
    public double Height => MaxY - MinY;
    public double CenterX => (MinX + MaxX) / 2.0;
    public double CenterY => (MinY + MaxY) / 2.0;

    public bool Contains(double x, double y) => x >= MinX && x <= MaxX && y >= MinY && y <= MaxY;
}

/// <summary>Exact formal-object composition of one fixture (one SceneItem per formal object).</summary>
public sealed record Pra05FixtureComposition
{
    public Pra05FixtureComposition(int pointCount, int lineCount, int polygonCount, int labelCount)
    {
        if (pointCount < 0 || lineCount < 0 || polygonCount < 0 || labelCount < 0)
            throw new ArgumentOutOfRangeException(nameof(pointCount), "Fixture counts cannot be negative.");
        var total = checked(pointCount + lineCount + polygonCount);
        if (labelCount > total)
            throw new ArgumentOutOfRangeException(nameof(labelCount), "Label count cannot exceed formal object count.");
        PointCount = pointCount;
        LineCount = lineCount;
        PolygonCount = polygonCount;
        LabelCount = labelCount;
    }

    public int PointCount { get; }
    public int LineCount { get; }
    public int PolygonCount { get; }
    public int LabelCount { get; }
    public int TotalObjectCount => checked(PointCount + LineCount + PolygonCount);
}

/// <summary>Frozen specification of one deterministic PRA-05 fixture.</summary>
public sealed record Pra05FixtureDefinition
{
    public Pra05FixtureDefinition(
        string id,
        string title,
        Pra05FixtureKind kind,
        Pra05FixtureScenario scenario,
        int seed,
        Pra05MapExtent extent,
        Pra05FixtureComposition composition,
        IEnumerable<string> contractRequirements,
        string notes = "")
    {
        if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("Fixture id cannot be blank.", nameof(id));
        if (string.IsNullOrWhiteSpace(title)) throw new ArgumentException("Fixture title cannot be blank.", nameof(title));
        ArgumentNullException.ThrowIfNull(extent);
        ArgumentNullException.ThrowIfNull(composition);
        ArgumentNullException.ThrowIfNull(contractRequirements);
        Id = id;
        Title = title;
        Kind = kind;
        Scenario = scenario;
        Seed = seed;
        Extent = extent;
        Composition = composition;
        ContractRequirements = contractRequirements.Where(static r => !string.IsNullOrWhiteSpace(r)).ToArray();
        if (ContractRequirements.Count == 0)
            throw new ArgumentException("Each fixture must name at least one contract requirement.", nameof(contractRequirements));
        Notes = notes ?? string.Empty;
    }

    public string Id { get; }
    public string Title { get; }
    public Pra05FixtureKind Kind { get; }
    public Pra05FixtureScenario Scenario { get; }
    public int Seed { get; }
    public Pra05MapExtent Extent { get; }
    public Pra05FixtureComposition Composition { get; }
    public IReadOnlyList<string> ContractRequirements { get; }
    public string Notes { get; }
    public int ObjectCount => Composition.TotalObjectCount;
}

/// <summary>
/// Deterministic authored dense-map package recipe. This packet defines the recipe and its expected
/// projection counts; materialization into a real .wvproject requires the authored-package harness.
/// Semantic roles use V1 formal object types as stand-ins (buildings/roads are not V1 Domain types).
/// </summary>
public sealed record Pra05AuthoredFixtureRecipe
{
    public required string Id { get; init; }
    public required int Seed { get; init; }
    public required Pra05MapExtent Extent { get; init; }
    public required int BuildingPolygons { get; init; }
    public required int RoadLines { get; init; }
    public required int RiverLines { get; init; }
    public required int LandmarkPoints { get; init; }
    public required int LargeLandmassPolygons { get; init; }
    public required int LabeledObjectCount { get; init; }
    public required Pra05FixtureDefinition Definition { get; init; }
    public string PackageDirectoryName => "pra05-authored-dense-city.wvproject";
}

/// <summary>In-memory built fixture: snapshot plus optional contract-level raster stand-in.</summary>
public sealed class Pra05BuiltFixture
{
    public Pra05BuiltFixture(
        Pra05FixtureDefinition definition,
        WorldView.Presentation.Scene.SceneSnapshot snapshot,
        Pra05RasterStandInDefinition? rasterStandIn = null)
    {
        Definition = definition ?? throw new ArgumentNullException(nameof(definition));
        Snapshot = snapshot ?? throw new ArgumentNullException(nameof(snapshot));
        RasterStandIn = rasterStandIn;
    }

    public Pra05FixtureDefinition Definition { get; }
    public WorldView.Presentation.Scene.SceneSnapshot Snapshot { get; }
    public Pra05RasterStandInDefinition? RasterStandIn { get; }
}

/// <summary>One map-space viewport step for scripted zoom/pan workloads (no LOD threshold implied).</summary>
public sealed record Pra05ViewportStep(
    string Phase,
    int Index,
    double CenterX,
    double CenterY,
    double Zoom,
    int WidthLogicalPx,
    int HeightLogicalPx,
    double RenderScaling);

/// <summary>Named viewport interaction script consumed by benchmark harnesses.</summary>
public sealed record Pra05ViewportScript(string Id, string Purpose, IReadOnlyList<Pra05ViewportStep> Steps);

/// <summary>Map-space coordinate near a caller-supplied candidate chunk boundary (not a frozen chunk size).</summary>
public sealed record Pra05EditBoundaryProbe(
    string Id,
    double X,
    double Y,
    double OffsetX,
    double OffsetY,
    string BoundaryKind);

/// <summary>Moving overlay marker pose (positions only; no animation runtime is implemented here).</summary>
public sealed record Pra05OverlayPose(int FrameIndex, double X, double Y);

/// <summary>Selection and moving-overlay script over a dense static fixture.</summary>
public sealed record Pra05OverlayScript(
    string Id,
    IReadOnlyList<int> SelectedObjectIndices,
    IReadOnlyList<Pra05OverlayPose> AnimationFrames);
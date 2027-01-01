using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using WorldView.Application.Abstractions;
using WorldView.Application.Bootstrap;
using WorldView.Application.Packaging;
using WorldView.Application.Sessions;
using WorldView.Application.UseCases;
using WorldView.Domain.Assets;
using WorldView.Domain.Geometry;
using WorldView.Domain.Maps;
using WorldView.Domain.Objects;
using WorldView.Domain.Persistence;
using WorldView.Infrastructure.Assets;
using WorldView.Infrastructure.IO;
using WorldView.Infrastructure.Persistence;
using WorldView.Infrastructure.Persistence.CoreDomain;

namespace WorldView.Desktop.Tests.Benchmarks;

/// <summary>
/// Materializes examples/guangdong/guangdong-demo.json into a real formal .wvproject
/// through the Core Domain authoring path. The derived demo data is projected to
/// WorldView's local planar extent by examples/guangdong/extract_guangdong.py.
/// </summary>
public static class GuangdongExamplePackageFixture
{
    public const string PackageName = "guangdong-demo";
    public const int ExpectedLandmassCount = 23;
    public const int ExpectedPointCount = 21;

    private sealed record ObjectSpec(
        string TypeKey,
        string GeometryRole,
        string GeometryFamily,
        string DefinitionPayloadJson,
        object Body);

    public static async Task<GuangdongExamplePackageSummary> MaterializeAsync(
        string outputParentDirectory,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(outputParentDirectory);
        Directory.CreateDirectory(outputParentDirectory);
        var data = LoadDemoData();

        var fileSystem = new FileSystem();
        var databaseFactory = new SqlitePackageDatabaseFactory();
        var bootstrapper = new ApplicationBootstrapper();
        var createProject = new CreateProjectUseCase(
            fileSystem,
            databaseFactory,
            bootstrapper,
            new CoreDomainProjectCreationService(databaseFactory));
        var created = await createProject.ExecuteAsync(
            outputParentDirectory,
            PackageName,
            data.DisplayName,
            cancellationToken).ConfigureAwait(false);
        if (created.Outcome != CreateProjectOutcome.Succeeded || created.PackageRootPath is null)
        {
            throw new InvalidOperationException(
                $"Failed to create Guangdong example package: {created.Outcome} {created.Diagnostic}");
        }

        var packageRoot = created.PackageRootPath;
        ProjectSession? session = null;
        try
        {
            session = await OpenAsync(packageRoot, cancellationToken).ConfigureAwait(false);
            var projectId = session.ProjectId
                ?? throw new InvalidOperationException("Guangdong example project identity is missing.");
            var core = new SqliteCoreDomainDatabase(session.Database);
            var mapId = MapService.CreateMap(
                core, projectId, data.DisplayName, nowUtcMs: 100).Map.MapId;

            var editor = new MapEditingUseCase(core, session.AssetStore);
            var readiness = await editor.InitializeForAuthoringAsync(projectId, mapId, cancellationToken)
                .ConfigureAwait(false);
            if (readiness.MemberCount != 0 || !readiness.IsReady)
            {
                throw new InvalidOperationException("Guangdong example map initialization failed.");
            }

            var spatialReferenceId = core.FindMap(projectId, mapId)?.SpatialReferenceId
                ?? throw new InvalidOperationException("Guangdong example spatial reference is missing.");
            var spatialReference = core.FindSpatialReferenceDefinition(projectId, spatialReferenceId)
                ?? throw new InvalidOperationException("Guangdong example spatial reference definition is missing.");
            var profile = spatialReference.PrecisionProfile
                ?? throw new InvalidOperationException("Guangdong example precision profile is missing.");

            var specs = BuildSpecs(data, profile);
            if (specs.Count != data.Landmasses.Count + data.Points.Count)
            {
                throw new InvalidOperationException("Guangdong example object spec count mismatch.");
            }

            var writes = new List<InitialObjectWrite>(specs.Count);
            var nowUtcMs = 100L;
            foreach (var spec in specs)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var (objectIdentityId, membershipPayloadJson) = await InsertObjectWithoutRevisionAsync(
                    core,
                    session.AssetStore,
                    projectId,
                    mapId,
                    spatialReference,
                    spec,
                    nowUtcMs,
                    cancellationToken).ConfigureAwait(false);
                writes.Add(new InitialObjectWrite
                {
                    ObjectIdentityId = objectIdentityId,
                    MembershipPayloadJson = membershipPayloadJson,
                });
            }

            // Publish the complete demo map as one Initial State revision.
            var state = MapInitialStateService.ReadActiveState(core, projectId, mapId);
            MapInitialStateService.AppendRevision(
                core,
                projectId,
                mapId,
                state.Cursor.ActiveRevisionId,
                state.Cursor.CursorVersion,
                writes,
                nowUtcMs);

            readiness = editor.ReadReadiness(projectId, mapId);
            if (readiness.MemberCount != specs.Count)
            {
                throw new InvalidOperationException(
                    $"Guangdong example object count mismatch: {readiness.MemberCount} != {specs.Count}.");
            }

            await session.CloseAsync().ConfigureAwait(false);
            session = null;
            return new GuangdongExamplePackageSummary(
                packageRoot,
                projectId,
                mapId,
                data.DisplayName,
                specs.Count,
                data.Landmasses.Count,
                data.Points.Count,
                readiness.Extent ?? MapEditingUseCase.DefaultExtent);
        }
        finally
        {
            if (session is not null && session.State != ProjectSessionState.Closed)
            {
                await session.CloseAsync().ConfigureAwait(false);
            }
        }
    }

    private static List<ObjectSpec> BuildSpecs(
        GuangdongDemoData data,
        CoordinatePrecisionProfileRecord profile)
    {
        var specs = new List<ObjectSpec>(data.Landmasses.Count + data.Points.Count);
        foreach (var landmass in data.Landmasses)
        {
            var vertices = NormalizeVertices(
                landmass.Points.Select(point => new MapCoordinate((decimal)point.X, (decimal)point.Y)),
                profile,
                closeRing: true,
                minimumVertices: 3);
            var ring = vertices.Select(point => new[] { point.X, point.Y }).ToList();
            ring.Add(new[] { vertices[0].X, vertices[0].Y });
            specs.Add(new ObjectSpec(
                MapEditingUseCase.LandmassTypeKey,
                MapEditingUseCase.LandmassGeometryRole,
                MapEditingUseCase.LandmassGeometryFamily,
                JsonSerializer.Serialize(new
                {
                    canonical_name = landmass.Name,
                    landform_class = landmass.LandformClass,
                }),
                new[] { ring.ToArray() }));
        }

        foreach (var point in data.Points)
        {
            var x = MapEditingUseCase.QuantizeCoordinate((decimal)point.X, profile);
            var y = MapEditingUseCase.QuantizeCoordinate((decimal)point.Y, profile);
            specs.Add(new ObjectSpec(
                MapEditingUseCase.PointTypeKey,
                MapEditingUseCase.PointGeometryRole,
                MapEditingUseCase.PointGeometryFamily,
                JsonSerializer.Serialize(new
                {
                    canonical_name = point.Name,
                    poi_category = point.PoiCategory,
                }),
                new[] { x, y }));
        }

        return specs;
    }

    private static List<MapCoordinate> NormalizeVertices(
        IEnumerable<MapCoordinate> vertices,
        CoordinatePrecisionProfileRecord profile,
        bool closeRing,
        int minimumVertices)
    {
        var normalized = new List<MapCoordinate>();
        foreach (var vertex in vertices)
        {
            var point = new MapCoordinate(
                MapEditingUseCase.QuantizeCoordinate(vertex.X, profile),
                MapEditingUseCase.QuantizeCoordinate(vertex.Y, profile));
            if (normalized.Count == 0 || normalized[^1] != point)
            {
                normalized.Add(point);
            }
        }

        if (closeRing && normalized.Count > 1 && normalized[^1] == normalized[0])
        {
            normalized.RemoveAt(normalized.Count - 1);
        }

        if (normalized.Count < minimumVertices || normalized.Distinct().Count() < minimumVertices)
        {
            throw new InvalidOperationException("Guangdong example geometry has too few distinct vertices.");
        }

        return normalized;
    }

    private static async Task<(Guid ObjectIdentityId, string MembershipPayloadJson)> InsertObjectWithoutRevisionAsync(
        SqliteCoreDomainDatabase core,
        IAssetStore assetStore,
        Guid projectId,
        Guid mapId,
        SpatialReferenceDefinitionRecord spatialReference,
        ObjectSpec spec,
        long nowUtcMs,
        CancellationToken cancellationToken)
    {
        var geometryComponentId = GeometryRules.NewComponentId();
        var envelopeBytes = BuildEnvelopeBytes(spatialReference, spec.GeometryFamily, spec.Body);
        var proof = GeometryEnvelopeValidator.Validate(envelopeBytes, spatialReference.PrecisionProfile!);
        RequireProofMatchesIntent(proof, spec.GeometryFamily, spatialReference, spatialReference.SpatialReferenceId);

        var contentHash = AssetRules.Sha256Hex(envelopeBytes);
        var put = await assetStore.PutAsync(
            new MemoryStream(envelopeBytes, writable: false), cancellationToken).ConfigureAwait(false);
        if (!put.Success || !string.Equals(put.ContentHash, contentHash, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"IAssetStore.PutAsync hash mismatch: {put.Diagnostic ?? "unknown"}");
        }

        var asset = core.FindAssetByContentHash(projectId, "sha-256", contentHash)
            ?? AssetService.RegisterAsset(
                core, projectId, Guid.NewGuid(), contentHash,
                envelopeBytes.LongLength, "application/json", "1", nowUtcMs);
        await new ValidateGeometryAssetEnvelopeUseCase(core, assetStore)
            .ExecuteAsync(projectId, asset.AssetId, cancellationToken)
            .ConfigureAwait(false);

        var membershipJson = CanonicalJson.Canonicalize(JsonSerializer.Serialize(new
        {
            geometry_components = new[]
            {
                new
                {
                    geometry_component_id = geometryComponentId.ToString("D"),
                    geometry_role = spec.GeometryRole,
                    geometry_family = spec.GeometryFamily,
                    dimension = GeometryRules.SupportedDimension,
                    coordinate_context_id = spatialReference.SpatialReferenceId,
                    child_context = new { },
                    asset_id = asset.AssetId.ToString("D"),
                    content_hash = contentHash,
                    spatial_reference_id = spatialReference.SpatialReferenceId,
                    geometry_schema_version = 1,
                    provenance = """{"source_kind":"authored"}""",
                    validity_metadata = """{"status":"valid","validation_profile_id":"v1","issue_codes":[]}""",
                },
            },
        }));

        var reservation = ObjectIdReservationService.ReserveByTypeKey(
            core, projectId, spec.TypeKey, null, nowUtcMs);
        var bound = ObjectIdReservationService.Bind(
            core, projectId, reservation.Reservation.ReservationId,
            ObjectSharingScope.MapLocal, mapId, nowUtcMs);
        var objectIdentityId = bound.ObjectIdentityId!.Value;

        WorldView.Domain.Registry.ObjectTypeRegistry.ValidateDefinition(
            spec.TypeKey,
            CanonicalJson.Canonicalize(spec.DefinitionPayloadJson));

        core.InsertObject(new ObjectInsertPlan
        {
            ProjectId = projectId,
            ObjectIdentityId = objectIdentityId,
            ReservationId = bound.ReservationId,
            Definition = new ObjectDefinitionRecord
            {
                ProjectId = projectId,
                ObjectIdentityId = objectIdentityId,
                DefinitionSchemaVersion = BuiltinObjectTypes.DescriptorSchemaVersion,
                DefinitionPayloadJson = spec.DefinitionPayloadJson,
                DefinitionHash = string.Empty,
                UpdatedAtUtcMs = nowUtcMs,
            },
            Registration = new MapObjectRegistration
            {
                MapObjectRefId = Guid.NewGuid(),
                MapId = mapId,
            },
            InitialMembership = null,
            InitialRevisionAppend = null,
            NowUtcMs = nowUtcMs,
        });

        return (objectIdentityId, membershipJson);
    }

    private static byte[] BuildEnvelopeBytes(
        SpatialReferenceDefinitionRecord spatialReference,
        string geometryFamily,
        object body)
    {
        var profile = spatialReference.PrecisionProfile
            ?? throw new InvalidOperationException("Spatial reference precision profile is missing.");
        var json = JsonSerializer.Serialize(new
        {
            format_id = GeometryAssetEnvelope.FormatId,
            format_version = GeometryAssetEnvelope.CurrentFormatVersion,
            spatial_reference_id = spatialReference.SpatialReferenceId,
            axis_order = spatialReference.AxisOrder.ToString(),
            unit = spatialReference.CoordinateUnit,
            coordinate_precision_profile_id = profile.ProfileId,
            geometry_family = geometryFamily,
            dimension = GeometryRules.SupportedDimension,
            body,
        });
        return Encoding.UTF8.GetBytes(json);
    }

    private static void RequireProofMatchesIntent(
        EnvelopeValidationProof proof,
        string geometryFamily,
        SpatialReferenceDefinitionRecord spatialReference,
        string mapSpatialReferenceId)
    {
        if (!string.Equals(proof.GeometryFamily, geometryFamily, StringComparison.Ordinal)
            || !string.Equals(proof.SpatialReferenceId, mapSpatialReferenceId, StringComparison.Ordinal)
            || !string.Equals(proof.AxisOrder, spatialReference.AxisOrder.ToString(), StringComparison.Ordinal)
            || !string.Equals(proof.Unit, spatialReference.CoordinateUnit, StringComparison.Ordinal)
            || !string.Equals(
                proof.CoordinatePrecisionProfileId,
                spatialReference.PrecisionProfile!.ProfileId,
                StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Guangdong example geometry envelope proof does not match the intent.");
        }
    }

    private static async Task<ProjectSession> OpenAsync(string packageRoot, CancellationToken cancellationToken)
    {
        var openProject = new OpenProjectUseCase(
            new FileSystem(),
            new SqlitePackageDatabaseFactory(),
            new ApplicationBootstrapper(),
            new FileAssetStoreFactory(),
            new ProjectSessionRegistry(),
            new CoreDomainProjectIdentityReader());
        var opened = await openProject.ExecuteAsync(packageRoot, cancellationToken).ConfigureAwait(false);
        if (opened.Outcome != OpenProjectOutcome.Succeeded
            || opened.Session is not ProjectSession session
            || !session.IsReady)
        {
            throw new InvalidOperationException(
                $"Failed to open Guangdong example package: {opened.Outcome} {opened.Diagnostic}");
        }

        return session;
    }

    private static GuangdongDemoData LoadDemoData()
    {
        var dataPath = Path.Combine(AppContext.BaseDirectory, "TestData", "guangdong-demo.json");
        if (!File.Exists(dataPath))
        {
            throw new FileNotFoundException("Guangdong demo data file is missing.", dataPath);
        }

        using var document = JsonDocument.Parse(File.ReadAllText(dataPath, Encoding.UTF8));
        var root = document.RootElement;
        var displayName = root.GetProperty("display_name").GetString()
            ?? throw new InvalidOperationException("Guangdong demo display_name is missing.");

        var landmasses = new List<GuangdongLandmass>();
        foreach (var item in root.GetProperty("landmasses").EnumerateArray())
        {
            var name = item.GetProperty("name").GetString()
                ?? throw new InvalidOperationException("Guangdong landmass name is missing.");
            var landformClass = item.GetProperty("landform_class").GetString()
                ?? throw new InvalidOperationException("Guangdong landmass class is missing.");
            var ringPoints = item.GetProperty("points").EnumerateArray()
                .Select(point => new GuangdongPoint(
                    point[0].GetDouble(),
                    point[1].GetDouble()))
                .ToList();
            landmasses.Add(new GuangdongLandmass(name, landformClass, ringPoints));
        }

        var points = new List<GuangdongCityPoint>();
        foreach (var item in root.GetProperty("points").EnumerateArray())
        {
            points.Add(new GuangdongCityPoint(
                item.GetProperty("name").GetString()
                    ?? throw new InvalidOperationException("Guangdong city name is missing."),
                item.GetProperty("poi_category").GetString()
                    ?? throw new InvalidOperationException("Guangdong city category is missing."),
                item.GetProperty("x").GetDouble(),
                item.GetProperty("y").GetDouble()));
        }

        if (landmasses.Count != ExpectedLandmassCount || points.Count != ExpectedPointCount)
        {
            throw new InvalidOperationException(
                $"Unexpected Guangdong demo counts: {landmasses.Count} landmasses, {points.Count} points.");
        }

        return new GuangdongDemoData(displayName, landmasses, points);
    }

    private sealed record GuangdongDemoData(
        string DisplayName,
        List<GuangdongLandmass> Landmasses,
        List<GuangdongCityPoint> Points);

    private sealed record GuangdongLandmass(
        string Name,
        string LandformClass,
        List<GuangdongPoint> Points);

    private sealed record GuangdongCityPoint(
        string Name,
        string PoiCategory,
        double X,
        double Y);

    private sealed record GuangdongPoint(double X, double Y);
}

public sealed record GuangdongExamplePackageSummary(
    string PackageRootPath,
    Guid ProjectId,
    Guid MapId,
    string DisplayName,
    int ObjectCount,
    int LandmassCount,
    int PointCount,
    MapExtent Extent);

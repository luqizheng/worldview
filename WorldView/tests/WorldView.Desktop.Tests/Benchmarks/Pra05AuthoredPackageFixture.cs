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
using WorldView.TestFixtures.Pra05;

namespace WorldView.Desktop.Tests.Benchmarks;

/// <summary>
/// Materializes the frozen PRA-05 authored dense-city recipe into a real formal .wvproject
/// through the Core Domain authoring path. All objects are created with the formal V1 types
/// (building = landmass polygon, road/river = river line, landmark = point_of_interest).
/// Because the V1 Object Type registry requires a non-blank canonical_name for every formal
/// object, every materialized object carries one and therefore projects one label.
/// Objects are inserted without per-object revision snapshots, then published as one complete
/// Initial State revision so the fixture scales to 1,200 objects without O(n^2) revision copies.
/// </summary>
public static class Pra05AuthoredPackageFixture
{
    public const string PackageName = "pra05-authored-dense-city";

    private sealed record ObjectSpec(
        string TypeKey,
        string GeometryRole,
        string GeometryFamily,
        string DefinitionPayloadJson,
        object Body);

    public static async Task<Pra05AuthoredPackageSummary> MaterializeAsync(
        string outputParentDirectory,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(outputParentDirectory);
        Directory.CreateDirectory(outputParentDirectory);

        var recipe = Pra05FixtureCatalog.AuthoredDenseCity;
        var extent = recipe.Extent;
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
            "PRA-05 Authored Dense City",
            cancellationToken).ConfigureAwait(false);
        if (created.Outcome != CreateProjectOutcome.Succeeded || created.PackageRootPath is null)
        {
            throw new InvalidOperationException(
                $"Failed to create authored dense-city package: {created.Outcome} {created.Diagnostic}");
        }

        var packageRoot = created.PackageRootPath;
        ProjectSession? session = null;
        try
        {
            session = await OpenAsync(packageRoot, cancellationToken).ConfigureAwait(false);
            var projectId = session.ProjectId
                ?? throw new InvalidOperationException("Authored fixture project identity is missing.");
            var core = new SqliteCoreDomainDatabase(session.Database);
            var mapId = MapService.CreateMap(core, projectId, "PRA-05 Authored Dense City", nowUtcMs: 100).Map.MapId;

            await InitializeWithExtentAsync(core, projectId, mapId, extent).ConfigureAwait(false);
            var spatialReferenceId = core.FindMap(projectId, mapId)?.SpatialReferenceId
                ?? throw new InvalidOperationException("Authored fixture spatial reference is missing.");
            var spatialReference = core.FindSpatialReferenceDefinition(projectId, spatialReferenceId)
                ?? throw new InvalidOperationException("Authored fixture spatial reference definition is missing.");
            var profile = spatialReference.PrecisionProfile
                ?? throw new InvalidOperationException("Authored fixture precision profile is missing.");

            var rng = new Pra05DeterministicRng((ulong)recipe.Seed);

            // Build deterministic geometry in the same recipe order as the sequential author path.
            var specsWithGeometry = new List<ObjectSpec>(recipe.Definition.ObjectCount);
            specsWithGeometry.AddRange(BuildBuildingSpecs(recipe, extent, profile, ref rng));
            specsWithGeometry.AddRange(BuildPointSpecs(recipe, extent, profile, ref rng));
            specsWithGeometry.AddRange(BuildRoadSpecs(recipe, extent, profile, ref rng));
            specsWithGeometry.AddRange(BuildRiverSpecs(recipe, extent, profile));
            specsWithGeometry.AddRange(BuildLargePolygonSpecs(recipe, extent, profile, ref rng));

            if (specsWithGeometry.Count != recipe.Definition.ObjectCount)
            {
                throw new InvalidOperationException(
                    $"Authored fixture spec count mismatch: {specsWithGeometry.Count} != {recipe.Definition.ObjectCount}.");
            }

            var writes = new List<InitialObjectWrite>(specsWithGeometry.Count);
            var nowUtcMs = 100L;
            foreach (var spec in specsWithGeometry)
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

            // One complete Initial State revision publishes all 1,200 members atomically.
            var state = MapInitialStateService.ReadActiveState(core, projectId, mapId);
            MapInitialStateService.AppendRevision(
                core,
                projectId,
                mapId,
                state.Cursor.ActiveRevisionId,
                state.Cursor.CursorVersion,
                writes,
                nowUtcMs);

            var editor = new MapEditingUseCase(core, session.AssetStore);
            var readiness = editor.ReadReadiness(projectId, mapId);
            if (readiness.MemberCount != recipe.Definition.ObjectCount)
            {
                throw new InvalidOperationException(
                    $"Authored fixture object count mismatch: {readiness.MemberCount} != {recipe.Definition.ObjectCount}.");
            }

            await session.CloseAsync().ConfigureAwait(false);
            session = null;
            return new Pra05AuthoredPackageSummary(
                packageRoot,
                projectId,
                mapId,
                recipe.Definition.ObjectCount,
                recipe.BuildingPolygons + recipe.LargeLandmassPolygons,
                recipe.RoadLines + recipe.RiverLines,
                recipe.LandmarkPoints,
                new MapExtent((decimal)extent.MinX, (decimal)extent.MinY, (decimal)extent.MaxX, (decimal)extent.MaxY));
        }
        finally
        {
            if (session is not null && session.State != ProjectSessionState.Closed)
            {
                await session.CloseAsync().ConfigureAwait(false);
            }
        }
    }

    private static List<ObjectSpec> BuildBuildingSpecs(
        Pra05AuthoredFixtureRecipe recipe,
        Pra05MapExtent extent,
        CoordinatePrecisionProfileRecord profile,
        ref Pra05DeterministicRng rng)
    {
        var specs = new List<ObjectSpec>(recipe.BuildingPolygons);
        for (var index = 0; index < recipe.BuildingPolygons; index++)
        {
            var column = index % 40;
            var row = index / 40;
            var cellMinX = extent.MinX + column * 30d;
            var cellMinY = extent.MinY + row * 32d;
            var x0 = cellMinX + 5d + rng.NextRange(0d, 4d);
            var y0 = cellMinY + 6d + rng.NextRange(0d, 4d);
            var width = 10d + rng.NextRange(0d, 5d);
            var height = 8d + rng.NextRange(0d, 4d);
            specs.Add(LandmassSpec("Island", index + 1, Rectangle(x0, y0, width, height), profile));
        }

        return specs;
    }

    private static List<ObjectSpec> BuildPointSpecs(
        Pra05AuthoredFixtureRecipe recipe,
        Pra05MapExtent extent,
        CoordinatePrecisionProfileRecord profile,
        ref Pra05DeterministicRng rng)
    {
        var specs = new List<ObjectSpec>(recipe.LandmarkPoints);
        for (var index = 0; index < recipe.LandmarkPoints; index++)
        {
            var x = extent.MinX + 25d + rng.NextRange(0d, extent.Width - 50d);
            var y = extent.MinY + 25d + rng.NextRange(0d, extent.Height - 50d);
            var qx = MapEditingUseCase.QuantizeCoordinate((decimal)Round(x), profile);
            var qy = MapEditingUseCase.QuantizeCoordinate((decimal)Round(y), profile);
            specs.Add(new ObjectSpec(
                MapEditingUseCase.PointTypeKey,
                MapEditingUseCase.PointGeometryRole,
                MapEditingUseCase.PointGeometryFamily,
                JsonSerializer.Serialize(new
                {
                    canonical_name = $"Point {index + 1}",
                    poi_category = "natural_feature",
                }),
                new[] { qx, qy }));
        }

        return specs;
    }

    private static List<ObjectSpec> BuildRoadSpecs(
        Pra05AuthoredFixtureRecipe recipe,
        Pra05MapExtent extent,
        CoordinatePrecisionProfileRecord profile,
        ref Pra05DeterministicRng rng)
    {
        var specs = new List<ObjectSpec>(recipe.RoadLines);
        for (var index = 0; index < recipe.RoadLines; index++)
        {
            var vertices = NormalizeVertices(BuildRoad(rng, index, extent), profile, closeRing: false, minimumVertices: 2);
            var body = vertices.Select(p => new[] { p.X, p.Y }).ToArray();
            specs.Add(RiverSpec(index + 1, body));
        }

        return specs;
    }

    private static List<ObjectSpec> BuildRiverSpecs(
        Pra05AuthoredFixtureRecipe recipe,
        Pra05MapExtent extent,
        CoordinatePrecisionProfileRecord profile)
    {
        var specs = new List<ObjectSpec>(recipe.RiverLines);
        for (var index = 0; index < recipe.RiverLines; index++)
        {
            var vertices = NormalizeVertices(BuildRiver(index, extent), profile, closeRing: false, minimumVertices: 2);
            var body = vertices.Select(p => new[] { p.X, p.Y }).ToArray();
            specs.Add(RiverSpec(recipe.RoadLines + index + 1, body));
        }

        return specs;
    }

    private static List<ObjectSpec> BuildLargePolygonSpecs(
        Pra05AuthoredFixtureRecipe recipe,
        Pra05MapExtent extent,
        CoordinatePrecisionProfileRecord profile,
        ref Pra05DeterministicRng rng)
    {
        var specs = new List<ObjectSpec>(recipe.LargeLandmassPolygons);
        for (var index = 0; index < recipe.LargeLandmassPolygons; index++)
        {
            var vertices = NormalizeVertices(
                BuildLargePolygon(ref rng, extent), profile, closeRing: true, minimumVertices: 3);
            var ring = vertices.Select(p => new[] { p.X, p.Y }).ToList();
            ring.Add(new[] { vertices[0].X, vertices[0].Y });
            var body = new[] { ring.ToArray() };
            specs.Add(LandmassSpec("Island", recipe.BuildingPolygons + index + 1, body));
        }

        return specs;
    }

    private static ObjectSpec LandmassSpec(
        string prefix,
        int number,
        IReadOnlyList<MapCoordinate> vertices,
        CoordinatePrecisionProfileRecord profile)
    {
        var normalized = NormalizeVertices(vertices, profile, closeRing: true, minimumVertices: 3);
        var ring = normalized.Select(p => new[] { p.X, p.Y }).ToList();
        ring.Add(new[] { normalized[0].X, normalized[0].Y });
        return LandmassSpec(prefix, number, new[] { ring.ToArray() });
    }

    private static ObjectSpec LandmassSpec(string prefix, int number, object body)
        => new(
            MapEditingUseCase.LandmassTypeKey,
            MapEditingUseCase.LandmassGeometryRole,
            MapEditingUseCase.LandmassGeometryFamily,
            JsonSerializer.Serialize(new
            {
                canonical_name = $"{prefix} {number}",
                landform_class = "island",
            }),
            body);

    private static ObjectSpec RiverSpec(int number, object body)
        => new(
            MapEditingUseCase.RiverTypeKey,
            MapEditingUseCase.RiverGeometryRole,
            MapEditingUseCase.RiverGeometryFamily,
            JsonSerializer.Serialize(new
            {
                canonical_name = $"River {number}",
                river_class = "perennial",
            }),
            body);

    private static List<MapCoordinate> NormalizeVertices(
        IReadOnlyList<MapCoordinate> vertices,
        CoordinatePrecisionProfileRecord profile,
        bool closeRing,
        int minimumVertices)
    {
        var normalized = new List<MapCoordinate>(vertices.Count);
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
            throw new InvalidOperationException("Authored fixture geometry has too few distinct vertices.");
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

        // Stage the object (definition + map registration + identity activation) without a
        // per-object revision snapshot. The final MapInitialStateService.AppendRevision call
        // validates and publishes all members atomically, including asset/envelope evidence.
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
            throw new InvalidOperationException("Authored fixture geometry envelope proof does not match the intent.");
        }
    }

    private static async Task InitializeWithExtentAsync(
        SqliteCoreDomainDatabase core,
        Guid projectId,
        Guid mapId,
        Pra05MapExtent extent)
    {
        var state = MapInitialStateService.ReadActiveState(core, projectId, mapId);
        MapInitialStateService.DeclareMapExtent(
            core,
            projectId,
            mapId,
            state.Cursor.ActiveRevisionId,
            state.Cursor.CursorVersion,
            new MapExtent(
                (decimal)extent.MinX,
                (decimal)extent.MinY,
                (decimal)extent.MaxX,
                (decimal)extent.MaxY),
            nowUtcMs: 100);
        MapSpatialReferenceService.AdoptDefinition(
            core,
            new MapSpatialReferenceAdoptionRequest
            {
                ProjectId = projectId,
                MapId = mapId,
                SmallestMeaningfulFeatureSize = 1m,
                NowUtcMs = 100,
            });
        await Task.CompletedTask.ConfigureAwait(false);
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
                $"Failed to open authored dense-city package: {opened.Outcome} {opened.Diagnostic}");
        }

        return session;
    }

    private static IReadOnlyList<MapCoordinate> Rectangle(double x0, double y0, double width, double height)
        => new[]
        {
            Coord(x0, y0),
            Coord(x0 + width, y0),
            Coord(x0 + width, y0 + height),
            Coord(x0, y0 + height),
        };

    private static IReadOnlyList<MapCoordinate> BuildRoad(
        Pra05DeterministicRng rng,
        int index,
        Pra05MapExtent extent)
    {
        var margin = 15d;
        if (index % 3 == 0)
        {
            var y = Round(extent.MinY + margin + rng.NextRange(0d, extent.Height - 2 * margin));
            return new[]
            {
                new MapCoordinate((decimal)extent.MinX + 5m, (decimal)y),
                new MapCoordinate((decimal)extent.MaxX - 5m, (decimal)y),
            };
        }

        if (index % 3 == 1)
        {
            var x = Round(extent.MinX + margin + rng.NextRange(0d, extent.Width - 2 * margin));
            return new[]
            {
                new MapCoordinate((decimal)x, (decimal)extent.MinY + 5m),
                new MapCoordinate((decimal)x, (decimal)extent.MaxY - 5m),
            };
        }

        var startX = extent.MinX + margin + rng.NextRange(0d, extent.Width - 2 * margin);
        var startY = extent.MinY + margin + rng.NextRange(0d, extent.Height - 2 * margin);
        var angle = rng.NextRange(0d, Math.PI * 2d);
        var length = rng.NextRange(18d, 70d);
        var endX = Clamp(startX + Math.Cos(angle) * length, extent.MinX + 5d, extent.MaxX - 5d);
        var endY = Clamp(startY + Math.Sin(angle) * length, extent.MinY + 5d, extent.MaxY - 5d);
        return new[]
        {
            Coord(startX, startY),
            Coord(endX, endY),
        };
    }

    private static IReadOnlyList<MapCoordinate> BuildRiver(int index, Pra05MapExtent extent)
    {
        const int vertexCount = 11;
        var vertices = new List<MapCoordinate>(vertexCount);
        var baseY = extent.MinY + extent.Height * (0.28d + 0.22d * index);
        var amplitude = 24d + 10d * index;
        for (var vertex = 0; vertex < vertexCount; vertex++)
        {
            var t = (double)vertex / (vertexCount - 1);
            var x = extent.MinX + 3d + (extent.Width - 6d) * t;
            var y = baseY + Math.Sin(t * Math.PI * (2d + index)) * amplitude;
            vertices.Add(Coord(x, Clamp(y, extent.MinY + 8d, extent.MaxY - 8d)));
        }

        return vertices;
    }

    private static IReadOnlyList<MapCoordinate> BuildLargePolygon(ref Pra05DeterministicRng rng, Pra05MapExtent extent)
    {
        const int vertexCount = 7;
        var centerX = extent.MinX + 70d + rng.NextRange(0d, extent.Width - 140d);
        var centerY = extent.MinY + 55d + rng.NextRange(0d, extent.Height - 110d);
        var radiusX = 32d + rng.NextRange(0d, 34d);
        var radiusY = 22d + rng.NextRange(0d, 24d);
        var vertices = new List<MapCoordinate>(vertexCount);
        for (var vertex = 0; vertex < vertexCount; vertex++)
        {
            var angle = Math.PI * 2d * vertex / vertexCount;
            var wobble = 0.78d + rng.NextRange(0d, 0.34d);
            var x = Clamp(centerX + Math.Cos(angle) * radiusX * wobble, extent.MinX + 2d, extent.MaxX - 2d);
            var y = Clamp(centerY + Math.Sin(angle) * radiusY * wobble, extent.MinY + 2d, extent.MaxY - 2d);
            vertices.Add(Coord(x, y));
        }

        return vertices;
    }

    private static MapCoordinate Coord(double x, double y) => new((decimal)Round(x), (decimal)Round(y));

    private static double Round(double value) => Math.Round(value, 1, MidpointRounding.AwayFromZero);

    private static double Clamp(double value, double min, double max)
        => Math.Clamp(value, min, max);
}

public sealed record Pra05AuthoredPackageSummary(
    string PackageRootPath,
    Guid ProjectId,
    Guid MapId,
    int ObjectCount,
    int LandmassCount,
    int RiverCount,
    int PointCount,
    MapExtent Extent);

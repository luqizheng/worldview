using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using WorldView.Presentation.Scene;

namespace WorldView.TestFixtures.Pra05;

/// <summary>
/// Stable SHA-256 digests for fixture specifications and built fixture content.
/// Changing generator output or a catalog parameter changes the corresponding digest.
/// </summary>
public static class Pra05FixtureDigest
{
    public const string SpecSchemaVersion = "pra05-fixture-spec-v1";
    public const string ContentSchemaVersion = "pra05-fixture-content-v1";

    public static string ComputeSpec(Pra05FixtureDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        var builder = new StringBuilder(256);
        builder.Append(SpecSchemaVersion).Append('\n')
            .Append(Pra05FixtureCatalog.GeneratorVersion).Append('\n')
            .Append(definition.Id).Append('\n')
            .Append(definition.Title).Append('\n')
            .Append(definition.Kind).Append('\n')
            .Append(definition.Scenario).Append('\n')
            .Append(definition.Seed.ToString(CultureInfo.InvariantCulture)).Append('\n')
            .Append(D(definition.Extent.MinX)).Append(',')
            .Append(D(definition.Extent.MinY)).Append(',')
            .Append(D(definition.Extent.MaxX)).Append(',')
            .Append(D(definition.Extent.MaxY)).Append('\n')
            .Append(definition.Composition.PointCount.ToString(CultureInfo.InvariantCulture)).Append(',')
            .Append(definition.Composition.LineCount.ToString(CultureInfo.InvariantCulture)).Append(',')
            .Append(definition.Composition.PolygonCount.ToString(CultureInfo.InvariantCulture)).Append(',')
            .Append(definition.Composition.LabelCount.ToString(CultureInfo.InvariantCulture)).Append('\n')
            .Append(definition.Notes).Append('\n');
        foreach (var requirement in definition.ContractRequirements)
            builder.Append(requirement).Append('\n');
        return Sha256Hex(builder.ToString());
    }

    public static string ComputeRecipeSpec(Pra05AuthoredFixtureRecipe recipe)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        var builder = new StringBuilder(256);
        builder.Append("pra05-authored-recipe-v1").Append('\n')
            .Append(recipe.Id).Append('\n')
            .Append(recipe.Seed.ToString(CultureInfo.InvariantCulture)).Append('\n')
            .Append(D(recipe.Extent.MinX)).Append(',')
            .Append(D(recipe.Extent.MinY)).Append(',')
            .Append(D(recipe.Extent.MaxX)).Append(',')
            .Append(D(recipe.Extent.MaxY)).Append('\n')
            .Append(recipe.BuildingPolygons.ToString(CultureInfo.InvariantCulture)).Append(',')
            .Append(recipe.RoadLines.ToString(CultureInfo.InvariantCulture)).Append(',')
            .Append(recipe.RiverLines.ToString(CultureInfo.InvariantCulture)).Append(',')
            .Append(recipe.LandmarkPoints.ToString(CultureInfo.InvariantCulture)).Append(',')
            .Append(recipe.LargeLandmassPolygons.ToString(CultureInfo.InvariantCulture)).Append(',')
            .Append(recipe.LabeledObjectCount.ToString(CultureInfo.InvariantCulture)).Append('\n');
        return Sha256Hex(builder.ToString());
    }

    /// <summary>
    /// Digest over the ordered immutable snapshot content (layer/item order, item identity, content
    /// fingerprint, label source/layout fingerprints). Ignores non-deterministic diagnostics such as
    /// assembly timestamps and timing.
    /// </summary>
    public static string ComputeContent(SceneSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        Append(hash, ContentSchemaVersion);
        Append(hash, snapshot.Layers.Count.ToString(CultureInfo.InvariantCulture));
        foreach (var layer in snapshot.Layers)
        {
            Append(hash, layer.LayerId);
            Append(hash, layer.Items.Count.ToString(CultureInfo.InvariantCulture));
            foreach (var item in layer.Items)
            {
                Append(hash, item.ItemId);
                Append(hash, item.ContentFingerprint.ToString());
            }
        }

        Append(hash, snapshot.LabelSourceFingerprint);
        Append(hash, snapshot.Labels.LayoutInputsFingerprint);
        Append(hash, snapshot.Labels.Sources.Count.ToString(CultureInfo.InvariantCulture));
        Append(hash, snapshot.Labels.Candidates.Count.ToString(CultureInfo.InvariantCulture));
        return Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
    }

    private static void Append(IncrementalHash hash, string value)
    {
        var bytes = Encoding.UTF8.GetBytes(value);
        hash.AppendData(bytes);
        hash.AppendData(stackalloc byte[] { 0x1f });
    }

    private static string D(double value) => value.ToString("R", CultureInfo.InvariantCulture);

    private static string Sha256Hex(string text)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();
}
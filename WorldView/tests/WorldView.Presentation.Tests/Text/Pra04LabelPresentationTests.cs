using System;
using System.Collections.Generic;
using System.Linq;
using WorldView.Application.Abstractions;
using WorldView.Domain.Maps;
using WorldView.Presentation.Scene;
using WorldView.Presentation.Text;
using Xunit;

namespace WorldView.Presentation.Tests.Text;

public sealed class Pra04LabelPresentationTests
{
    private static readonly string HashA = new('a', 64);
    private static readonly string HashB = new('b', 64);
    private static readonly Guid ObjectA = Guid.Parse("11111111-1111-4111-8111-111111111111");
    private static readonly Guid ObjectB = Guid.Parse("22222222-2222-4222-8222-222222222222");
    private static readonly Guid ObjectC = Guid.Parse("33333333-3333-4333-8333-333333333333");

    // ------------------------------------------------------------------ P0 source model

    [Fact]
    public void MemberSnapshot_AvailableLabelRequiresTextAndHash()
    {
        Assert.ThrowsAny<ArgumentException>(() => new MapSceneProjectionMemberSnapshot(
            ObjectA, "point_of_interest", "point", 1, Array.Empty<MapSceneGeometryAssetDescriptor>(),
            "   ", HashA, MapSceneLabelSourceStatus.Available));
        Assert.ThrowsAny<ArgumentException>(() => new MapSceneProjectionMemberSnapshot(
            ObjectA, "point_of_interest", "point", 1, Array.Empty<MapSceneGeometryAssetDescriptor>(),
            "Spring", null, MapSceneLabelSourceStatus.Available));
        Assert.ThrowsAny<ArgumentException>(() => new MapSceneProjectionMemberSnapshot(
            ObjectA, "point_of_interest", "point", 1, Array.Empty<MapSceneGeometryAssetDescriptor>(),
            "Spring", new string('A', 64), MapSceneLabelSourceStatus.Available));
    }

    [Fact]
    public void MemberSnapshot_NonAvailableLabelCannotCarryText_ButMayCarryDefinitionHash()
    {
        Assert.ThrowsAny<ArgumentException>(() => new MapSceneProjectionMemberSnapshot(
            ObjectA, "point_of_interest", "point", 1, Array.Empty<MapSceneGeometryAssetDescriptor>(),
            "Spring", HashA, MapSceneLabelSourceStatus.CanonicalNameAbsentOrBlank));

        var missingName = new MapSceneProjectionMemberSnapshot(
            ObjectA, "point_of_interest", "point", 1, Array.Empty<MapSceneGeometryAssetDescriptor>(),
            null, HashA, MapSceneLabelSourceStatus.CanonicalNameAbsentOrBlank);
        Assert.Null(missingName.CanonicalName);
        Assert.Equal(HashA, missingName.DefinitionHash);

        var missingDefinition = new MapSceneProjectionMemberSnapshot(
            ObjectA, "point_of_interest", "point", 1, Array.Empty<MapSceneGeometryAssetDescriptor>());
        Assert.Equal(MapSceneLabelSourceStatus.DefinitionMissing, missingDefinition.LabelStatus);
        Assert.Null(missingDefinition.DefinitionHash);
    }

    [Fact]
    public void LabelCandidate_RejectsBlankAndInvalidUnicodeText()
    {
        Assert.ThrowsAny<ArgumentException>(() => new LabelCandidate(ObjectA, " ", 0, 0));
        Assert.ThrowsAny<ArgumentException>(() => new LabelCandidate(ObjectA, "bad\uD800name", 0, 0));
        Assert.ThrowsAny<ArgumentException>(() => new LabelCandidate(Guid.Empty, "Spring", 0, 0));
        Assert.ThrowsAny<ArgumentException>(() => new LabelCandidate(ObjectA, "Spring", double.NaN, 0));
    }

    [Fact]
    public void LabelSourceFingerprint_IsOrderIndependent_AndChangesWithExactTextOnly()
    {
        var entries = new[]
        {
            new LabelSourceEntry(ObjectA, "Spring"),
            new LabelSourceEntry(ObjectB, "River"),
        };
        var reversed = entries.Reverse().ToArray();

        var fingerprint = MapLabelContent.ComputeFingerprint(entries);
        var identical = MapLabelContent.ComputeFingerprint(reversed);
        var renamed = MapLabelContent.ComputeFingerprint(new[]
        {
            new LabelSourceEntry(ObjectA, "Spring 2"),
            new LabelSourceEntry(ObjectB, "River"),
        });
        var whitespaceChanged = MapLabelContent.ComputeFingerprint(new[]
        {
            new LabelSourceEntry(ObjectA, "Spring "),
            new LabelSourceEntry(ObjectB, "River"),
        });

        Assert.Equal(fingerprint, identical);
        Assert.Matches("^[0-9a-f]{64}$", fingerprint);
        Assert.NotEqual(fingerprint, renamed);
        Assert.NotEqual(fingerprint, whitespaceChanged);
    }

    [Fact]
    public void LabelContent_RejectsDuplicateSources_DuplicateCandidates_AndMismatchedCandidateText()
    {
        var source = new[] { new LabelSourceEntry(ObjectA, "Spring") };
        var candidate = new[] { new LabelCandidate(ObjectA, "Spring", 40, 40) };
        var diagnostics = new MapLabelSourceDiagnostics(1, 1, 0, 0, 0, 0);

        Assert.ThrowsAny<ArgumentException>(() => new MapLabelContent(
            new[] { new LabelSourceEntry(ObjectA, "Spring"), new LabelSourceEntry(ObjectA, "Spring") },
            candidate, diagnostics));
        Assert.ThrowsAny<ArgumentException>(() => new MapLabelContent(
            source, new[] { candidate[0], candidate[0] }, diagnostics));
        Assert.ThrowsAny<ArgumentException>(() => new MapLabelContent(
            source, new[] { new LabelCandidate(ObjectA, "Other", 40, 40) }, diagnostics));
        Assert.ThrowsAny<ArgumentException>(() => new MapLabelContent(
            source, new[] { new LabelCandidate(ObjectB, "Stray", 40, 40) }, diagnostics));

        var valid = new MapLabelContent(source, candidate, diagnostics);
        Assert.Equal(MapLabelContent.ComputeFingerprint(source), valid.LabelSourceFingerprint);
        Assert.Single(valid.Candidates);
    }

    [Fact]
    public void LayoutInputsFingerprint_IsOrderIndependent_AndChangesWithAnchorOrOrderingKeys()
    {
        var a = new LabelCandidate(ObjectA, "Spring", 40, 40);
        var b = new LabelCandidate(ObjectB, "River", -10, 25);
        var forward = MapLabelContent.ComputeLayoutInputsFingerprint(new[] { a, b });
        var reversed = MapLabelContent.ComputeLayoutInputsFingerprint(new[] { b, a });
        var moved = MapLabelContent.ComputeLayoutInputsFingerprint(new[] { new LabelCandidate(ObjectA, "Spring", 41, 40), b });
        var reprioritised = MapLabelContent.ComputeLayoutInputsFingerprint(new[] { new LabelCandidate(ObjectA, "Spring", 40, 40, priorityClass: 2), b });
        var rescaled = MapLabelContent.ComputeLayoutInputsFingerprint(new[] { new LabelCandidate(ObjectA, "Spring", 40, 40, scaleSuitability: 3), b });

        Assert.Equal(forward, reversed);
        Assert.Matches("^[0-9a-f]{64}$", forward);
        Assert.NotEqual(forward, moved);
        Assert.NotEqual(forward, reprioritised);
        Assert.NotEqual(forward, rescaled);

        var sources = new[] { new LabelSourceEntry(ObjectA, "Spring"), new LabelSourceEntry(ObjectB, "River") };
        var diagnostics = new MapLabelSourceDiagnostics(2, 2, 0, 0, 0, 0);
        var content = new MapLabelContent(sources, new[] { a, b }, diagnostics);
        var movedContent = new MapLabelContent(
            sources, new[] { new LabelCandidate(ObjectA, "Spring", 41, 40), b }, diagnostics);
        Assert.Equal(forward, content.LayoutInputsFingerprint);
        // The label-source fingerprint intentionally ignores anchors; the layout-inputs fingerprint does not.
        Assert.Equal(content.LabelSourceFingerprint, movedContent.LabelSourceFingerprint);
        Assert.NotEqual(content.LayoutInputsFingerprint, movedContent.LayoutInputsFingerprint);
    }

    [Fact]
    public void ComputeSourceFingerprint_FollowsAvailableMembersOnly()
    {
        var hash = new string('c', 64);
        var members = new[]
        {
            new MapSceneProjectionMemberSnapshot(ObjectA, "point_of_interest", "point", 1,
                Array.Empty<MapSceneGeometryAssetDescriptor>(), "Spring", hash, MapSceneLabelSourceStatus.Available),
            new MapSceneProjectionMemberSnapshot(ObjectB, "river", "line_string", 1,
                Array.Empty<MapSceneGeometryAssetDescriptor>(), null, hash, MapSceneLabelSourceStatus.CanonicalNameAbsentOrBlank),
            new MapSceneProjectionMemberSnapshot(ObjectC, "landmass", "polygon", 1,
                Array.Empty<MapSceneGeometryAssetDescriptor>(), null, null, MapSceneLabelSourceStatus.DefinitionMissing),
        };
        var source = SourceWithMembers(members);

        var fingerprint = MapLabelContent.ComputeSourceFingerprint(source);
        Assert.Equal(MapLabelContent.ComputeFingerprint(new[] { new LabelSourceEntry(ObjectA, "Spring") }), fingerprint);
    }

    // ------------------------------------------------------------------ anchor policy

    [Fact]
    public void AnchorPolicy_UsesPointPosition_LineLongestPartMidpoint_AndPolygonBoundsCentre()
    {
        var mapId = Guid.NewGuid();
        var revisionId = Guid.NewGuid();

        var point = new ScenePointItem(
            new SceneItemSource(mapId, ObjectA, Guid.NewGuid(), revisionId, "point_of_interest"),
            new ScenePoint(12.5, -3.25),
            new SceneStyle(new SceneColor(10, 20, 30, 255), new SceneColor(0, 0, 0, 255), 1, 2));
        Assert.True(MapLabelAnchorPolicy.TryGetAnchor(point, out var px, out var py));
        Assert.Equal(12.5, px);
        Assert.Equal(-3.25, py);

        var line = new SceneLineItem(
            new SceneItemSource(mapId, ObjectB, Guid.NewGuid(), revisionId, "river"),
            new[]
            {
                new ScenePolyline(new[] { new ScenePoint(0, 0), new ScenePoint(4, 0) }),               // length 4
                new ScenePolyline(new[] { new ScenePoint(10, 10), new ScenePoint(14, 10), new ScenePoint(14, 20) }), // length 14, midpoint at (14, 15)
            },
            new SceneStyle(null, new SceneColor(0, 100, 200, 255), 1, 0));
        Assert.True(MapLabelAnchorPolicy.TryGetAnchor(line, out var lx, out var ly));
        Assert.Equal(14, lx, 9);
        Assert.Equal(13, ly, 9);

        var polygon = new ScenePolygonItem(
            new SceneItemSource(mapId, ObjectC, Guid.NewGuid(), revisionId, "landmass"),
            new[]
            {
                new ScenePolygonRings(new[]
                {
                    new SceneRing(new[]
                    {
                        new ScenePoint(-60, -20), new ScenePoint(-20, -20),
                        new ScenePoint(-20, -60), new ScenePoint(-60, -60),
                    }),
                }),
            },
            new SceneStyle(new SceneColor(100, 200, 100, 255), null, 0, 0));
        Assert.True(MapLabelAnchorPolicy.TryGetAnchor(polygon, out var gx, out var gy));
        Assert.Equal(-40, gx, 9);
        Assert.Equal(-40, gy, 9);
    }

    // ------------------------------------------------------------------ shaped DTO validation

    [Fact]
    public void ShapedLabel_AcceptsRtlVisualPermutation_AndPreservesEngineGlyphOrder()
    {
        var run = MakeRun(0, 3, visualIndex: 0, glyphs: new[]
        {
            ShapedGlyph.Create(9, 2, 5, 0, 0),
            ShapedGlyph.Create(8, 1, 5, 0, 0),
            ShapedGlyph.Create(7, 0, 5, 0, 0),
        });
        var shaped = new ShapedLabel(ObjectA, ShapedLabel.ComputeSourceContentFingerprint("ابج"), 3,
            TextDirection.RightToLeft, ShapedLabel.CulturePolicyInvariant, new[] { run });

        Assert.Equal(new ushort[] { 9, 8, 7 }, shaped.Runs[0].Glyphs.Select(static g => g.GlyphId).ToArray());
        Assert.Equal(new[] { 2, 1, 0 }, shaped.Runs[0].Glyphs.Select(static g => g.SourceCluster).ToArray());
        Assert.Equal(10, shaped.Extents.BoundsWidth);
        Assert.Equal(12, shaped.Extents.BoundsHeight);
        Assert.Equal(shaped.ResultFingerprint, new ShapedLabel(ObjectA, ShapedLabel.ComputeSourceContentFingerprint("ابج"), 3,
            TextDirection.RightToLeft, ShapedLabel.CulturePolicyInvariant, new[] { run }).ResultFingerprint);
    }

    [Fact]
    public void ShapedLabel_RejectsGaps_Overlaps_OutOfRangeCluster_AndDuplicateVisualIndices()
    {
        ShapedRun Make(int start, int length, int visualIndex, params ShapedGlyph[] glyphs)
            => new(new TextSourceRange(start, length), "Latn", "und", TextDirection.LeftToRight, 0,
                Typeface(), 13, visualIndex, Metrics(), 0, 10, glyphs);

        var glyph = ShapedGlyph.Create(1, 0, 5, 0, 0);
        Assert.ThrowsAny<ArgumentException>(() => new ShapedLabel(ObjectB, ShapedLabel.ComputeSourceContentFingerprint("ab"), 2,
            TextDirection.LeftToRight, ShapedLabel.CulturePolicyInvariant,
            new[] { Make(0, 1, 0, glyph), Make(2, 1, 1, glyph) }));
        Assert.ThrowsAny<ArgumentException>(() => new ShapedLabel(ObjectB, ShapedLabel.ComputeSourceContentFingerprint("ab"), 2,
            TextDirection.LeftToRight, ShapedLabel.CulturePolicyInvariant,
            new[] { Make(0, 2, 0, glyph), Make(1, 1, 1, glyph) }));
        Assert.ThrowsAny<ArgumentException>(() => new ShapedLabel(ObjectB, ShapedLabel.ComputeSourceContentFingerprint("ab"), 2,
            TextDirection.LeftToRight, ShapedLabel.CulturePolicyInvariant,
            new[] { Make(0, 1, 0, glyph), Make(1, 1, 0, glyph) }));
        Assert.ThrowsAny<ArgumentException>(() => new ShapedLabel(ObjectB, ShapedLabel.ComputeSourceContentFingerprint("ab"), 2,
            TextDirection.LeftToRight, ShapedLabel.CulturePolicyInvariant,
            new[] { Make(0, 2, 0, ShapedGlyph.Create(1, 2, 5, 0, 0)) }));
        Assert.ThrowsAny<ArgumentException>(() => new ShapedLabel(ObjectB, ShapedLabel.ComputeSourceContentFingerprint("abc"), 3,
            TextDirection.LeftToRight, ShapedLabel.CulturePolicyInvariant,
            new[] { Make(0, 1, 0, glyph), Make(1, 1, 1, glyph) }));

        // Bidi level parity must agree with the explicit direction.
        Assert.ThrowsAny<ArgumentException>(() => new ShapedRun(
            new TextSourceRange(0, 1), "Latn", "und", TextDirection.RightToLeft, 0, Typeface(), 13, 0, Metrics(), 0, 10, new[] { glyph }));
    }

    // ------------------------------------------------------------------ P4 layout

    [Fact]
    public void Layout_PlacesAboveAnchorCentred_AndReportsLogicalPixelBox()
    {
        var candidate = new LabelCandidate(ObjectA, "Spring", 0, 0);
        var shaped = MakeShaped(ObjectA, "Spring", width: 20, height: 12);
        var viewport = new LabelViewport(800, 600, 0, 0, 1);

        var result = LabelLayoutEngine.Layout(viewport, new[] { new ShapedLabelCandidate(candidate, shaped) });

        var placed = Assert.Single(result.Placed);
        Assert.Equal(LabelPlacement.Top, placed.Placement);
        Assert.Equal(400, placed.AnchorScreenX, 9);
        Assert.Equal(300, placed.AnchorScreenY, 9);
        // Box = shaped bounds (20x12) + 2px padding each side = 24x16, centred above the anchor with 4px gap.
        Assert.Equal(400 - 12, placed.Box.Left, 9);
        Assert.Equal(400 + 12, placed.Box.Right, 9);
        Assert.Equal(300 - 4 - 16, placed.Box.Top, 9);
        Assert.Equal(300 - 4, placed.Box.Bottom, 9);
        Assert.Equal(placed.Box.Left + 2 - shaped.Extents.BoundsX, placed.TextOriginX, 9);
        Assert.Equal(placed.Box.Top + 2 - shaped.Extents.BoundsY, placed.TextOriginY, 9);
        Assert.Equal(1.0, placed.GlyphScale, 12);
    }

    [Fact]
    public void Layout_CollisionTouchingCounts_AndNextAlternativeIsUsed()
    {
        // A: anchor (0,0) -> screen (400,300); Top box = 24 wide x 16 high -> [388,412] x [280,296].
        var a = new ShapedLabelCandidate(new LabelCandidate(ObjectA, "Alpha", 0, 0), MakeShaped(ObjectA, "Alpha", 20, 12));
        // B: 20 wide x 12 high -> box 24x16; Top box touches A's right edge exactly (left = 412).
        var bx = 412 - 400 + 12; // screen anchor x = 424 -> Top box left = 412, touching A's right edge
        var b = new ShapedLabelCandidate(new LabelCandidate(ObjectB, "Beta", bx, 0), MakeShaped(ObjectB, "Beta", 20, 12));

        var result = LabelLayoutEngine.Layout(new LabelViewport(800, 600, 0, 0, 1), new[] { a, b });

        Assert.Equal(2, result.Placed.Count);
        Assert.Equal(LabelPlacement.Top, result.Placed[0].Placement);
        Assert.Equal(ObjectA, result.Placed[0].Candidate.SourceId);
        // Touching A counts as collision, so B skips Top and lands Right: left = anchor + gap.
        Assert.Equal(LabelPlacement.Right, result.Placed[1].Placement);
        Assert.Equal(bx + 400 + 4, result.Placed[1].Box.Left, 9);
        Assert.False(result.Placed[1].Box.Intersects(result.Placed[0].Box));

        Assert.True(new LabelBox(0, 0, 10, 10).Intersects(new LabelBox(10, 0, 10, 10)));
        Assert.False(new LabelBox(0, 0, 10, 10).Intersects(new LabelBox(10.0001, 0, 10, 10)));
    }

    [Fact]
    public void Layout_ClipsAtViewportEdge_TriesLaterAlternatives_AndRejectsWhenNoneFits()
    {
        // Anchor near left/top edge: Top and Left do not fit; Right fits.
        var edge = new ShapedLabelCandidate(new LabelCandidate(ObjectA, "Edge", -396, -200), MakeShaped(ObjectA, "Edge", 20, 12));
        var viewport = new LabelViewport(800, 600, 0, 0, 1);
        var edgeResult = LabelLayoutEngine.Layout(viewport, new[] { edge });
        var placed = Assert.Single(edgeResult.Placed);
        Assert.Equal(LabelPlacement.Right, placed.Placement);
        Assert.Equal(4, placed.AnchorScreenX, 9);
        Assert.Equal(8, placed.Box.Left, 9);
        Assert.True(placed.Box.Left >= 0 && placed.Box.Top >= 0 && placed.Box.Right <= 800 && placed.Box.Bottom <= 600);

        // Anchor outside the viewport: no alternative can fit inside.
        var outside = new ShapedLabelCandidate(new LabelCandidate(ObjectB, "Away", 500, 0), MakeShaped(ObjectB, "Away", 20, 12));
        var outsideResult = LabelLayoutEngine.Layout(viewport, new[] { outside });
        Assert.Empty(outsideResult.Placed);
        Assert.Equal(1, outsideResult.RejectedNoPlacementCount);
    }

    [Fact]
    public void Layout_IsDeterministicAcrossInputOrder_AndOrdersByPriorityTierThenSourcePriorityThenIdentity()
    {
        var viewport = new LabelViewport(800, 600, 0, 0, 1);
        var low = new ShapedLabelCandidate(new LabelCandidate(ObjectA, "Low", 100, 0, priorityClass: 2, sourcePriority: 0), MakeShaped(ObjectA, "Low", 20, 12));
        var high = new ShapedLabelCandidate(new LabelCandidate(ObjectB, "High", 0, 0, priorityClass: 1, sourcePriority: 5), MakeShaped(ObjectB, "High", 20, 12));
        var mid = new ShapedLabelCandidate(new LabelCandidate(ObjectC, "Mid", 0, 0, priorityClass: 1, sourcePriority: 1), MakeShaped(ObjectC, "Mid", 20, 12));

        var forward = LabelLayoutEngine.Layout(viewport, new[] { low, high, mid });
        var backward = LabelLayoutEngine.Layout(viewport, new[] { mid, high, low });

        Assert.Equal(forward.LayoutFingerprint, backward.LayoutFingerprint);
        Assert.Equal(new[] { ObjectC, ObjectB, ObjectA }, forward.Placed.Select(static p => p.Candidate.SourceId).ToArray());
        Assert.Equal(LabelPlacement.Top, forward.Placed[0].Placement);
        Assert.Equal(LabelPlacement.Bottom, forward.Placed[1].Placement); // Right collides with Top at the same anchor because touching counts
        Assert.Equal(LabelPlacement.Top, forward.Placed[2].Placement);
        Assert.Equal(500, forward.Placed[2].AnchorScreenX, 9);
    }

    [Fact]
    public void Layout_DuplicateSourceIdentityKeepsExactlyOneDeterministicCandidate()
    {
        var viewport = new LabelViewport(800, 600, 0, 0, 1);
        var first = new ShapedLabelCandidate(new LabelCandidate(ObjectA, "One", 0, 0), MakeShaped(ObjectA, "One", 20, 12));
        var duplicate = new ShapedLabelCandidate(new LabelCandidate(ObjectA, "Two", 50, 0), MakeShaped(ObjectA, "Two", 20, 12));

        var result = LabelLayoutEngine.Layout(viewport, new[] { duplicate, first });

        var placed = Assert.Single(result.Placed);
        Assert.Equal("One", placed.Candidate.Text);
        Assert.Equal(1, result.DuplicateCount);
    }

    // ------------------------------------------------------------------ P6 bounded cache

    [Fact]
    public void BoundedCache_EvictsLeastRecentlyUsed_AndRespectsEntryAndByteBudgets()
    {
        var evicted = new List<string>();
        var cache = new BoundedLruCache<string, string>(
            "test", capacityEntries: 2, capacityBytes: 100, static _ => 10, onEvicted: evicted.Add);

        Assert.True(cache.TryAdd("a", "A"));
        Assert.True(cache.TryAdd("b", "B"));
        Assert.True(cache.TryGet("a", out _)); // a is now most recent
        Assert.True(cache.TryAdd("c", "C"));   // b is LRU -> evicted
        Assert.False(cache.TryGet("b", out _));
        Assert.Equal(new[] { "B" }, evicted);
        Assert.Equal(2, cache.Count);

        var byteBound = new BoundedLruCache<string, string>(
            "bytes", capacityEntries: 10, capacityBytes: 100, static s => s.Length, onEvicted: evicted.Add);
        Assert.True(byteBound.TryAdd("x", new string('x', 60)));
        Assert.True(byteBound.TryAdd("y", new string('y', 50))); // 60+50 > 100 -> evict x
        Assert.False(byteBound.TryGet("x", out _));
        Assert.Equal(50, byteBound.PayloadBytes);
        Assert.Equal(1, byteBound.Statistics.Evictions);
        byteBound.Dispose();
        cache.Dispose();
    }

    [Fact]
    public void BoundedCache_OversizeAndOverflowEntriesBypassWithoutMutatingState()
    {
        var cache = new BoundedLruCache<string, string>(
            "test", capacityEntries: 2, capacityBytes: 50, static s => s == "boom" ? throw new OverflowException() : s.Length);
        Assert.True(cache.TryAdd("ok", new string('a', 20)));

        Assert.False(cache.TryAdd("big", new string('b', 51)));
        var stats = cache.Statistics;
        Assert.Equal(1, stats.BypassesOversize);
        Assert.Equal(1, cache.Count);
        Assert.Equal(20, cache.PayloadBytes);

        Assert.False(cache.TryAdd("boom", "boom"));
        stats = cache.Statistics;
        Assert.Equal(1, stats.BypassesOverflow);
        Assert.Equal(1, cache.Count);
        Assert.Equal(20, cache.PayloadBytes);
        Assert.True(cache.TryGet("ok", out _));
    }

    [Fact]
    public void BoundedCache_DisposeReleasesEntriesAndRejectsFurtherUse()
    {
        var evicted = new List<string>();
        var cache = new BoundedLruCache<string, string>(
            "test", capacityEntries: 4, capacityBytes: 100, static _ => 10, onEvicted: evicted.Add);
        cache.TryAdd("a", "A");
        cache.TryAdd("b", "B");
        cache.Dispose();

        Assert.Equal(new[] { "A", "B" }, evicted.OrderBy(static v => v).ToArray());
        Assert.Throws<ObjectDisposedException>(() => cache.TryGet("a", out _));
        Assert.Throws<ObjectDisposedException>(() => cache.TryAdd("c", "C"));
    }

    // ------------------------------------------------------------------ helpers

    private static MapSceneProjectionSourceSnapshot SourceWithMembers(IReadOnlyList<MapSceneProjectionMemberSnapshot> members)
    {
        var projectId = Guid.Parse("20212223-2425-2627-2829-2a2b2c2d2e2f");
        var mapId = Guid.Parse("40414243-4445-4647-4849-4a4b4c4d4e4f");
        var revisionId = Guid.Parse("30313233-3435-3637-3839-3a3b3c3d3e3f");
        var mapSpaceId = Guid.Parse("50515253-5455-5657-5859-5a5b5c5d5e5f");
        var spatialReferenceId = $"local-cartesian-2d-world-unit-{mapId:N}";
        var definition = SpatialReferenceRules.Create(new SpatialReferenceDefinitionRecord
        {
            ProjectId = projectId,
            SpatialReferenceId = spatialReferenceId,
            DefinitionVersion = 1,
            Kind = SpatialReferenceKind.LocalCartesian,
            CoordinateUnit = "world-unit",
            AxisOrder = SpatialAxisOrder.XY,
            Dimension = 2,
            ValidDomainJson = "{}",
            WrapBehavior = SpatialWrapBehavior.None,
            VerticalReferenceId = null,
            PrecisionProfile = new CoordinatePrecisionProfileRecord
            {
                ProfileId = "world-unit-decimal-v1",
                Version = 1,
                CoordinateUnit = "world-unit",
                AxisOrder = SpatialAxisOrder.XY,
                NumericRepresentation = "decimal-fixed/2",
                MaximumAbsoluteQuantizationError = 0.05m,
                RoundingMode = MidpointRounding.ToEven,
                MinimumAuthoringTolerance = 0.5m,
                SmallestMeaningfulFeatureSize = 1m,
            },
            DefinitionParametersJson = "{}",
            MeasurementCapabilitiesJson = "{}",
            ProvenanceJson = "{}",
            DefinitionFingerprint = string.Empty,
            CreatedAtUtcMs = 0,
        });
        var profile = definition.PrecisionProfile!;
        var snapshot = new MapSceneSpatialReferenceSnapshot(
            definition.ProjectId, definition.SpatialReferenceId, definition.DefinitionVersion,
            definition.Kind.ToString(), definition.CoordinateUnit, definition.AxisOrder.ToString(),
            definition.Dimension, definition.ValidDomainJson, definition.WrapBehavior.ToString(),
            definition.VerticalReferenceId,
            new MapScenePrecisionProfileSnapshot(
                profile.ProfileId, profile.Version, profile.CoordinateUnit, profile.AxisOrder.ToString(),
                profile.NumericRepresentation, profile.MaximumAbsoluteQuantizationError,
                profile.RoundingMode.ToString(), profile.MinimumAuthoringTolerance,
                profile.SmallestMeaningfulFeatureSize),
            definition.DefinitionParametersJson, definition.MeasurementCapabilitiesJson,
            definition.ProvenanceJson, definition.DefinitionFingerprint, definition.CreatedAtUtcMs);
        return new MapSceneProjectionSourceSnapshot(
            projectId, mapId, mapSpaceId.ToString("D"), 0,
            MapInitialStateContentIdentity.FromAuthoritativeRead(projectId, mapId, revisionId),
            SpatialReferenceDefinitionIdentity.FromValidatedDefinition(
                projectId, definition.SpatialReferenceId, definition.DefinitionVersion, definition.DefinitionFingerprint),
            SpatialReferenceAdmissionBranch.BranchB,
            snapshot, null, members);
    }

    private static TypefaceIdentity Typeface()
        => new("Inter", "Inter", TypefaceWeight.Regular, TypefaceSlant.Normal, TypefaceWidth.Normal, HashA, "Version 1", "pra04:inter-regular");

    private static ShapedRunMetrics Metrics()
        => new(0, 10, 0, 0, 10, 12, 0, 0, 10, 12, 10, 10, 10, 12, 0, 0, 0, 0);

    private static ShapedRun MakeRun(int start, int length, int visualIndex, IEnumerable<ShapedGlyph> glyphs)
        => new(new TextSourceRange(start, length), "Arab", "und", TextDirection.RightToLeft, 1, Typeface(), 13,
            visualIndex, Metrics(), 0, 10, glyphs);

    private static ShapedLabel MakeShaped(Guid sourceId, string text, double width, double height)
    {
        var glyph = ShapedGlyph.Create(1, 0, width, 0, 0);
        var metrics = new ShapedRunMetrics(0, 10, 0, 0, width, height, 0, 0, width, height, 10, width, width, height, 0, 0, 0, 0);
        var run = new ShapedRun(new TextSourceRange(0, text.Length), "Latn", "und", TextDirection.LeftToRight, 0,
            Typeface(), 13, 0, metrics, 0, 10, new[] { glyph });
        return new ShapedLabel(sourceId, ShapedLabel.ComputeSourceContentFingerprint(text), text.Length,
            TextDirection.LeftToRight, ShapedLabel.CulturePolicyInvariant, new[] { run });
    }
}
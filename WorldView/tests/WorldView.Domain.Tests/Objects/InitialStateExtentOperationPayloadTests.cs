using System;
using System.Collections.Generic;
using WorldView.Domain.Maps;
using WorldView.Domain.Objects;
using Xunit;

namespace WorldView.Domain.Tests.Objects;

public sealed class InitialStateExtentOperationPayloadTests
{
    [Fact]
    public void ChangedExtent_UsesCanonicalDecimalStringsInAuditDescriptor()
    {
        var payload = InitialStateRevisionRules.BuildOperationPayload(
            "parent",
            "child",
            Array.Empty<InitialObjectRecord>(),
            Array.Empty<InitialObjectWrite>(),
            new MapExtent(-12345678901234567890.12345678m, 0m, 10m, 20m),
            new MapExtent(-12345678901234567890.12345679m, 0m, 10m, 20m));

        Assert.Equal(
            """{"added":[],"childFingerprint":"child","extent":{"from":{"maxX":"10","maxY":"20","minX":"-12345678901234567890.12345678","minY":"0"},"to":{"maxX":"10","maxY":"20","minX":"-12345678901234567890.12345679","minY":"0"}},"parentFingerprint":"parent","removed":[],"updated":[]}""",
            payload);
    }

    [Fact]
    public void UnchangedExtent_IsOmittedFromAuditDescriptor()
    {
        var extent = new MapExtent(0m, 0m, 1m, 1m);
        var payload = InitialStateRevisionRules.BuildOperationPayload(
            "parent",
            "child",
            Array.Empty<InitialObjectRecord>(),
            Array.Empty<InitialObjectWrite>(),
            extent,
            extent);

        Assert.DoesNotContain("\"extent\"", payload);
    }

    [Fact]
    public void ClearingExtent_RecordsNullDestination()
    {
        var payload = InitialStateRevisionRules.BuildOperationPayload(
            "parent",
            "child",
            Array.Empty<InitialObjectRecord>(),
            Array.Empty<InitialObjectWrite>(),
            new MapExtent(0m, 0m, 1m, 1m),
            null);

        Assert.Contains("\"to\":null", payload);
    }
}

using System;
using WorldView.Domain.Fields;
using WorldView.Domain.Persistence;
using WorldView.Domain.Objects;
using Xunit;

namespace WorldView.Domain.Tests.Fields;

public sealed class FieldManifestCanonicalizerTests
{
    [Fact]
    public void Canonicalize_UsesRfc8785Binary64NumberSerialization()
    {
        Assert.Equal(
            """{"n":333333333.3333333}""",
            FieldManifestCanonicalizer.Canonicalize("""{"n":333333333.33333329}"""));
    }

    [Theory]
    [InlineData("1e+30", "1e+30")]
    [InlineData("1e+21", "1e+21")]
    [InlineData("1e-6", "0.000001")]
    [InlineData("1e-7", "1e-7")]
    [InlineData("9007199254740993", "9007199254740992")]
    [InlineData("4.50", "4.5")]
    [InlineData("2e-3", "0.002")]
    public void Canonicalize_UsesEcmaScriptNumberThresholds(string inputNumber, string expectedNumber)
    {
        var input = @"{""n"":" + inputNumber + "}";
        var expected = @"{""n"":" + expectedNumber + "}";

        Assert.Equal(expected, FieldManifestCanonicalizer.Canonicalize(input));
    }

    [Fact]
    public void Canonicalize_SortsPropertyNamesByUtf16CodeUnits()
    {
        const string input = """{"":2,"😀":1}""";
        const string expected = """{"😀":1,"":2}""";

        Assert.Equal(expected, FieldManifestCanonicalizer.Canonicalize(input));
    }

    [Fact]
    public void Canonicalize_PreservesUnicodeWithoutNormalization()
    {
        const string input = """{"value":"A\u030A"}""";
        const string expected = """{"value":"Å"}""";

        Assert.Equal(expected, FieldManifestCanonicalizer.Canonicalize(input));
    }

    [Theory]
    [InlineData("""{"value":-0}""")]
    [InlineData("""{"value":-0.0}""")]
    [InlineData("""{"value":1e400}""")]
    [InlineData("""{"outer":{"value":1,"\u0076alue":2}}""")]
    public void Canonicalize_RejectsJcsInputViolations(string input)
    {
        Assert.Throws<CoreDomainDataException>(
            () => FieldManifestCanonicalizer.Canonicalize(input));
    }

    [Fact]
    public void Canonicalize_RejectsUnpairedSurrogate()
    {
        var input = "{\"value\":\"" + '\uD800' + "\"}";

        Assert.Throws<CoreDomainDataException>(
            () => FieldManifestCanonicalizer.Canonicalize(input));
    }

    [Fact]
    public void Canonicalize_PreservesExactDecimalCoordinateStrings()
    {
        const string coordinate = "0.12345678901234567890123456789";
        var input = "{\"origin_x\":\"" + coordinate + "\"}";

        Assert.Equal(input, FieldManifestCanonicalizer.Canonicalize(input));
    }

    [Fact]
    public void Canonicalize_IsIdempotent()
    {
        const string input = """{"z":1e0,"a":[true,{"b":2,"a":3}]}""";
        var canonical = FieldManifestCanonicalizer.Canonicalize(input);

        Assert.Equal(canonical, FieldManifestCanonicalizer.Canonicalize(canonical));
    }

    [Fact]
    public void RequireCanonicalUtf8_AcceptsByteIdenticalJcs()
    {
        var bytes = System.Text.Encoding.UTF8.GetBytes("""{"a":1,"b":2}""");

        Assert.Equal(bytes, FieldManifestCanonicalizer.RequireCanonicalUtf8(bytes));
    }

    [Theory]
    [InlineData(" {\"a\":1}")]
    [InlineData("{\"a\":1}\n")]
    [InlineData("{\"n\":1.0}")]
    public void RequireCanonicalUtf8_RejectsNonCanonicalWhitespace(string json)
    {
        var bytes = System.Text.Encoding.UTF8.GetBytes(json);

        Assert.Throws<CoreDomainDataException>(
            () => FieldManifestCanonicalizer.RequireCanonicalUtf8(bytes));
    }

    [Fact]
    public void RequireCanonicalUtf8_RejectsUtf8Bom()
    {
        byte[] bytes = [0xEF, 0xBB, 0xBF, 0x7B, 0x7D];

        Assert.Throws<CoreDomainDataException>(
            () => FieldManifestCanonicalizer.RequireCanonicalUtf8(bytes));
    }

    [Fact]
    public void RequireCanonicalUtf8_RejectsInvalidUtf8()
    {
        byte[] bytes = [0x22, 0xC3, 0x28, 0x22];

        Assert.Throws<CoreDomainDataException>(
            () => FieldManifestCanonicalizer.RequireCanonicalUtf8(bytes));
    }

    [Theory]
    [InlineData(@"{""value"":NaN}")]
    [InlineData(@"{""value"":Infinity}")]
    [InlineData(@"{""value"":-Infinity}")]
    [InlineData(@"{""value"":-0}")]
    [InlineData(@"{""outer"":{""value"":1,""\u0076alue"":2}}")]
    public void RequireCanonicalUtf8_RejectsInvalidJcsInput(string json)
    {
        var bytes = System.Text.Encoding.UTF8.GetBytes(json);

        Assert.Throws<CoreDomainDataException>(
            () => FieldManifestCanonicalizer.RequireCanonicalUtf8(bytes));
    }


    [Fact]
    public void CanonicalFieldManifest_IsIdempotentAndPropertyOrderIndependent()
    {
        const string canonical = """{"a":2,"z":1}""";
        Assert.Equal(canonical, CanonicalJson.Canonicalize(canonical));
        Assert.Equal(
            FieldManifestCanonicalizer.Canonicalize("{\"z\":1,\"a\":2}"),
            FieldManifestCanonicalizer.Canonicalize("{\"a\":2,\"z\":1}"));
    }

    [Fact]
    public void PublishedValidationVector_Mnf023CanonicalizationIsIdempotent()
    {
        const string manifest = """{"a":2,"z":1}""";
        Assert.Equal(manifest, FieldManifestCanonicalizer.Canonicalize(manifest));
    }

    [Fact]
    public void PublishedValidationVector_Mnf024PropertyOrderDoesNotChangeCanonicalBytes()
    {
        Assert.Equal(
            FieldManifestCanonicalizer.Canonicalize("{\"z\":1,\"a\":2}"),
            FieldManifestCanonicalizer.Canonicalize("{\"a\":2,\"z\":1}"));
    }

    [Fact]
    public void PublishedValidationVector_Mnf027AllowsFixtureOnlyProfileWithoutPromotingIt()
    {
        const string manifest = """{"value_encoding":{"profile_scope":"golden_fixture_only"}}""";
        var canonical = FieldManifestCanonicalizer.Canonicalize(manifest);
        Assert.Contains("\"profile_scope\":\"golden_fixture_only\"", canonical);
    }
}

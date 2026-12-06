using System;
using System.Text.Json;
using WorldView.Domain.Maps;
using WorldView.Domain.Objects;
using WorldView.Domain.Persistence;
using Xunit;

namespace WorldView.Domain.Tests.Maps;

public sealed class SpatialReferenceAdmissionPredicateTests
{
    private static readonly Guid ProjectId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid MapId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid RevisionId = Guid.Parse("abcdefab-cdef-abcd-efab-cdefabcdefab");

    private static ProfileAdoptionCandidate Candidate(SpatialReferenceDefinitionRecord? current = null, decimal s = 1m)
    {
        current ??= SpatialReferenceRules.CreateDefaultLocalCartesian(ProjectId, MapId, 0);
        var result = ProfileAdoptionValidator.Validate(new ProfileAdoptionFacts
        {
            MapId = MapId,
            CurrentDefinition = current,
            ActiveRevisionId = RevisionId,
            CursorVersion = 1,
            Extent = new MapExtent(-1m, -1m, 1m, 1m),
            S = s,
        });
        Assert.True(result.Accepted, $"{result.Rejection}: {result.RejectionDetail}");
        return result.Candidate!;
    }

    private static SpatialReferenceDefinitionRecord Materialize(ProfileAdoptionCandidate candidate) =>
        SpatialReferenceRules.Create(candidate.CreateDefinition(100, "pending"));

    private static MapRecord MapFor(SpatialReferenceDefinitionRecord definition) => new()
    {
        ProjectId = ProjectId,
        MapId = MapId,
        MapSpaceId = Guid.Parse("44444444-4444-4444-4444-444444444444").ToString("D"),
        SpatialReferenceId = definition.SpatialReferenceId,
        MapName = "fixture",
        LifecycleStatus = MapLifecycle.ActiveStatus,
        CreatedAtUtcMs = 1,
        UpdatedAtUtcMs = 1,
    };

    private static SpatialReferenceDefinitionRecord Remint(SpatialReferenceDefinitionRecord value) =>
        SpatialReferenceRules.Create(value with { DefinitionFingerprint = string.Empty });

    private static SpatialReferenceDefinitionRecord WithProvenance(
        SpatialReferenceDefinitionRecord definition,
        string provenance,
        bool refreshIdentityDigest = false)
    {
        var id = definition.SpatialReferenceId;
        if (refreshIdentityDigest)
        {
            var canonical = WorldView.Domain.Fields.FieldManifestCanonicalizer.Canonicalize(provenance);
            var digest = WorldView.Domain.Objects.CanonicalJson.Sha256Hex(canonical)[..16];
            var marker = id.LastIndexOf('-');
            id = id[..(marker + 1)] + digest;
        }
        return Remint(definition with { SpatialReferenceId = id, ProvenanceJson = provenance });
    }

    private static JsonDocument Parse(string json) => JsonDocument.Parse(json);

    [Fact]
    public void Evaluate_AcceptsCanonicalDefaultAsBranchA()
    {
        var definition = SpatialReferenceRules.CreateDefaultLocalCartesian(ProjectId, MapId, 10);
        var result = SpatialReferenceAdmissionPredicate.Evaluate(MapFor(definition), definition);
        Assert.True(result.Accepted, result.Detail);
        Assert.Equal(SpatialReferenceAdmissionBranch.BranchA, result.Branch);
    }

    [Fact]
    public void Evaluate_AcceptsGenuineAdoptionAsBranchB()
    {
        var definition = Materialize(Candidate());
        var result = SpatialReferenceAdmissionPredicate.Evaluate(MapFor(definition), definition);
        Assert.True(result.Accepted, $"{result.FailedCheck}: {result.Detail}");
        Assert.Equal(SpatialReferenceAdmissionBranch.BranchB, result.Branch);
    }

    [Fact]
    public void Evaluate_AcceptsGenuineTwoHopAdoptionAsBranchB()
    {
        var first = Materialize(Candidate());
        var second = Materialize(Candidate(first, 0.5m));
        var result = SpatialReferenceAdmissionPredicate.Evaluate(MapFor(second), second);
        Assert.True(result.Accepted, $"{result.FailedCheck}: {result.Detail}");
        Assert.Equal(SpatialReferenceAdmissionBranch.BranchB, result.Branch);
        Assert.Equal(3, second.DefinitionVersion);
    }

    [Fact]
    public void Evaluate_RejectsStaleDigestAtB7()
    {
        var definition = Materialize(Candidate());
        var id = definition.SpatialReferenceId;
        var replacement = id[..^1] + (id[^1] == '0' ? "1" : "0");
        var changed = Remint(definition with { SpatialReferenceId = replacement });
        var result = SpatialReferenceAdmissionPredicate.Evaluate(MapFor(changed), changed);
        Assert.False(result.Accepted);
        Assert.Equal("B7", result.FailedCheck);
    }

    [Fact]
    public void NB09_FabricatedDescendantWithStaleDigest_FailsB7AfterEarlierChecks()
    {
        var definition = Materialize(Candidate());
        var id = definition.SpatialReferenceId;
        var replacement = id[..^1] + (id[^1] == '0' ? "1" : "0");
        var changed = Remint(definition with { SpatialReferenceId = replacement });
        var result = SpatialReferenceAdmissionPredicate.Evaluate(MapFor(changed), changed);
        Assert.False(result.Accepted);
        Assert.Equal("B7", result.FailedCheck);
    }

    [Fact]
    public void Evaluate_RejectsNonCanonicalDeliveredProvenanceAtB13()
    {
        var definition = Materialize(Candidate());
        var changed = definition with { ProvenanceJson = " " + definition.ProvenanceJson + " " };
        var result = SpatialReferenceAdmissionPredicate.Evaluate(MapFor(changed), changed);
        Assert.False(result.Accepted);
        Assert.Equal("B13", result.FailedCheck);
    }

    [Fact]
    public void Evaluate_RejectsWrongProvenanceMapAtB9()
    {
        var definition = Materialize(Candidate());
        var json = definition.ProvenanceJson.Replace(
            MapId.ToString("D").ToLowerInvariant(),
            "99999999-9999-9999-9999-999999999999",
            StringComparison.Ordinal);
        var changed = WithProvenance(definition, json, refreshIdentityDigest: true);
        var result = SpatialReferenceAdmissionPredicate.Evaluate(MapFor(changed), changed);
        Assert.False(result.Accepted);
        Assert.Equal("B9", result.FailedCheck);
    }

    [Fact]
    public void Evaluate_RejectsProfileIdentityMismatchAtB11()
    {
        var definition = Materialize(Candidate());
        var changed = Remint(definition with
        {
            PrecisionProfile = definition.PrecisionProfile! with { ProfileId = $"profile-{MapId:N}-v99" },
        });
        var result = SpatialReferenceAdmissionPredicate.Evaluate(MapFor(changed), changed);
        Assert.False(result.Accepted);
        Assert.Equal("B11", result.FailedCheck);
    }

    [Fact]
    public void Evaluate_RejectsNonToEvenProfileAtB12()
    {
        var definition = Materialize(Candidate());
        var changed = Remint(definition with
        {
            PrecisionProfile = definition.PrecisionProfile! with { RoundingMode = MidpointRounding.AwayFromZero },
        });
        var result = SpatialReferenceAdmissionPredicate.Evaluate(MapFor(changed), changed);
        Assert.False(result.Accepted);
        Assert.Equal("B12", result.FailedCheck);
    }

    [Fact]
    public void Evaluate_RejectsUnknownMemberAtB14BeforeFieldChecks()
    {
        var definition = Materialize(Candidate());
        var json = definition.ProvenanceJson.Replace(
            "{",
            "{\"extra\":\"x\",",
            StringComparison.Ordinal);
        var changed = WithProvenance(definition, json, refreshIdentityDigest: true);
        var result = SpatialReferenceAdmissionPredicate.Evaluate(MapFor(changed), changed);
        Assert.False(result.Accepted);
        Assert.Equal("B14", result.FailedCheck);
    }

    [Fact]
    public void Evaluate_RejectsNonCanonicalRevisionGuidAtB15()
    {
        var definition = Materialize(Candidate());
        var json = definition.ProvenanceJson.Replace(
            RevisionId.ToString("D").ToLowerInvariant(),
            RevisionId.ToString("N"),
            StringComparison.Ordinal);
        var changed = WithProvenance(definition, json, refreshIdentityDigest: true);
        var result = SpatialReferenceAdmissionPredicate.Evaluate(MapFor(changed), changed);
        Assert.False(result.Accepted);
        Assert.Equal("B15", result.FailedCheck);
    }

    [Fact]
    public void Evaluate_RejectsNonCanonicalExtentDecimalAtB16()
    {
        var definition = Materialize(Candidate());
        var json = definition.ProvenanceJson.Replace("\"minX\":\"-1\"", "\"minX\":\"-1.0\"", StringComparison.Ordinal);
        var changed = WithProvenance(definition, json, refreshIdentityDigest: true);
        var result = SpatialReferenceAdmissionPredicate.Evaluate(MapFor(changed), changed);
        Assert.False(result.Accepted);
        Assert.Equal("B16", result.FailedCheck);
    }

    [Fact]
    public void Evaluate_RejectsChangedFixedTokenAtB17()
    {
        var definition = Materialize(Candidate());
        var json = definition.ProvenanceJson.Replace("\"user_input\"", "\"derived\"", StringComparison.Ordinal);
        var changed = WithProvenance(definition, json, refreshIdentityDigest: true);
        var result = SpatialReferenceAdmissionPredicate.Evaluate(MapFor(changed), changed);
        Assert.False(result.Accepted);
        Assert.Equal("B17", result.FailedCheck);
    }

    [Fact]
    public void Evaluate_RejectsAdoptionShapedDefinitionWithoutProfileAtB2()
    {
        var adopted = Materialize(Candidate());
        var changed = Remint(adopted with { PrecisionProfile = null });
        var result = SpatialReferenceAdmissionPredicate.Evaluate(MapFor(changed), changed);
        Assert.False(result.Accepted);
        Assert.Equal("B2", result.FailedCheck);
    }

    [Fact]
    public void Evaluate_RejectsProfileFreeNonDefaultAtB2RatherThanInventingBranchA()
    {
        var defaultDefinition = SpatialReferenceRules.CreateDefaultLocalCartesian(ProjectId, MapId, 10);
        var changed = Remint(defaultDefinition with { SpatialReferenceId = "custom:local-frame" });
        var result = SpatialReferenceAdmissionPredicate.Evaluate(MapFor(changed), changed);
        Assert.False(result.Accepted);
        Assert.Equal("B2", result.FailedCheck);
    }

    // ---- Branch exclusivity (direct assertions; CLOSURE-01 §3.4 positive controls) ----

    [Fact]
    public void BranchExclusivity_BranchARecordAdmittedByA_IsRejectedByB()
    {
        var definition = SpatialReferenceRules.CreateDefaultLocalCartesian(ProjectId, MapId, 10);
        var map = MapFor(definition);
        var admission = SpatialReferenceAdmissionPredicate.Evaluate(map, definition);
        Assert.True(admission.Accepted, admission.Detail);
        Assert.Equal(SpatialReferenceAdmissionBranch.BranchA, admission.Branch);

        // The same Branch A record handed directly to Branch B must be rejected by a specific
        // ordered check (B2: no precision profile), never admitted and never invented a mapping.
        var branchB = SpatialReferenceAdmissionPredicate.EvaluateBranchB(map, definition);
        Assert.False(branchB.Accepted);
        Assert.Equal("B2", branchB.FailedCheck);
        Assert.Null(branchB.Branch);
    }

    [Fact]
    public void BranchExclusivity_BranchBRecordAdmittedByB_IsRejectedByA()
    {
        var definition = Materialize(Candidate());
        var map = MapFor(definition);
        var admission = SpatialReferenceAdmissionPredicate.Evaluate(map, definition);
        Assert.True(admission.Accepted, $"{admission.FailedCheck}: {admission.Detail}");
        Assert.Equal(SpatialReferenceAdmissionBranch.BranchB, admission.Branch);

        // The same Branch B record handed directly to Branch A's canonical-default validator
        // must fail (the adoption ID is not the map-scoped canonical default identity).
        Assert.Throws<CoreDomainConflictException>(
            () => SpatialReferenceRules.ValidateDefaultLocalCartesian(definition, map));
    }

    // ---- B10 fail-closed catch-all ----

    [Fact]
    public void B10_UnexpectedExceptionInsideEvaluation_IsConvertedToDeterministicReject()
    {
        var definition = Materialize(Candidate());
        var map = MapFor(definition);

        // Control: the same record without the fault is admitted by Branch B (the seam does not
        // alter normal evaluation and specific rejections/admissions are never overridden).
        var clean = SpatialReferenceAdmissionPredicate.Evaluate(map, definition);
        Assert.True(clean.Accepted, $"{clean.FailedCheck}: {clean.Detail}");

        var faulted = SpatialReferenceAdmissionPredicate.Evaluate(
            map, definition, branchBFault: () => throw new InvalidOperationException("injected unexpected failure"));
        Assert.False(faulted.Accepted);
        Assert.Equal("B10", faulted.FailedCheck);
        // Deterministic output: the detail names only the exception type — no message,
        // random value, timestamp or unstable ToString().
        Assert.Contains("InvalidOperationException", faulted.Detail, StringComparison.Ordinal);
        Assert.DoesNotContain("injected unexpected failure", faulted.Detail, StringComparison.Ordinal);
    }

    [Fact]
    public void B10_ProcessFatalExceptionsAreNotSwallowed()
    {
        var definition = Materialize(Candidate());
        var map = MapFor(definition);
        Assert.Throws<AccessViolationException>(
            () => SpatialReferenceAdmissionPredicate.Evaluate(
                map, definition, branchBFault: () => throw new AccessViolationException("managed fatal probe")));
    }
}

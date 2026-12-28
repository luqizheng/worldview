using System.Buffers.Binary;

namespace WorldView.TestFixtures.Pra05;

/// <summary>
/// Deterministic GUID derivation for synthetic fixtures: no Guid.NewGuid, no clock, no process state.
/// Every GUID is a pure function of (family, fixture seed, index).
/// </summary>
public static class Pra05DeterministicIds
{
    private const int FamilyProject = 0x0505_0001;
    private const int FamilyMap = 0x0505_0002;
    private const int FamilyRootHistory = 0x0505_0003;
    private const int FamilyRevision = 0x0505_0004;
    private const int FamilyObject = 0x0505_0100;
    private const int FamilyComponent = 0x0505_0101;
    private const int FamilySpatial = 0x0505_0102;

    public const string SpatialReferenceId = "pra05-fixture-local-cartesian/v1";
    public const int SpatialReferenceDefinitionVersion = 1;
    public static readonly string SpatialReferenceFingerprint = new('a', 64);

    public static Guid ProjectId(int seed) => Create(FamilyProject, seed, 0);
    public static Guid MapId(int seed) => Create(FamilyMap, seed, 0);
    public static Guid RootHistoryId(int seed) => Create(FamilyRootHistory, seed, 0);
    public static Guid RevisionId(int seed) => Create(FamilyRevision, seed, 0);
    public static Guid SpatialReferenceGuid(int seed) => Create(FamilySpatial, seed, 0);
    public static Guid ObjectId(int seed, int objectIndex) => Create(FamilyObject, seed, objectIndex);
    public static Guid ComponentId(int seed, int objectIndex) => Create(FamilyComponent, seed, objectIndex);

    public static Guid Create(int family, int seed, int index)
    {
        Span<byte> bytes = stackalloc byte[16];
        BinaryPrimitives.WriteInt32LittleEndian(bytes[..4], family);
        BinaryPrimitives.WriteInt32LittleEndian(bytes[4..8], unchecked(seed * 31 + 7));
        BinaryPrimitives.WriteInt64LittleEndian(bytes[8..16], index);
        return new Guid(bytes);
    }
}
# WP-TEST-ARCHITECTURE-01 — Baseline Audit and Test Classification

**Status:** Implementation, first full test pass, measured performance comparison and independent review complete; P2-01 async-contract correction is included and its final four-platform CI run is pending  
**Baseline:** master @ 41b2385dad1d91dc7d25ba3288ce7125d1692002  
**Working branch:** refactor/test-architecture-layering  
**Related paused work:** MAP-EXTENT-01 PR #62 is closed and unmerged; branch `work/map-extent-01-implementation` is retained. Do not modify or test it until this package is integrated.

## 1. Scope and execution constraints

This audit is read-only with respect to production and test source. It establishes the current project/test inventory before implementation. WP-TEST-ARCHITECTURE-01 proceeds serially, in one branch and one PR.

Target layers:
1. **Pure logic:** no SQLite, disk or migration. Domain/Application rules use existing boundaries and narrowly scoped fakes only where a real port already exists or is justified by production architecture.
2. **Data access:** real SQLite SQL, constraints and transactions against isolated :memory: connections; migrations run against memory databases. No filesystem database unless the behavior under test is explicitly file-dependent.
3. **Infrastructure integration:** only tests whose assertion requires actual OS file/package/database-file behavior, such as reopen, atomic file publication, recovery, corruption, cross-connection locking or lifecycle.

Do not weaken assertions, remove scenarios, hide slow tests, or change production SQLite defaults. Keep foreign_keys=ON, current connection coordination, busy_timeout=5000, journal mode and synchronous defaults unchanged. No WAL and no test-wide synchronous=OFF.

## 2. Repository and test inventory

- Master baseline: 41b2385dad1d91dc7d25ba3288ce7125d1692002.
- Open PRs at audit time: PR #62 only (Draft MAP-EXTENT-01).
- Test projects: 5.
- Test source files: 108 C# files across the five test projects.
- Infrastructure.Tests: 33 C# test files and 407 test cases in the latest successful Windows Debug CI.
- Test totals from that CI run:

| Test project | Passed | Duration |
|---|---:|---:|
| Application.Tests | 190 | 5.000 s |
| Desktop.Tests | 182 | 6.688 s |
| Infrastructure.Tests | 407 | 6m 47.423s |
| Domain.Tests | 389 | 5.136 s |
| Presentation.Tests | 111 | 1.465 s |
| **Total** | **1,279** | **6m 48.110s** |

Source: successful master Actions run #46577061572, Windows Debug job. The measured Infrastructure test duration is 407.423 seconds, materially above the earlier ~357-second estimate. This is one CI observation, not a universal benchmark. The user-provided local baseline is approximately 44.4 seconds; a same-machine local measurement has not yet been run in this audit.

The workflow runs the solution test suite with:
dotnet test WorldView.sln --configuration Debug --no-build --no-restore -- --show-slowest-tests 20

## 3. Infrastructure.Tests classification inventory

Classification is by current test class/file and intended destination. Files marked **split** contain more than one kind of assertion; split them by test responsibility rather than moving the whole file mechanically.

| Current test file | Target layer | Disposition / rationale |
|---|---|---|
| Assets/AssetIntegrityVerificationTests.cs | L3 | Real managed-file bytes/hash, missing/corrupt file and Asset Store behavior; retain actual files. Separate any pure hash/metadata rule only if it duplicates a Domain rule test. |
| Assets/FieldPayloadFileStoreTests.cs | L3 | Staging, cleanup, managed payload paths and file publication are filesystem behavior. |
| Persistence/CoreDomain/Cd01EndToEndTests.cs | L3 | Project package creation/open and on-disk SQLite/package layout are end-to-end filesystem behavior. |
| Persistence/CoreDomain/Cd02AggregateVectorConformanceTests.cs | L1 | Pure aggregate conformance vectors; move to Domain.Tests. It does not need Infrastructure. |
| Persistence/CoreDomain/Cd02AssetPersistenceTests.cs | L2 | Real Asset SQL, constraints, integrity metadata and transaction behavior; use memory SQLite. |
| Persistence/CoreDomain/Cd02FieldDatasetPersistenceTests.cs | Split L1/L2/L3 | Extract manifest canonicalization, schema/semantic validation vectors and pure rejection rules to Domain.Tests; keep SQL lineage/constraints in L2; retain managed-file publication, recovery and corruption tests in L3. |
| Persistence/CoreDomain/Cd02MapEditorIntegrationTests.cs | L2 | Core Domain map-editor integration over real SQL; memory SQLite is sufficient unless a test explicitly proves file reopen. |
| Persistence/CoreDomain/Cd02ObjectPersistenceTests.cs | L2 | Object, revision and relational SQL tests use memory SQLite; file reopen was extracted. |
| Persistence/CoreDomain/Cd02ObjectPersistenceFileLifecycleTests.cs | L3 | Preserves the explicit object-database file reopen and package validation test. |
| Persistence/Fixtures/SqliteMemoryDatabaseFixtureTests.cs | L2 | Verifies real memory database isolation and production connection PRAGMA defaults. |
| Persistence/CoreDomain/CoreDomainInitialMigrationTests.cs | L2 | Real EF migrations and schema assertions are required, but can run on an isolated in-memory SQLite connection. |
| Persistence/CoreDomain/CoreDomainModelSnapshotDiagnosticsTests.cs | L2 | EF model diagnostics; already uses SQLite memory. Keep as a reference pattern and consolidate with the common fixture. |
| Persistence/CoreDomain/CoreDomainPersistenceTests.cs | Split L2/L3 | SQL CRUD, constraints and transaction tests move to memory SQLite; retain only cases that assert database-file reopen or distinct file-backed database behavior in L3. |
| Persistence/CoreDomain/CoreDomainPersistenceMemoryTests.cs | L2 | Extracted map/branch SQL persistence, FK and query adapter cases now run on the shared memory fixture; file/package identity cases remain in the file-backed class. |
| Persistence/CoreDomain/CoreMapInitialStateConvergenceMigrationTests.cs | L2 | Migration and schema convergence can run against memory SQLite. |
| Persistence/CoreDomain/FieldPackageImportExportAuthorityTests.cs | Split L2/L3 | SQL authority/immutability assertions use memory SQLite; destination file creation, no-overwrite, atomic output and filesystem cleanup remain L3. |
| Persistence/CoreDomain/FieldPackageImportTests.cs | Split L2/L3 | Stream parsing and SQL publication use memory SQLite; managed-file import, publication and cleanup scenarios retain real Field Payload files. |
| Persistence/CoreDomain/FieldPackageOwnerContextValidationTests.cs | L2; extract pure rules to L1 | Current owner-context integration is database-backed. Move standalone schema/semantic decisions to Domain/Application tests only where a production pure rule exists. |
| Persistence/CoreDomain/Foundation01CApplicationOrchestrationTests.cs | Split L1/L2/L3 | Test orchestration decisions at the Application boundary with a fake only if an existing Asset Store port supports it; real SQL atomic publication remains L2; actual managed-file publication/reconciliation remains L3. Do not invent an interface just to mock SQLite. |
| Persistence/CoreDomain/Foundation01CEnvelopeIntegrityTests.cs | L3 | Retains only two genuine file cases: real Asset Store envelope validation and database-file reopen; SQL validation cases moved to the memory class. |
| Persistence/CoreDomain/Foundation01CEnvelopeIntegrityMemoryTests.cs | L2 | Envelope/evidence SQL validation, trigger and rollback tests run against memory SQLite; real Asset Store and database reopen tests remain in the file-backed class. |
| Persistence/CoreDomain/Foundation01CFingerprintReadIntegrityTests.cs | L3 | Retains only the explicit fresh database-file reopen test; SQL tamper/fingerprint cases moved to the memory test class. |
| Persistence/CoreDomain/Foundation01CFingerprintReadIntegrityMemoryTests.cs | L2 | v1/v2 fingerprint dispatch, tamper and fail-closed read tests run against memory SQLite; the explicit reopen case remains file-backed. |
| Persistence/CoreDomain/Foundation01CInsertionBoundaryTests.cs | L2 | Public persistence boundary and transaction gate must be tested against real memory SQLite. |
| Persistence/CoreDomain/Foundation01CLineageIntegrationTests.cs | Split L2/L3 | Undo/Redo, branch lineage and row integrity use memory SQLite; the explicit close/reopen scenario remains L3. |
| Persistence/CoreDomain/Foundation01CReadIntegrityTests.cs | L2 | Read projections and tamper/fail-closed checks require SQL; use memory SQLite unless a specific reopen assertion is present. |
| Persistence/CoreDomain/Foundation01CReconciliationTests.cs | L2 | Revision-to-Asset reference reconciliation is relational SQL only; memory SQLite is sufficient. |
| Persistence/CoreDomain/Foundation01CRevisionAssetMigrationTests.cs | L2 | Real migration, row preservation and constraints should use memory SQLite; no inherent disk behavior is required by schema migration. |
| Persistence/CoreDomain/Foundation01CRevisionPublicationTests.cs | L2 | Revision append, transaction rollback, triggers and read projections use memory SQLite. |
| Persistence/CoreDomain/GeometryAtomicPublicationTests.cs | L2 | Atomic SQL publication and rollback are data-access tests; memory SQLite preserves the real transaction boundary. |
| Persistence/CoreDomain/GeometryEnvelopeVocabularySchemaConsistencyTests.cs | L2 | SQL schema/vocabulary consistency; already uses SQLite memory. |
| Persistence/CoreDomain/PersistenceConcurrencyTests.cs | L3 | Preserve the real shared-connection coordinator, independent adapters, cross-connection/file locking and transaction interleavings. Do not mock or weaken these tests. |
| Persistence/CoreDomain/PersistenceDomainIntegrityTests.cs | L2 | SQL lineage/FK/CHECK/unique constraints and cross-project isolation use independent memory databases; corrupt-row injection temporarily toggles FK on the same coordinated connection. |
| Persistence/CoreDomain/Wp20aMapCreationTests.cs | L3 | Project creation, package files and reopen/recovery lifecycle require real filesystem behavior. |
| Persistence/RealPackageFlowTests.cs | L3 | Project package directory/database/assets/staging/backup layout and recovery are filesystem integration. |
| Persistence/SqlitePackageDatabaseTests.cs | L3 | File creation, corruption, reopen and file lifecycle are explicitly the subject. |
| Settings/SettingsDocumentFileStoreTests.cs | L3 | File path, staging cleanup, corruption and symlink/path behavior. |
| Settings/SettingsDocumentPersistenceTests.cs | L3 with memory SQLite | Every scenario exercises immutable settings document files, hash verification, recovery or SQL/file rollback; keep real files and use memory SQLite for metadata. |

### 3.1 Initial count of disk-backed fixtures

Source inspection found disk-backed temporary roots / file-backed SQLite setup in approximately 30 of the 33 Infrastructure test files. The exceptions include the pure aggregate-vector conformance class and two schema/model diagnostic classes that already use SQLite memory. This is a fixture-level inventory; final Layer 2/Layer 3 test counts must be computed after splitting mixed classes, not inferred from the table row count.

### 3.2 Known slow-test concentration

The latest Windows Debug diagnostics identify the following Infrastructure tests as the largest costs:

| Test | Duration |
|---|---:|
| Foundation01CRevisionAssetMigrationTests.Migration_AddsRevisionAssetStorage_AndEnforcesDatabaseInvariants | 46.857 s |
| Foundation01CReadIntegrityTests.ComponentIdMismatch_FailsClosed | 41.664 s |
| PersistenceConcurrencyTests.Concurrent_TwoWritersOnSameConnection_BothCommitFully | 41.130 s |
| PersistenceDomainIntegrityTests.Lineage_OwnerlessBranchOwnedHistory_IsRejected | 28.906 s |
| Foundation01CApplicationOrchestrationTests.MissingPrecisionProfile_RejectedBeforeAssetPublicationOrCoreWrites | 24.880 s |
| Foundation01CApplicationOrchestrationTests.MissingPublishedBytes_RejectedBeforeCoreRegistration | 21.974 s |
| PersistenceDomainIntegrityTests.Schema_ForeignKeyViolations_AreRejected | 17.959 s |
| PersistenceConcurrencyTests.Concurrent_ReadersAndWriters_NeverObservePartialMapStructure | 13.848 s |
| PersistenceConcurrencyTests.Transaction_InProgress_BranchOwnedHistoriesAlwaysPairedWithBranch | 12.669 s |
| Foundation01CReadIntegrityTests.AssetHashMismatch_FailsClosed | 10.885 s |

The 41-second concurrency cases and real file lifecycle cases are not to be removed for speed. The migration and SQL-integrity cases are first candidates for the memory fixture, after which their timings must be measured again. Slow tests must not be skipped or filtered out of the normal verification path.

## 3.3 Method-level classification for mixed classes

The following is the method-level split map. It is deliberately explicit so that class names do not dictate the layer and no test is silently weakened or dropped.

### Cd02FieldDatasetPersistenceTests

- **L1 — already moved to Domain.Tests:** CanonicalFieldManifest_IsIdempotentAndPropertyOrderIndependent; PublishedValidationVector_Mnf023CanonicalizationIsIdempotent; PublishedValidationVector_Mnf024PropertyOrderDoesNotChangeCanonicalBytes; PublishedValidationVector_Mnf027AllowsFixtureOnlyProfileWithoutPromotingIt.
- **L2 — memory SQLite:** SpatialReferenceDefinition_PersistsTypedProfileAndMapBinding; PublishRevision_RejectsSpatialIdentityThatDoesNotMatchMapOwner; PublishRevision_CreatesDatasetThenAppendsImmutableLineage; PublishRevision_CanonicalizesManifestBeforePersistence; PublishRevision_RejectsDuplicateManifestObjectKeys; PublishRevision_RejectsNaNManifestNumbers; PublishRevision_PreservesExactDecimalStringPrecision; PublishRevision_AcceptsJcsCanonicalManifestWithJcsOnlyStringSpellings; PublishRevision_KeepsExponentFormCodecParametersByteIdenticalAndReadable; PublishRevision_AcceptsRegisteredLandWaterManifest; PublishRevision_RejectsManifestMissingRequiredSchema; PublishRevision_RejectsUnregisteredDescriptorSemantics; PublishRevision_RejectsManifestDescriptorMismatch; PublishRevision_RejectsStaleExpectedCurrentRevision; PublishRevision_PersistsAndReadsExactSqliteBlobPayload; ReadFieldPayloadBlob_RejectsSameLengthBytesWithWrongHash; FieldRevisionSchema_UsesDedicatedPayloadWithoutGenericAssetForeignKey; PublishedRevisionRows_AreImmutable; FindFieldRevision_FailsClosedWhenPersistedSemanticsIdTampered; FindFieldRevision_FailsClosedWhenPersistedSchemaVersionTampered; FindFieldDataset_FailsClosedWhenPersistedDescriptorPinTampered; DatasetDescriptorPin_UpdateIsBlockedByDatabaseTrigger; RegisteredDescriptors_CoexistAsIndependentDatasetsOnSameMap; PublishRevision_FailureRollsBackNewDatasetAndRevision; PublishedValidationVector_RejectsInvalidManifest; PublishRevision_PersistsManifestUsingRfc8785CanonicalBytes; PublishedValidationVector_Mnf025PreservesDecimalLexicalPrecision; PublishRevision_EnforcesFieldAndSpatialSemanticRequirements; PublishRevision_RejectsManifestStringsOutsideSchemaBounds; PublishRevision_RejectsMissingManifestSchemaIdentity; PublishRevision_RejectsUnknownDescriptorSchemaVersion; PublishRevision_RejectsDuplicateCodecIds.
- **L3 — real Field Payload files, with memory SQLite:** FieldPayloadReader_OpensVerifiedManagedFileThroughUnifiedReadPath; FieldPayloadPublisher_RetainsFileWhenSqlitePublicationTransactionRollsBack; FieldPayloadIntegrityReconciler_MarksCorruptionAndCollectsOnlyUnreferencedFiles; FieldPayloadIntegrityReconciler_MarksMissingManagedFile; ProjectOpenRecovery_CleansStagingAndOrphansAndVerifiesReferencedPayloads; FieldPayloadReader_RejectsManagedFileWithSameLengthWrongHash; FieldPayloadPublisher_CancellationAfterAtomicFilePublicationLeavesRecoverableOrphan.

### FieldPackageImportTests

- **L2 — memory SQLite / streams:** Import_SqliteBlobPath_PublishesInternalPayloadNotRawPackage; Import_RejectsCorruptTileBeforeAnyPersistence; Import_RejectsStructurallyBrokenPackageWithoutSideEffects; Import_RejectsOwnerContextMismatchBeforeStagingAnyBytes; Import_SqliteBlobPublicationCasFailureLeavesNoRevision; Import_IntoExistingDatasetWithWrongIdentityFailsWithoutSideEffects; Import_SequentialRevisionsBuildLineage; Import_RejectsUnknownStorageKindAndUnreadableStream; Import_DefaultPolicyRejectsGoldenFixtureOnlyProfileWithoutSideEffects; Import_ProductionProfileImportsUnderDefaultPolicy; Import_CancelledDuringTileValidationLeavesNoSideEffects.
- **L3 — real Field Payload files, with memory SQLite:** Import_ManagedFilePath_PublishesInternalPayloadNotRawPackage; Import_ManagedFilePublicationCasFailureRetainsOrphanForReconciliation; Import_ManagedFileStagingFailureLeavesNoStagingOrRevision; Import_PreCancelledTokenProducesNoSideEffects (covers both SQLiteBlob and ManagedFile and asserts staging cleanup); Import_CancelledDuringManagedFileStagingCleansStagingAndLeavesNoRevision.

### FieldPackageImportExportAuthorityTests

- **L2 — memory SQLite:** Export_ManifestJsonUpdateThroughSqlIsBlockedByImmutabilityTrigger.
- **L3 — real export destination files, with memory SQLite:** RoundTrip_GoldenMinimal_BlobImport_ExportIsByteIdentical; RoundTrip_GoldenEdge_ManagedFileImport_ExportIsByteIdentical; Export_DoesNotChangeDatasetCurrentPointerOrRevisionRows; Export_RepeatedExportsOfSameRevisionAreDeterministic; Export_RefusesToOverwriteExistingPackage; Export_DefaultPolicyRejectsGoldenFixtureRevisionAndCreatesNoFile; Export_MissingRevisionFailsTyped; Export_PayloadLengthMismatchWithGridPlanFailsTyped; Export_UnknownPayloadFormatFailsTyped; Export_PreCancelledTokenLeavesNoDestinationFile; all Export_TamperedManifest* cases; Export_TamperedCodecParameter* cases; Export_UntamperedRevisionStillRoundTripsByteIdenticallyBesideTamperedOne.

### Foundation01CApplicationOrchestrationTests

- **L2 — memory SQLite plus stub Asset Store:** RiverReach_RejectedBeforeAssetPublicationOrCoreWrites; MissingPrecisionProfile_RejectedBeforeAssetPublicationOrCoreWrites; MismatchedEnvelopeProfile_RejectedBeforeAssetPublicationOrCoreWrites; AssetStoreHashMismatch_RejectedBeforeCoreRegistration; MissingPublishedBytes_RejectedBeforeCoreRegistration; CorruptPublishedBytes_RejectedBeforeCoreRegistration; EmptyMultiGeometry_RejectedBeforeAssetPublicationOrCoreWrites.
- **L3 — real Asset Store files plus memory SQLite:** RequiredRole_PublishesBytesRegistersVerifiedAssetAndCommitsV2Revision; NonEmptyMultiGeometry_PublishesBytesAndCommitsV2Revision.

### Foundation01CEnvelopeIntegrityTests and Foundation01CFingerprintReadIntegrityTests

- **L2 — memory SQLite:** every envelope/evidence validation, trigger, tamper, transaction rollback, fingerprint, v1/v2 chain and fail-closed assertion; these now live in the *MemoryTests classes.
- **L3 — real filesystem/database behavior:** Foundation01CEnvelopeIntegrityTests.ValidateUseCase_PersistsEvidenceForEnvelopeBytes_AndRefusesNonEnvelopeBytes (real Asset Store bytes) and EvidenceAndLinks_SurviveReopenWithoutReparsingBytes (database-file reopen); Foundation01CFingerprintReadIntegrityTests.ReopenedDatabase_MixedChainStillVerifiedFailClosed.

### CoreDomainPersistenceTests

- **L2 — now extracted to CoreDomainPersistenceMemoryTests:** FreshBootstrap_AppliesCoreDomainMigrations; MapPersistence_*; MapCreation_*; BranchPersistence_*; WorkspaceResolver_RejectsForeignMapBranchAndBadTime; MapQueryAdapter_*.
- **L3 — package identity / actual package database behavior:** Reopen_IsIdempotentAndPassesValidation; ProjectIdentity_CreateThenReopen_ReadsSameIdentity; ProjectIdentity_SecondCreate_IsRejected; ProjectIdentity_EscapeRelativePath_IsRejected; ProjectIdentity_BlankName_IsRejected; ProjectIdentity_NotEstablished_WhenNoRow; ProjectIdentity_MultipleRows_FailsClosed; ProjectIdentity_InvalidUuidText_FailsClosed.

### SettingsDocumentPersistenceTests and AssetIntegrityVerificationTests

All SettingsDocumentPersistenceTests remain **L3** because every case exercises actual settings document file publication, hash verification, orphan recovery, missing/corrupt files or SQL/file rollback; SQLite metadata now uses the memory fixture.

All AssetIntegrityVerificationTests remain **L3** because every case reads, verifies or mutates actual Asset Store bytes/files; SQLite metadata now uses the memory fixture.

## 4. Migration sequence

1. Complete per-test classification: split mixed classes into named test groups and record each test method's target layer before moving it.
2. Establish shared SQLite memory fixture: keep a connection open for the fixture lifetime; enable foreign keys; isolate each test; do not enable WAL or alter synchronous/journal settings. Provide explicit migration-to-target helpers.
3. Move pure conformance and rule tests: relocate aggregate vectors and extracted canonicalization/validation cases to Domain.Tests/Application.Tests; do not add a new generic abstraction for every class.
4. Migrate SQL tests: replace disk database setup with the shared memory fixture while preserving real EF migration, constraints, triggers, transactions, rollback, mapping and read-integrity assertions.
5. Split genuine file tests: retain temp-directory/database fixtures only for file semantics; where a mixed test needs both SQL and file publication, retain the real file behavior and avoid redundant full database initialization.
6. Review interfaces: introduce only a minimal Store/Repository port when Application business behavior currently reaches concrete Infrastructure persistence and a meaningful fake enables a real business test. Do not expose SQL/SQLite to Application and do not add interfaces solely for mocking.
7. Re-measure: same Windows machine/configuration and same complete test set. Report per-project/per-class timings and test counts.
8. Independent review and four-platform CI: Windows/macOS Debug/Release; no test count or assertion reduction.

## 5. Acceptance and measurement rules

- Preserve all 1,279 currently passing test cases unless a test is replaced by an equal or stronger assertion in the correct layer; document exact before/after counts.
- Infrastructure test count may change because pure tests move to Domain/Application projects. The solution-wide count must not decrease without a reviewed, equivalent replacement.
- Local target: Infrastructure.Tests <= 20 seconds from the user-provided ~44.4-second local baseline, measured on the same machine.
- Windows CI target: Infrastructure.Tests Test step <= 90–120 seconds from the observed 407.423-second baseline.
- If targets are not met, report measured values and remaining slowest tests. No claims based on estimates.
- Preserve real SQLite foreign keys, CHECK/UNIQUE constraints, triggers, transactions, rollback and mapping coverage.
- Preserve actual disk tests for package creation/reopen, file publication/recovery, corruption, file lifecycle and connection/locking semantics.
- No production SQLite setting changes, no WAL, no default synchronous=OFF, no reduction of test assertions, and no test skipping.

## 6. Implementation progress (pre-first-pass record; superseded by §7)

The audit is based on master 41b2385. The following test-only changes have been authored on this branch; no production source, production schema, migration or SQLite runtime defaults have been changed:

- Added Persistence/Fixtures/SqliteMemoryDatabase.cs: one isolated, long-lived SQLite :memory: connection per test instance, reusing the production SqliteConnectionAccess coordinator and its foreign_keys=ON / busy_timeout=5000 setup. It does not pretend to implement the file-oriented IPackageDatabase contract.
- Added an internal SqliteCoreDomainDatabase(SqliteConnectionAccess) constructor for direct use of an already-owned in-memory connection; the public production constructor still requires the real package database.
- Added internal connection-based construction for CoreDomainSettingsDocumentRepository and an existing-repository recovery overload; added a Core Domain port overload for CoreDomainFieldPayloadRecovery. These reuse existing ports rather than adding new generic interfaces.
- Added SqliteMemoryDatabaseFixtureTests to assert memory isolation, foreign_keys=ON, busy_timeout=5000 and no WAL.
- Added RejectingFieldPayloadFileStore for blob-only import/read tests; it fails if managed-file I/O is attempted. Field Payload and Asset file stores are now created lazily only in test methods assigned to L3, so L2 methods do not create temp directories as a side effect of the test-class constructor.
- Converted CoreDomainInitialMigrationTests, CoreMapInitialStateConvergenceMigrationTests and Foundation01CRevisionAssetMigrationTests to memory SQLite while retaining real EF migrations and their existing schema/data assertions.
- Converted GeometryAtomicPublicationTests and Foundation01CRevisionPublicationTests to memory SQLite; their transaction, rollback, CAS, trigger and revision assertions remain real SQLite.
- Split Foundation01CEnvelopeIntegrityTests and Foundation01CFingerprintReadIntegrityTests into memory-only SQL test classes plus minimal file-backed classes for the genuine file behaviors (Asset Store validation and database reopen). Envelope integrity now has 19 SQL-focused test methods/theory groups on memory SQLite and two file tests; fingerprint integrity has seven SQL tests on memory SQLite and one file-reopen test.
- Converted Foundation01CReadIntegrityTests, Foundation01CInsertionBoundaryTests, Foundation01CReconciliationTests, Cd02AssetPersistenceTests and Cd02MapEditorIntegrationTests to memory SQLite.
- Converted the SQL side of Foundation01CApplicationOrchestrationTests, Cd02FieldDatasetPersistenceTests, FieldPackageImportTests, FieldPackageImportExportAuthorityTests, FieldPackageOwnerContextValidationTests, SettingsDocumentPersistenceTests and AssetIntegrityVerificationTests to memory SQLite while retaining their actual Asset Store / Field Payload / Settings document filesystem behavior.
- Converted PersistenceDomainIntegrityTests to independent isolated memory databases; its corruption fixture now temporarily disables and restores foreign_keys on the same coordinated connection solely to plant intentionally invalid rows, with the default fixture state remaining foreign_keys=ON.
- Split CoreDomainPersistenceTests: the SQL map/branch persistence, migration and query-adapter cases now live in CoreDomainPersistenceMemoryTests; package identity/path validation and actual database reopen remain file-backed.
- Extracted Cd02ObjectPersistenceFileLifecycleTests.cs for the actual database-file reopen test; the remaining Cd02ObjectPersistenceTests now use memory SQLite, including cross-project isolation with a second independent memory database.
- Split CoreDomainPersistenceTests: map/branch SQL persistence, migration and query-adapter cases moved to CoreDomainPersistenceMemoryTests; package identity creation, path validation and explicit database reopen remain file-backed.
- Moved Cd02AggregateVectorConformanceTests and its 55 embedded validation vectors from Infrastructure.Tests to Domain.Tests; the test logic and expected assertions are unchanged. Removed the now-unneeded resource from Infrastructure.Tests and linked the same source fixture into Domain.Tests.
- Moved four pure FieldManifestCanonicalizer tests from Cd02FieldDatasetPersistenceTests into the existing Domain.Tests canonicalizer suite. Their persistence-specific companion tests remain in Infrastructure.Tests.

The following remain intentionally file-backed because file semantics are explicit in every remaining case: PersistenceConcurrencyTests, SqlitePackageDatabaseTests, Cd01EndToEndTests, Wp20aMapCreationTests, RealPackageFlowTests, SettingsDocumentFileStoreTests, FieldPayloadFileStoreTests, CoreDomainPersistenceTests (package identity and reopen cases only), Cd02ObjectPersistenceTests (reopen case moved to its file-lifecycle class), Foundation01CEnvelopeIntegrityTests (real Asset Store/reopen cases only), Foundation01CFingerprintReadIntegrityTests (reopen case only), and Foundation01CLineageIntegrationTests (reopen scenario only; SQL semantics moved to the memory class in §7.1).

## 7. Implementation completion and first measured test pass (2026-12-01)

The implementation and first full build/test pass were completed and measured; the independent review then identified and corrected P2-01, with a focused regression test added. The current four-platform run validates that final correction and the resulting 1,283-test inventory. An initial build caught an ambiguous null argument in the new regression test because the class has two overloads; the test now explicitly casts null to `IPackageDatabase`.

### 7.1 Final method-level splits and fixes

- Independent review P2-01 found that the public settings recovery wrapper had lost its `async` modifier, changing null-argument failure delivery from a faulted Task to a synchronous throw. Restored the public async wrapper and added `CoreDomainSettingsDocumentRecoveryContractTests.ReconcileAsync_ArgumentValidationIsReturnedAsFaultedTask` to preserve the original API contract. The first CI build identified an ambiguous null overload in the test; an explicit `IPackageDatabase` cast fixed it in commit `c42ad81`.

- Split `Foundation01CLineageIntegrationTests` into two layers: the new `Foundation01CLineageIntegrationMemoryTests` (isolated SQLite :memory:) owns all Undo/Redo/redo-branch-selection SQL semantics assertions (`MixedV1ToV2Lineage_UndoRedoAndBranchSelection_PreserveExactLinks`); the file-backed class retains the explicit package-file reopen scenario (`MixedV1ToV2Lineage_SurvivesPackageFileReopen_PreserveExactLinks`), rebuilt on the same freshly-read cursor versions as the original sequence. This adds exactly one test case (one method becomes two).
- Restored `Cd02FieldDatasetPersistenceTests.PublishRevision_EnforcesFieldAndSpatialSemanticRequirements` (a six-row `[Theory]`: missing-unit / invalid-unit / missing-vertical-reference / missing-coordinate-precision / categorical-unit / categorical-vertical-reference). The class-to-memory conversion had dropped it silently; discovery-diffing the master and branch test DLLs found it as the only unpaired missing method and the exact source of a 6-case count gap. It is restored verbatim against the same memory fixture and helpers.
- Fixed the first compile pass of the previously never-built branch changes: two missing `using WorldView.Infrastructure.Persistence;` directives; restored `CountRows`/`ExecuteRaw` helpers to `Cd02ObjectPersistenceTests`; re-pointed four `new SqliteCoreDomainDatabase(_database)` fixtures to `_database.Core` (convergence + revision-asset migration tests); re-pointed `CoreDomainWorkspaceContextResolver`/`CoreDomainMapQueryService` constructions in `CoreDomainPersistenceMemoryTests` and `PersistenceDomainIntegrityTests` to the internal `SqliteCoreDomainDatabase` constructors; replaced an `ISqliteConnectionProvider` cast in `Cd02MapEditorIntegrationTests` with `_database.Access`; added the missing `MultiEnvelopeBytes`/`ReadLinks` helpers and `ProjectCreationPlan` using.
- Fixture call-site audit confirmed the lazy file-store design: in the four mixed classes (`Cd02FieldDatasetPersistenceTests`, `FieldPackageImportTests`, `FieldPackageImportExportAuthorityTests`, `Foundation01CApplicationOrchestrationTests`) constructors only compute the temp-root path string and touch the memory database; real `FieldPayloadFileStore`/`FileAssetStore` instances are created lazily inside L3 test methods only. `AssetIntegrityVerificationTests` and `SettingsDocumentPersistenceTests` remain fully L3 classes (root directory created in the constructor, per their classification).
- One classification slip fixed: `Export_RepeatedExportsOfSameRevisionAreDeterministic` imports and reads a managed Field Payload file, so its `Importer`/`Exporter` calls now pass `useFiles: true` (the audit's L3 list already assigned it there); the rejecting file-store guard correctly caught the misuse.

### 7.2 Mock framework decision: Moq

Per product-owner decision, service mocks use **Moq** (`devlooped/moq`, package version 4.21.0, BSD-3-Clause). Scope: mocks of existing production port interfaces only. The `StubAssetStore` hand-written fake in `Foundation01CApplicationOrchestrationTests` was converted to a `Mock<IAssetStore>` with the same cancel-then-return `PutAsync` contract and `Times.Once()`/`Times.Never()` verification replacing the `PutCalls` counter (same assertions). Boundaries that remain hand-written or real: the SQLite :memory: data-access layer is never mocked (Layer 2 requires real SQL); `RejectingFieldPayloadFileStore` is a fail-closed guard fixture, and `CorruptingAssetStore` is a wrapping decorator, not a service mock; the large existing fakes in Domain/Application/Desktop test projects stay as-is in this package.

### 7.3 Exact test-count reconciliation (solution-wide, no coverage loss)

| Test project | master @ 41b2385 | branch after first pass | delta explanation |
|---|---:|---:|---|
| Domain.Tests | 389 | 450 | +61 moved pure cases (57 aggregate conformance cases incl. 55 vectors + 4 canonicalizer cases) |
| Application.Tests | 190 | 190 | unchanged |
| Presentation.Tests | 111 | 111 | unchanged |
| Desktop.Tests | 182 | 182 | unchanged |
| Infrastructure.Tests | 407 | 350 | −61 moved to Domain.Tests; +2 SQLite fixture contract tests; +1 lineage split; +1 async API contract regression test. A silently dropped 6-case theory was discovered by count reconciliation and restored verbatim |
| **Total** | **1,279** | **1,283** | baseline + 2 fixture tests + 1 lineage split + 1 async API contract regression test |

Correction to the audit's §6 expectation: the predicted total was 1,281; the actual first-pass total is 1,282 because the lineage split adds one case on top of the two fixture tests. All 1,279 master cases have an equivalent or stronger assertion in the new layout; no test, scenario or assertion was removed or weakened. One additional infrastructure contract test verifies that the public settings-recovery async API continues to deliver argument-validation failures through its returned Task.

### 7.4 Measured durations (same machine, Windows, .NET 11.0, direct MTP DLL invocation)

| Configuration | Before (baseline) | After (first pass) |
|---|---:|---:|
| Infrastructure.Tests Debug | ~44.4 s (user-provided local baseline) | **27.8 s**, 349/349 green before the final non-I/O API contract test |
| Infrastructure.Tests Release | not measured locally | **29.4 s**, 349/349 green before the final non-I/O API contract test |
| Domain.Tests Debug | ~5.1 s (CI) | 0.22 s (local), 450/450 green |
| Application.Tests Debug | ~5.0 s (CI) | 0.41 s (local), 190/190 green |
| Presentation.Tests Debug | ~1.5 s (CI) | 0.11 s (local), 111/111 green |
| Desktop.Tests Debug | ~6.7 s (CI) | 0.91 s (local), 182/182 green |

### 7.4.1 Four-platform CI evidence (implementation head `e0fa99a`; latest PR head `9785bdb`, run 46592059111, all four jobs green)

| Job | Infrastructure.Tests | Solution total |
|---|---:|---:|
| windows-latest / Debug | **349 passed before the final isolated API-contract regression test was added, 1m 29.912 s** | 1,282 passed, 0 failed |
| macos-latest / Debug | 349 passed, 1m 02.663 s | 1,282 passed, 0 failed |
| windows-latest / Release | 349 passed (green) | 1,282 passed, 0 failed |
| macos-latest / Release | 349 passed (green) | 1,282 passed, 0 failed |

Windows Debug Infrastructure.Tests went from the 6m 47.423 s baseline (run #46577061572) to **1m 29.912 s (−78%)** on implementation head `e0fa99a`, meeting the §5 CI target of ≤ 90–120 s. The subsequent docs-only commit `9785bdb` was independently checked by run #46592059111: all four Windows/macOS Debug/Release jobs completed successfully on that exact HEAD. Solution-wide CI count is exactly 1,282 on all four jobs, matching the local reconciliation. The new Infrastructure slowest-20 on Windows Debug is now entirely the intentionally-real L3 classes: PersistenceConcurrencyTests (28.1 s / 15.4 s / 9.0 s / 4.7 s / 4.1 s cases), Wp20aMapCreationTests, Cd01EndToEndTests, and the file reopen suites (Lineage reopen 8.3 s, Fingerprint reopen 7.0 s, Envelope reopen 5.7 s / 5.1 s, Object reopen 4.7 s, ProjectIdentity 4.7 s / 4.3 s, Settings recovery 4.2 s). The former top costs are gone: Migration_AddsRevisionAssetStorage 46.9 s → off the list, ComponentIdMismatch_FailsClosed 41.7 s → 5.7 s class total, Lineage_OwnerlessBranchOwnedHistory 28.9 s and Schema_ForeignKeyViolations 18.0 s → off the list (now memory SQLite).

### 7.5 Next steps

1. **Independent diff review: ACCEPTED after P2-01 correction** against master @ `41b2385dad1d91dc7d25ba3288ce7125d1692002`; no blocking code findings. The review record is `docs/testing/WP-TEST-ARCHITECTURE-01-INDEPENDENT-REVIEW-01.md`.
2. **Windows/macOS × Debug/Release CI: DONE** — implementation run 46591169605 on `e0fa99a`; latest previously completed run 46592059111 on `9785bdb`, all four jobs green, 1,282/1,282 per job. The final P2-01 correction and its explicitly-disambiguated regression test are now included in the latest HEAD; a fresh four-platform run is required to confirm 1,283/1,283. Windows Debug Infrastructure.Tests 1m 29.912 s (§7.4.1). The local ≤ 20 s target (§5) remains unmet: residual cost is the intentionally-real L3 file/locking classes, which must not be removed or weakened. Further reduction should be a separate L3-scoped optimization (for example, reducing redundant per-test file setup) with the same file/locking assertions.
3. After PR #63 integration, resume MAP-EXTENT-01 from retained branch `work/map-extent-01-implementation`; PR #62 is closed and unmerged, so refresh it against current master before reopening or replacing the PR.

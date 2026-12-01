# WP-TEST-ARCHITECTURE-01 — Independent Review 01

**Disposition: ACCEPTED AFTER P2 CORRECTION — no remaining blocking findings**

- Repository: `luqizheng/worldview`
- PR: #63
- Reviewed base: `master` @ `41b2385dad1d91dc7d25ba3288ce7125d1692002`
- Reviewed implementation: `e0fa99a4c7c02f201cfb3a0e5b21fb97d016a6b8`
- Final reviewed PR HEAD: `d669800312a8767490ebdfee59c9f21e029baf14`
- Review date: 2026-12-01

## 1. Review scope

Reviewed the complete PR file inventory and diff, including:

- SQLite in-memory fixture and fixture contract tests.
- Internal connection-owner construction path for `SqliteCoreDomainDatabase`.
- Infrastructure adapter/recovery constructor changes.
- Domain conformance test relocation and embedded-resource linkage.
- Method-level splits of mixed SQL/file integration test classes.
- The retained file-backed concurrency, package lifecycle, reopen, recovery and file-store tests.
- Moq adoption for the existing `IAssetStore` port.
- Test project package references, audit report and `plan.md`.

## 2. Findings

### P2-01 — Preserve asynchronous exception delivery on the public settings recovery API

The refactor changed the public `CoreDomainSettingsDocumentRecovery.ReconcileAsync(IPackageDatabase, ...)` method from `async Task` to a non-async Task-returning wrapper. As a result, `ArgumentNullException.ThrowIfNull(database)` could escape synchronously instead of being represented by the returned faulted Task, changing the observable contract of the public asynchronous API.

**Correction:** restored the public `async Task` wrapper and awaited the injected-repository overload with `ConfigureAwait(false)` in commit `d56c660`. Added `CoreDomainSettingsDocumentRecoveryContractTests.ReconcileAsync_ArgumentValidationIsReturnedAsFaultedTask` in commit `ac93b1d` to lock in the original behavior. The first CI build caught overload ambiguity for the null argument; the test now casts explicitly to `IPackageDatabase` in commit `c42ad81`. The corrected code passed final four-platform CI run #46608479265 on exact PR HEAD `d669800`.

### Remaining blocking findings

None.

### Non-blocking follow-up

P2-01 was corrected by restoring the public async wrapper and adding a regression test that asserts null-argument validation is delivered through the returned Task. The local Infrastructure.Tests target of less than 20 seconds was not reached: the recorded result is 27.8 seconds Debug / 29.4 seconds Release versus the approximately 44.4-second local baseline. The audit identifies the residual cost as intentionally-real Layer 3 file/locking/reopen tests. These tests must not be removed, mocked or weakened. Any further reduction should be a separately scoped Layer 3 optimization that preserves the file and locking assertions.

## 3. Technical review conclusions

1. **SQLite memory fixture:** `SqliteMemoryDatabase` owns one `SqliteConnectionAccess(":memory:")`, opens it for the fixture lifetime and passes the production coordinator to the real `SqliteCoreDomainDatabase`. It does not fake SQLite or mock SQL behavior.
2. **Connection defaults:** fixture contract tests verify `foreign_keys=ON`, `busy_timeout=5000`, non-WAL journal mode and an empty main database filename; a separate test proves independent fixture isolation.
3. **Production boundary:** the new connection-owner constructors are internal. Existing public constructors continue to use the package database and its production connection coordinator. No production PRAGMA, journal, synchronous, WAL, timeout, transaction or lock policy was changed in the reviewed diff.
4. **Layer separation:** pure aggregate conformance and canonicalizer cases moved to Domain.Tests; SQL/migration/constraint/transaction assertions remain real SQLite tests on memory databases; explicit filesystem/package/reopen/recovery/locking cases remain file-backed.
5. **Coverage reconciliation:** the Debug discovery reconciliation is 1,279 baseline cases to 1,283 current cases: 61 pure cases moved between projects, two SQLite fixture contract tests added, one lineage scenario split into memory-SQL and file-reopen cases, and one async API contract regression test added. The previously dropped six-case theory was restored. No baseline scenario or assertion is reported removed or weakened.
6. **Moq scope:** Moq is applied to an existing service port (`IAssetStore`) only. SQL is not mocked; the fail-closed file-store guard and corruption decorator remain explicit hand-written fixtures.
7. **Cross-platform evidence:** the implementation run #46591169605 passed all four Windows/macOS Debug/Release jobs on `e0fa99a`. The subsequent docs-only HEAD `9785bdb` passed all four jobs in run #46592059111. Final run #46608479265 passed all four jobs on exact PR HEAD `d669800`: Infrastructure.Tests 350/350 in every configuration; solution totals 1,283 Debug and 1,279 Release. The four-case Desktop Debug/Release count difference is unchanged by this PR because Desktop.Tests sources were not modified.
8. **Measured CI improvement:** Windows Debug Infrastructure.Tests is recorded at 1m 29.912s versus 6m 47.423s baseline (−78%), meeting the CI target.

## 4. Documentation corrections applied during review

- Corrected MAP-EXTENT-01 PR #62 status: it is closed and unmerged; its implementation branch remains retained.
- Updated `plan.md` to show WP-TEST-ARCHITECTURE-01 review/verification status and the correct next integration/resumption sequence.
- Updated the audit report to distinguish the implementation timing run from the latest-head CI run and to record the accepted review disposition.

## 5. Verification limits

This review did not execute a local .NET test run. Test execution evidence is taken from the repository's recorded local measurements and the two GitHub Actions runs identified above. The latest previously validated documentation HEAD had four green checks. The P2-01 correction and its regression test triggered a fresh four-platform run on the current PR HEAD; integration remains gated on that run completing green.

## 6. Acceptance

The three-layer architecture, test fixture, test migration and evidence are accepted for integration after P2-01 was corrected. The final four-platform run confirms 350/350 Infrastructure.Tests in every configuration; solution totals are 1,283 Debug and 1,279 Release due to the unchanged Desktop.Tests configuration difference. The unmet local <20-second aspiration is recorded as a non-blocking follow-up because the remaining slow cases are genuine filesystem/locking integration tests and must retain their semantics.

**Final disposition: ACCEPTED AFTER CORRECTION — PR #63 may be integrated after the current-head four-platform checks remain green.**

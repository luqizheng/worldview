# WP-40-B1 I5 Independent Review 01

**Disposition: ACCEPTED**

| Field | Value |
|---|---|
| PR | [#82](https://github.com/luqizheng/worldview/pull/82) |
| Branch | \`feat/wp-40-b1-i5-publication-source-refresh\` |
| Base | \`be0383c37a55e0a9d2af1fb8b05de5a248b3fd37\` |
| Reviewed implementation HEAD | \`108417fd28328022795b3760f75b51746658a221\` |
| Exact-head CI | Windows run #1043 (\`46882502069\`) |
| Findings | No P0 / P1 / P2 |

## Review basis

- WP-40-B1 Taskbook R13 §§5.7, 8.3 and 9;
- DESIGN-SCENE r14 §§6.2.6–6.2.7 and the SCID/2 content identity contract;
- PRA-01 §§6.2, 7 and 8, including the final atomic publication gate;
- I2 immutable Application source snapshot / validated Asset boundary;
- I3 SceneSnapshot, SCID/2 and typed source identity contracts;
- the I4 content projection and assembler v3 implementation.

## Verified

1. **Synchronous source capture and activation**
   - The Desktop composition root uses \`ReadMapSceneProjectionSourceUseCase.Execute\` to capture the authoritative Map Initial State and Spatial Reference snapshot synchronously.
   - \`ContentScenePreparationPlan\` computes SCID/2 from the exact request context and both typed source identities.
   - The coordinator activates that identity only if the request is still current, then checks it again before starting asynchronous preparation.
   - The real Asset preparation delegate yields only after activation and checks cancellation before its first Asset read. A mutation that invalidates during synchronous capture cannot proceed into Asset preparation.

2. **Envelope and identity validation before assembly**
   - Background and content results must both be present, completed, stamped with the exact producing request ContextFingerprint, and carry their supported schema/subsystem identifiers.
   - A completed content payload must match the synchronously activated SCID/2, Map Initial State identity and Spatial Reference identity.
   - The coordinator confirms that the desired identity is still current immediately before assembly.

3. **Atomic final publication**
   - Freshness validation, content assembly and the final publisher call run under the existing per-viewport coordinator gate, with no asynchronous yield between them.
   - \`SceneSnapshotPublisher.TryPublish\` independently checks request sequence, ContextFingerprint, SCID/2 and both typed source identities before atomically replacing the published snapshot.
   - Snapshot version monotonicity and the existing semantic-context clear/replace behavior remain intact.

4. **Source mutation barrier and last-known-good**
   - The Desktop host invalidates and cancels the active request before invoking a source mutation.
   - Requests attempted during the mutation are deferred as superseded; no candidate can publish behind the mutation barrier.
   - The last-known-good complete snapshot remains visible during same-semantic source changes.
   - On success, the host re-reads the authoritative source and refreshes using the latest workspace semantic context. On failure, it attempts the same authoritative re-read/refresh before propagating the original command error.
   - Project closing, pre-cancelled commands, duplicate mutation attempts and viewport closure are rejected before the source command begins.

5. **Context and viewport semantics**
   - Map Initial State revision changes and Spatial Reference definition changes produce new SCID/2 even when ContextFingerprint is unchanged.
   - Branch changes produce a new semantic context and content identity.
   - Viewport-generation-only resize does not issue a content refresh; viewport generation remains outside SCID/2.
   - Empty content is assembled and published as SCID/2. The separate source-free blank-only SCID/1 path remains available.

6. **Architecture and scope**
   - The content source read remains in Application; the Desktop composition root supplies the source/Asset adapters; Presentation consumes immutable DTOs and does not gain database access.
   - The mutation barrier extends the existing per-viewport coordinator/publisher. No event bus, polling, worker pool, distributed lock, generalized concurrency service, database/schema/migration change, new project/assembly or I6 renderer work was introduced.
   - The current Desktop UI contains no call sites for \`AuthorFirstSliceGeometryUseCase\` or \`DeclareMapExtentUseCase\`; those Application use cases are not presently exposed as Desktop commands. The new ViewModel host entry point is the required route for future call sites, and no existing Desktop command bypasses it.

## Regression coverage

The added tests cover:

- SCID/2 empty-content publication and activation before asynchronous preparation;
- same-ContextFingerprint Map Initial State revision change and Spatial Reference definition change;
- semantic Branch switch;
- mutation invalidation during synchronous source capture preventing Asset preparation;
- stale SCID/2 / typed-source identity rejection at the publisher;
- superseded in-flight candidate and last-known-good retention;
- Desktop source-mutation success refresh and failure recovery;
- viewport resize advancing generation without requesting content refresh.

## Exact-head CI

Workflow run #1043 (\`46882502069\`) on reviewed implementation HEAD \`108417fd28328022795b3760f75b51746658a221\`:

| Configuration | Restore | Build | Test |
|---|---|---|---|
| Windows Debug | PASS | PASS | PASS — 1,617 / 1,617 |
| Windows Release | PASS | PASS | PASS — 1,613 / 1,613 |

macOS CI remains temporarily disabled by explicit product-owner decision. macOS remains a supported target platform; this review does not claim macOS validation.

## Findings and disposition

No P0, P1 or P2 findings remain in the reviewed I5 scope.

**I5 implementation, regression tests, independent technical review and active Windows CI gates are ACCEPTED. PR #82 remains unmerged pending explicit product-owner merge authorization. I6 must not start until I5 is integrated into master.**

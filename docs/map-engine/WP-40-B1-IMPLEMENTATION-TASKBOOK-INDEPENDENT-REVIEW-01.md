# WP-40-B1 R13 Implementation Taskbook — Independent Review 01

- Date: 2026-12-02
- Reviewed artifact: `docs/map-engine/WP-40-B1-IMPLEMENTATION-TASKBOOK-R13.md`
- Source audit: `docs/map-engine/WP-40-B1-SOURCE-REAUDIT-R13.md`
- Source baseline: master `5a6f26e80068a46a983b495955763719fa695700`
- Design baseline: DESIGN-SCENE r13 identity amendment accepted by independent contract review 01
- Disposition: **ACCEPTED AS IMPLEMENTATION TASKBOOK — IMPLEMENTATION BLOCKED**

This review accepts the source-backed implementation plan and its boundaries. It does not authorize implementation.

---

## 1. Review scope

Reviewed:

- source authority and immutable identity ownership;
- Map Initial State / active Spatial Reference composition;
- Object Type pin validation and mutable definition exclusions;
- Asset byte verification and read-only validation requirements;
- Map Extent and default framing inputs;
- SCID/2 and ContextFingerprint schema-1 preservation;
- SceneItem model, item fingerprints, bounds and diagnostics;
- content assembler v3 / result schema 2 and background result schema v1;
- SceneContentIdentity publication gate and source-mutation invalidation;
- Desktop request orchestration and real renderer scope;
- STYLE-01 product decision gate;
- tests, platform gates and non-goals.

## 2. Review findings

No P0, P1 or P2 finding remains.

The taskbook correctly closes the key source gaps:

1. Application source read composes Map Initial State and active Spatial Reference identities and validates Project/Map binding.
2. ObjectRecord's pinned ObjectTypeSemanticsId/ObjectTypeSchemaVersion are checked through ObjectRules.ValidateKnownPin before registry semantics are used.
3. Current mutable ObjectDefinitionRecord payload and ObjectTypeRecord.DisplayName are excluded from projection inputs.
4. Actual Asset bytes are rehashed and envelope/profile/manifest checked through a read-only path; side-effecting verification use cases are not called by scene reads.
5. A typed exact-decimal geometry payload is required before binary64 conversion and SceneItem construction.
6. Declared Map Extent is carried from the active revision snapshot, checked against the active Spatial Reference, and used for default framing before RenderBounds/neutral default.
7. Source identity is activated synchronously before asynchronous Asset loading; a per-Map source-mutation invalidation entry point prevents old candidates from publishing across an async source mutation.
8. The final publication gate compares SceneContentIdentity in addition to request sequence and ContextFingerprint, preserving last-known-good snapshots.
9. The content background subsystem result and content result share the same context-version-3 ContextFingerprint; their result schemas remain v1 and v2 respectively.
10. Real SceneItems and renderer work are included; the Desktop demo fixture remains outside Presentation.
11. STYLE-01 is explicitly blocked on product-owner approval rather than silently guessed.
12. No persistence schema, migration, new project, distributed concurrency or unrelated subsystem is introduced.

## 3. Required implementation gates

The taskbook's G1/G2/G3 gates are mandatory:

- G1: taskbook independently accepted (this review).
- G2: product owner approves exact V1 POI/River/Landmass style values or authorizes a separate style-contract amendment.
- G3: explicit product-owner authorization to begin implementation.

The implementation sequence I1–I7 must remain serial. Windows Debug and Release are mandatory CI gates; macOS results are informational/non-blocking.

## 4. Acceptance boundary

**ACCEPTED — WP-40-B1 R13 implementation taskbook.**

The taskbook is accepted as the source-backed implementation plan. Production implementation remains BLOCKED until STYLE-01 is resolved and the product owner explicitly authorizes implementation.

No production code, tests, project files, database, migrations, scripts or CI were changed or run during this review.

# Port handoff / status ledger

**Read this first when continuing the port.** This file records what exists, what is verified, known hazards, and the exact next action. The phase/design sequence is in [`PORT_PLAN.md`](PORT_PLAN.md); this ledger records execution state.

Last updated: 2026-12-11 (UTC)
Current branch: `arena/fb7f80ea-speccode`
Overall status: **IN PROGRESS — bootstrap only; no product-parity phase is complete.**

## Current handoff: do this next

Current work is still Phase 1. Utility work and the first schema slice have been authored, but neither has passed a .NET build/test. Do not move to AI providers, full API routes, or UI.

1. First get a .NET 11 SDK build/test run on Windows and Linux. Fix compilation and behavioral mismatches; do not call any newly added C# verified until this happens.
2. Utility sources read: `packages/util/src/path.ts`, `fs-util.ts`, `hash.ts`, `retry.ts`; tests: `path.test.ts`, `retry.test.ts`; fixture: `test/fixtures/machine-paths.json`. C# is in `port/src/SpecCode.Util/`. Remaining parity gaps: full npm glob semantics, comprehensive MIME map, exact filesystem error semantics, and fixture/test execution.
3. Schema sources started: `packages/schema/src/{identifier,event,llm,config}.ts`. C# subset is in `port/src/SpecCode.Schema/{Identifiers,Events,LLM,Configuration}/`. It is only a beginning: identifier differential behavior, Event Schema codec/metadata/location, and most Config fields/validators remain.
4. Test harness `port/tests/SpecCode.Util.Tests/` now references Util and Schema and includes utility plus schema assertions; it has not run.
5. After build/test is green, finish schema contract parity (continue `PORT_PLAN.md` with config modules), and update this ledger with exact evidence. The port is not ready for later phases.

Do not port utilities as a blind one-to-one translation. Specifically, filesystem path policy must handle symlink/reparse-point escapes; a lexical prefix check alone is insufficient for tool execution.

Do not port utilities as a blind one-to-one translation. Specifically, filesystem path policy must handle symlink/reparse-point escapes; a lexical prefix check alone is insufficient for tool execution.

## Repository and source preservation

- Original TypeScript repository remains at the root and is unchanged by the port work.
- `.reference-temp/` is a local snapshot copy of the source tree and is ignored by Git; it is for comparison, not the canonical source. Canonical upstream paths are `packages/...` in the repository.
- The new implementation is under `port/`.
- No Electron/webview/browser UI is being wrapped. The current HTTP server is an API backend only and is intended to bind loopback.

## Implemented files (bootstrap; not yet parity-complete)

| C# file | Current behavior | Confidence / missing work |
|---|---|---|
| `port/Directory.Build.props` | Sets net11.0, nullable, implicit usings, preview language, warnings as errors | Not built; verify SDK availability and remove preview if unnecessary |
| `port/SpecCode.sln` | Lists 25 project shells | Not built; graph needs compile validation |
| `port/src/SpecCode.Core/Models.cs` | Basic conversation/message/agent/provider/tool records | Only initial shapes; compare with schema and session implementation |
| `port/src/SpecCode.Core/RuntimeContracts.cs` | Provider/tool/store interfaces and model event/request types | Tool event/result protocol is incomplete |
| `port/src/SpecCode.Core/RuntimeOptions.cs` | JSON file config + selected environment overrides and URL validation | Missing full source config merge/discovery/schema/secret rules |
| `port/src/SpecCode.Core/JsonConversationStore.cs` | Per-process serialized JSON writes via temp file + move | Prototype only; no DB/migrations, cross-process locking, retention, tests |
| `port/src/SpecCode.Core/AgentRuntime.cs` | Bounded model/tool rounds | Not production-correct: tool-call/result protocol lacks call IDs/assistant tool-call messages; errors and completion semantics need parity work and tests |
| `port/src/SpecCode.Core/ToolPermissions.cs` | Allow-list-or-ask policy and lexical path resolver | Policy is only a stub; path helper explicitly does not defend against symlink/reparse-point escapes |
| `port/src/SpecCode.Protocol/ProtocolTypes.cs` | Minimal envelope and health DTO | Not API-compatible; no generated contract or golden tests |
| `port/src/SpecCode.Server/LocalApiServer.cs` | Loopback health and minimal session endpoints | Unauthenticated local API; never expose beyond loopback. Not source route parity |
| `port/src/SpecCode.Cli/Program.cs` | help/version/config/new/sessions/show/serve | Not interactive chat, no provider, error handling not comprehensive |
| `port/src/SpecCode.Schema/Identifiers/Identifier.cs` | Timestamp-prefixed 26-character ascending/descending identifiers | Algorithm translated; no upstream differential vectors/concurrency evidence, uncompiled |
| `port/src/SpecCode.Schema/LLM/FinishReason.cs` | Six source finish-reason string values with JSON converter | Minimal schema slice, uncompiled |
| `port/src/SpecCode.Schema/Events/EventContracts.cs` | Typed event definitions/payloads, durable envelope checks, latest/durable registries | No Effect Schema metadata/codec support or Location.Ref validation; uncompiled |
| `port/src/SpecCode.Schema/Configuration/ConfigContracts.cs` | Common config DTO subset and basic validation/parser | Many config fields and all `config/*.ts` modules remain; uncompiled |
| `port/src/*/*.csproj` | Project shells/dependency references | Most projects empty. Root namespaces are now aligned to `SpecCode.<Project>`; utility/schema checks exist but have not run |
| `port/src/SpecCode.Util/Paths/WorkspacePath.cs` | Port of common path, machine path, file encoding, and line suffix helpers from `packages/util/src/path.ts` | Hand-authored tests cover representative cases only; shared machine-path fixture parity, all path tests, and Windows validation remain |
| `port/src/SpecCode.Util/Security/Hashing.cs` | SHA-1 compatibility `Fast` and SHA-256 helpers | Known-vector tests authored; not run |
| `port/src/SpecCode.Util/Net/RetryPolicy.cs` | Async retry attempts/backoff/transient cause matching | No real fetch/network failure parity test yet; tests authored only |
| `port/src/SpecCode.Util/IO/FileSystem.cs` | Safe existence/read, JSON, writes, ensure directory, find-up/glob-up, MIME subset, path containment and component-wise reparse/symlink resolution | Partial port. MIME map and platform error semantics are incomplete; symlink/reparse behavior authored but not run on either OS |
| `port/src/SpecCode.Util/IO/Glob.cs` | Dependency-free `*`, `?`, `**` scan/match subset | Does not match npm glob/minimatch fully (brace/extglob, exact dot/ignore semantics, symlink edge cases); feature must not be treated as source parity |
| `port/tests/SpecCode.Util.Tests/Fixtures/machine-paths.json` | Verbatim copy of upstream shared machine-path fixture; tests accept/reject cases and URL query values | Authored, not executed; keep synchronized with upstream fixture |

| `port/tests/SpecCode.Util.Tests/Program.cs` | Package-free executable assertions for paths/hash/retry/filesystem | Not executed because `dotnet` is unavailable; not a substitute for comprehensive unit tests |
| `port/PORT_PLAN.md` | Phase order, source-file sequence, namespace map and finish gates | Living plan; update if scope/order changes |
| `port/README.md` | Build instructions and honest incomplete status | Build command has not been validated in this environment |

The only checks performed so far: `git diff --check` passes. There is no successful .NET build or test result yet. `dotnet` was not installed when checked; check again before claiming otherwise.

## Project scaffold inventory

| Project | Current state |
|---|---|
| `SpecCode.Core` | Initial contracts/config/store/security; prototype only |
| `SpecCode.Protocol` | Minimal DTO only |
| `SpecCode.Server` | Minimal loopback API only |
| `SpecCode.Cli` | Basic local/session commands only |
| `SpecCode.Util` | Partial path/hash/retry/filesystem helpers plus unrun test harness |
| `SpecCode.Schema` | Initial identifier, finish-reason, event, and configuration DTO/validation slices; unrun tests |
| `SpecCode.AI`, `Client`, `CodeMode`, `Desktop`, `HttpApiCodegen`, `HttpRecorder`, `Lab`, `Locale`, `Merman`, `NavMenus`, `Patchmark`, `Plugin`, `PluginBrowser`, `SDK`, `SessionUI`, `Simulation`, `Terminal`, `Theme`, `UI` | Project shell, no feature implementation |

## Blockers and decisions

- **Build blocker:** .NET SDK absent in the coding environment on last check. Need CI or a developer environment with .NET 11 preview/SDK to compile and test. Keep all work clearly labeled unverified until then.
- **Target feasibility:** confirm .NET 11 SDK/target availability for the actual build agents before relying on preview-only APIs. If target must remain .NET 11, wait for the compatible SDK; do not silently retarget.
- **Namespace cleanup:** project RootNamespace values and existing namespaces have now been normalized to `SpecCode.*`; this mechanical change is uncompiled and must be verified.
- **Persistence:** choose SQLite package/provider and migration strategy in Phase 2; the JSON store is not the final architecture.
- **Native desktop:** no choice of framework yet. Decide only after user/platform targets are confirmed; never substitute Electron or webview.
- **Feature parity:** repository has many packages and services. “Ported” requires a per-source-file parity ledger plus API/behavior tests, not just empty project folders.

## Definition of done for each source file

A file is not `DONE` until all of the following are checked:

- [ ] Source exports and runtime behavior inventoried, with source path and upstream tests recorded.
- [ ] C# implementation in the planned project/namespace; dependencies follow the project graph.
- [ ] Unit tests cover normal, edge, error, cancellation, and relevant platform behavior.
- [ ] Compatibility/golden tests cover wire/storage formats where applicable.
- [ ] .NET 11 build/test passes on supported Windows and Linux targets (or documented platform exception).
- [ ] Security and secret-handling review completed when applicable.
- [ ] Status row below updated; known differences documented.

## Work ledger

| Phase / batch | State | Evidence / notes |
|---|---|---|
| Phase 0 — solution/bootstrap | PARTIAL | Solution and shells exist; no build verification. |
| Phase 1 — utility/schema/config/security | IN PROGRESS — utility partial; schema slice started | Utility/path work and schema ID/event/LLM/config subsets authored; no .NET build/test. Full parity and validation outstanding. RuntimeOptions/ToolPermissions remain placeholders, not source parity. |
| Phase 2 — persistence/domain | NOT STARTED | JSON store prototype only; no SQLite/migrations. |
| Phase 3 — protocol/server/client | NOT STARTED | Minimal health/session API only; no compatibility suite. |
| Phase 4 — AI/providers | NOT STARTED | Empty project. |
| Phase 5 — tools/MCP/plugins | NOT STARTED | Empty/placeholder projects; no safe execution runtime. |
| Phase 6 — native CLI/terminal | NOT STARTED | CLI bootstrap only; no interactive flow/TUI. |
| Phase 7 — SDK/locales/ancillary | NOT STARTED | Project shells only. |
| Phase 8 — native desktop | DEFERRED | No web wrapper permitted; platform/framework decision outstanding. |
| Phase 9 — release parity | NOT STARTED | Requires all prior feature gates. |

## Update log

Add a newest-first entry after each substantive port batch:

```text
YYYY-MM-DD — Phase N / batch name
Changed: source files → C# files
Tests: exact commands and pass/fail (include OS + SDK version)
Parity: complete/partial/deferred, with specific differences
Risks/blockers:
Next: one concrete batch from PORT_PLAN.md
```

### 2026-12-11 — Phase 1, schema slice started

Changed: standardized C# namespaces/root namespaces to `SpecCode.*`; added `SpecCode.Schema.Identifiers.Identifier`, `LLM.FinishReason` JSON codec, event definitions/durable envelope/registry helpers, and common config DTO/parser/validation in `port/src/SpecCode.Schema/`; added schema assertions to the existing harness and referenced Schema from it.
Tests: schema checks authored for ID shape, finish reason roundtrip, event versions, and config parsing/validation. Not run; .NET SDK unavailable. `git diff --check` passes.
Parity: incomplete. These are behavior-focused beginnings, not full Effect Schema encodings, generated docs, Location references, or the complete Config model.
Risks/blockers: solution remains entirely uncompiled; review API availability and C# overload/type inference when SDK becomes available.
Next: compile/test all port projects, repair findings, then expand exact schema contracts and config modules from `PORT_PLAN.md`.

### 2026-12-11 — Phase 1, utility batch A continued

Changed: expanded `Glob.cs` with simple brace alternatives; extended `FileSystem.cs` with access-denied detection, Unix mode support for writes, and existing-component traversal when resolving symlinks/reparse points; added path encoding/line-suffix/UNC checks, retry non-transient/cancellation checks and brace-glob checks; copied upstream `machine-paths.json` and added fixture-driven accepted/rejected parse and URL tests plus a best-effort intermediate-symlink test.
Tests: `git diff --check` passes. `dotnet` remains unavailable, so build and test harness were not run.
Parity: still partial. Glob supports only `*`, `?`, `**` and simple `{a,b}` alternatives; MIME map and filesystem error semantics are incomplete; fixture tests and symlink behavior are unverified. No utility is marked done.
Risks/blockers: all C# remains uncompiled. Check compiler/API compatibility and test failures before treating this work as usable.
Next: obtain .NET 11 SDK build/test validation, fix issues, and compare remaining `fs-util.ts` exports/call sites before schema work.

### 2026-12-11 — Phase 1, utility batch A started

Changed: `packages/util/src/{path,fs-util,hash,retry}.ts` → `port/src/SpecCode.Util/{Paths/WorkspacePath.cs,IO/FileSystem.cs,Security/Hashing.cs,Net/RetryPolicy.cs}`; added `port/tests/SpecCode.Util.Tests/Program.cs` and added the test harness to `SpecCode.sln`.
Tests: authored checks for representative path normalization/machine paths/line suffixes, SHA vectors, retry, and basic filesystem behavior. `dotnet` is not installed (`command -v dotnet` returned no path), so neither build nor test execution was possible. `git diff --check` passes.
Parity: partial, no module is complete.
Risks/blockers: .NET SDK absent; all C# changes uncompiled. Filesystem and Windows-specific behavior especially need verification.
Next: obtain .NET 11 SDK validation, then continue utility parity before schema files.

### 2026-12-11 — handoff ledger established

Created this execution/status guide after scaffolding the solution. No source module is declared port-complete. `git diff --check` passes; .NET build/tests remain unverified because the SDK was unavailable.

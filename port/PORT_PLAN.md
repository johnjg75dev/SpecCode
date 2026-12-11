# SpecCode C#/.NET port plan

Execution state and the exact next task live in [`PORT_STATUS.md`](PORT_STATUS.md); update that ledger after each batch.

This plan is the source of truth for port order. Original TypeScript paths refer to the preserved source at `packages/`; the C# destination is under `port/src/`. Port behavior and public contracts, not syntax, and do not mechanically translate Effect/TypeScript abstractions. Add parity tests at every boundary before advancing a phase. `net11.0` is the target; C# is compiled by the .NET SDK/Roslyn. MSVC is relevant only if a native C/C++ dependency is introduced.

## Rules and completion gates

- Preserve the existing repository under `.reference-temp/` for read-only comparison; do not move/delete baseline sources during porting.
- No Electron, webview, embedded browser UI, or web frontend packaged into an executable. `SpecCode.Server` is a backend HTTP API only. Desktop, if ported, must be native .NET UI and is deferred until core parity.
- Use `SpecCode.Core` for domain/application contracts; `SpecCode.Protocol` for wire contracts; `SpecCode.Server` for HTTP adapters; `SpecCode.Client` for API access; `SpecCode.Cli`/`SpecCode.Terminal` for native interaction. Avoid project cycles.
- No provider secrets in logs/config output. Default server binding stays loopback; public binding requires an explicit, separately reviewed auth design.
- Each phase exits only when `dotnet build port/SpecCode.sln -c Release`, unit tests, and relevant compatibility tests pass on Windows and Linux. The SDK is not currently available in this environment, so the present bootstrap is unverified.
- Maintain a parity ledger: source path, C# path, test path, differences/known limitations, and status.

## Phase 0 — solution and executable baseline (partly scaffolded)

Order:
1. `Directory.Build.props` → target framework, nullable, analyzers, deterministic build settings.
2. `SpecCode.sln` and project graph → projects listed below; enforce the dependency direction.
3. `SpecCode.Core/Models.cs` → initial conversation/agent/provider/tool domain records.
4. `SpecCode.Core/RuntimeContracts.cs` → provider, tool and conversation-store contracts.
5. `SpecCode.Cli/Program.cs` → `help`, `version`; later `config`, `new`, `sessions`, `show`, `serve`.
6. Add test projects and CI matrix before feature work.

**Currently present:** 25 project shells, basic CLI, core contracts, runtime options, path/tool permission primitives, conversation file store, minimal protocol types, and loopback session API. These are scaffolding and not established as parity-complete.

## Phase 1 — reusable primitives, schema, config, and security

1. `packages/util/src/` → `SpecCode.Util`: `path.ts` → `Paths/WorkspacePath.cs`; `fs-util.ts` → `IO/FileSystem.cs`; `hash.ts` → `Security/Hashing.cs`; `retry.ts` → `Net/RetryPolicy.cs`; `duration.ts` → `Time/Duration.cs`; `process.ts`, `cross-spawn-spawner.ts` → `Processes/ProcessRunner.cs`. Port tested algorithms only; leave Bun/Node/Workerd adapters behind .NET abstractions.
2. `packages/schema/src/identifier.ts`, `event.ts`, `llm.ts`, `agent.ts`, `config.ts`, `config/*.ts`, then remaining schema files → `SpecCode.Schema` contracts and validators. Pin serialization names and enum values with golden JSON tests.
3. `packages/core/src/config.ts` and `config/{discovery,normalize,variable,markdown,integration,watch}.ts` → `SpecCode.Core.Configuration` (`RuntimeOptions`, loader, merge precedence, config discovery, validation, secret redaction). The initial `RuntimeOptions.cs` is a starting point only; align key semantics against source.
4. `packages/core/src/permission.ts`, `permission/{policy,saved,sql}.ts`, `managed-policy.ts`, `file-access.ts`, `filesystem/protected.ts` → `SpecCode.Core.Security` permission evaluator, saved decisions, path policy and denial reasons. Replace lexical path checks with symlink/reparse-point-safe filesystem operations before enabling tools.
5. Tests: config precedence/environment override, invalid input, schema round trips, deny-by-default permissions, path traversal/symlink attacks, secret redaction.

## Phase 2 — persistence and core domain (first complete product slice)

1. `packages/core/src/database/{database,path,errors,storage-failure,batch}.ts`, `database/schema.sql.ts`, `database/migration.ts`, `database/migration.gen.ts` → `SpecCode.Core.Persistence` with SQLite migrations and transaction semantics. Select a supported .NET SQLite provider and record portability constraints.
2. `packages/core/src/project.ts`, `project/{schema,sql,icon}.ts`, `location.ts`, `location-{lifecycle,activity,services,service-map}.ts`, `instance.ts` → workspace/project/location domain and repositories.
3. `packages/core/src/session.ts`, `session/{schema,message,event,store,history,projector,run-coordinator,context,prompt}.ts`, `agent.ts`, `command.ts`, `artifact.ts`, `event/sql.ts`, `bus.ts` → session/message/event aggregates and typed event bus. Message and part shapes are defined in the nested session modules, not top-level `message.ts`/`part.ts` files.
4. `account.ts`, `identity.ts`, `credential.ts`, `env-secret.ts`, `kv.ts`, `blob-store.ts` and their `sql.ts` siblings → repositories, credential encryption abstraction, secret redaction, blob metadata/storage.
5. Replace `JsonConversationStore` as the default with SQLite-backed store after migration and crash-recovery parity; retain JSON only for import/export/test fixtures.
6. Tests: migration from supported legacy DB versions, transaction rollback, concurrent writes, event ordering/idempotency, backup/restore, credential non-disclosure.

## Phase 3 — protocol contract, server/client core

1. `packages/protocol/src/errors.ts`, `api.ts`, `client.ts`, middleware, then `groups/{session,message,agent,config,model,provider,permission,project,event,fs}.ts` → `SpecCode.Protocol` DTOs, validators, error envelope, versioning rules. Then port remaining groups in dependency order: auth/identity, credential, location/workspace, tools/PTY, integrations/MCP, artifacts/jobs, then ancillary endpoints.
2. `packages/server/src/{options,auth,cors,content-headers,request-site,request-tracing,server-info}.ts`, `middleware/*.ts`, `api.ts`, `routes.ts`, `handlers.ts` → `SpecCode.Server` middleware and route registration. Preserve route/method/status/body behavior from protocol tests.
3. Port handlers in the following order: `handlers/{session,message,agent,model,provider,config,permission,project,fs,event}.ts`; then `credential,env-secret,artifact,blob,command,form,location`; then `pty,persistent-pty,worktree,vcs,shell`; then `mcp,integration,plugin,job,automation,machine`; then media, voice, websearch, debug, migration, push, reference, usage, and remaining files.
4. `packages/client/src/{contract,service,rpc-runtime,shared-events}.ts`, then `effect/{api,client,rpc}.ts` → `SpecCode.Client` typed HTTP client, streaming/events, cancellation, reconnect and retry policy. Avoid two independent APIs: choose one canonical C# async model.
5. Replace the current `LocalApiServer` toy endpoints with this full contract only after parity tests exist. No UI routes.
6. Tests: OpenAPI/schema snapshots, API golden fixtures, auth/permission matrix, malformed requests, streaming disconnect/reconnect, compatibility tests against reference server.

## Phase 4 — AI runtime and providers

1. `packages/ai/src/{model,provider,providers,provider-error,cache-policy,cost,auth-source,fetch-middleware}.ts` → `SpecCode.AI` abstractions, request/response normalization, errors, cost/context metadata, redacted diagnostics.
2. `generation.ts`, `loop.ts`, `async-tools.ts`, `decision.ts`, `embedding.ts`, `image.ts`, `media*.ts` → generation/stream, tool handoff, decisions and multimodal APIs. Port text streaming first; keep media features behind capabilities.
3. Port provider protocols in this sequence: OpenAI-compatible/OpenAI Responses and Chat; Anthropic Messages; Google Gemini; OpenRouter; then Azure, Bedrock, Vertex, Mistral, Groq, xAI, DeepSeek, Cohere, Cloudflare; then remaining files in `packages/ai/src/providers/` and `protocols/` as listed by provider parity tests.
4. Provider catalog/model metadata: `packages/core/src/model.ts`, `model-resolver.ts`, `model-retry.ts`, `github-copilot/models.ts`, `models-dev/{v1,bundled}.ts`, `provider.ts` → model selection, fallback and retries.
5. Tests: recorded protocol fixtures, SSE chunk boundaries, tool-call streaming, cancellation, usage/cost accounting, retries, auth sources, redaction. Each provider is opt-in until its contract suite passes.

## Phase 5 — tools, runtime execution, MCP, plugin system

1. `packages/core/src/{filesystem,environment,pty}.ts` and their subtrees → bounded file search/read/write, diff, shell/process execution, environment abstraction, PTY protocol. Harden all path and command execution boundaries.
2. `packages/core/src/mcp/{client,connection,errors,event-stream,lifecycle,oauth,pool,resilience,socket-client,stdio,target}.ts` → MCP transport/process lifecycle and OAuth.
3. `packages/core/src/plugin.ts`, `plugin/{host,module,service,supervisor,provider,tool-input-repair,source-directory,skill,command,agent,hooks}.ts`; `packages/plugin/src/{host,options,permission,message}.ts` and plugin contracts → isolated plugin loading, lifecycle and permission mediation. Define a signed/trusted plugin model before arbitrary code execution.
4. `packages/core/src/codemode/*.ts` → only after isolation strategy is decided; preserve sandbox limits, cancellation and filesystem/network boundaries. Do not execute generated code in-process without a security review.
5. Tests: hostile plugin/tool inputs, process cleanup, MCP protocol conformance, permission prompts, resource limits, sandbox escapes.

## Phase 6 — native CLI and terminal experience

1. `packages/cli/src/{index,env,config/{config,schema,migrate},database-path}.ts` → CLI bootstrap, config migration and installation paths.
2. `packages/cli/src/run/{run,noninteractive,ui}.ts`, `services/{server-connection,service-config,service-registration,service-urls,standalone}.ts` → command lifecycle and local/remote server modes.
3. `packages/tui/src/{app,clipboard,audio,attention}.tsx/ts` and terminal primitives → `SpecCode.Terminal` using a native terminal UI library or direct console renderer; avoid HTML/DOM renderers.
4. Port command groups and dialogs as terminal commands/views in dependency order: session/model/provider/config/permission first, then filesystem/VCS/PTY, integrations/MCP/plugins, automation and ancillary tools.
5. Tests: CLI golden output, keyboard/input, resize, terminal restoration after cancellation/crash, accessibility/Unicode, Windows Terminal and Unix PTYs.

## Phase 7 — SDKs, localization, ancillary packages

1. `packages/sdk/src/{contracts,opencode,tool,logging}.ts` → public C# SDK and generated API client; API versioning and examples.
2. `packages/locale/src/index.ts` → resource-based localization; preserve all supported locales and pluralization.
3. `packages/http-recorder`, `httpapi-codegen`, `patchmark`, `merman`, `nav-menus`, `simulation`, `lab`, and remaining service packages → individually assess whether they are runtime product features, test tools, or build-time tools. Port runtime-critical items; replace TS-only generators with .NET build tooling where appropriate. Don't let test-only tooling block product parity.

## Phase 8 — desktop and deferred UI surfaces

The old desktop/app/UI code is web-based and will **not** be wrapped into an executable. Once the API and native CLI are stable, assess a native .NET desktop app (for example, WinUI/WPF on Windows with an explicit cross-platform strategy if required). Reimplement workflows from `packages/desktop/src/{main,shared}` and product behavior from `packages/app/src` as native views; do not port renderer HTML/CSS/React/Solid code as a hidden webview. `packages/gui-plugins`, `packages/ui`, and `packages/session-ui` need replacement extension/view contracts, not source-level translations.

## Phase 9 — release parity and migration

1. Feature inventory against all `packages/*` and `services/*`; classify product, development, release, and platform-specific code.
2. Differential tests against baseline for config, protocol, storage migrations, provider requests, tool behavior, command outputs and event streams.
3. Install/update, signing, packaging, crash recovery, telemetry/privacy, security review, docs and release automation.
4. Exit only when the agreed feature matrix is green on supported platforms and the port can replace the original without Electron or webview dependencies.

## Namespace map

| Project | Root namespace | Responsibility |
|---|---|---|
| `SpecCode.Core` | `SpecCode.Core.*` | Domain, application services, persistence, security |
| `SpecCode.Schema` | `SpecCode.Schema.*` | Wire/config schemas and validation |
| `SpecCode.Protocol` | `SpecCode.Protocol.*` | Stable HTTP/event DTO contracts |
| `SpecCode.AI` | `SpecCode.AI.*` | Provider-neutral AI and adapters |
| `SpecCode.Client` | `SpecCode.Client.*` | Typed client and streaming |
| `SpecCode.Server` | `SpecCode.Server.*` | Backend HTTP API only |
| `SpecCode.Plugin` | `SpecCode.Plugin.*` | Plugin contracts/host, guarded execution |
| `SpecCode.Cli` | `SpecCode.Cli` | Native command-line executable |
| `SpecCode.Terminal` | `SpecCode.Terminal.*` | Native terminal interface |
| `SpecCode.SDK` | `SpecCode.SDK.*` | Public consumer SDK |
| Other scaffold projects | matching `SpecCode.<Name>.*` | Deferred product/dev tooling according to Phases 7–8 |

## Immediate next files

Proceed with Phase 1 in this exact first batch: `packages/util/src/path.ts`, `fs-util.ts`, `hash.ts`, `retry.ts`; `packages/schema/src/identifier.ts`, `event.ts`, `llm.ts`, `config.ts`; then core `config.ts`, `config/discovery.ts`, `config/normalize.ts`, `config/variable.ts`, and `permission.ts`/`permission/policy.ts`. For every source file, first record exports and tests, add the C# equivalent and unit/golden tests, then mark its parity-ledger row complete. Do not expand provider/server/UI scope until this batch passes.

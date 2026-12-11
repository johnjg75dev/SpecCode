# SpecCode .NET port (in progress)

See [PORT_PLAN.md](PORT_PLAN.md) for the phased migration sequence, source-to-C# file order, namespace map, acceptance gates, and explicit non-Electron UI constraints. See [PORT_STATUS.md](PORT_STATUS.md) first when picking up work: it records implemented files, verification state, blockers, and the exact next task.

This is the start of a native C#/.NET implementation. The solution now lays out the major subsystems as separate projects (core, protocol, AI providers, client, server, CLI, terminal, plugins, SDK, and supporting modules). The dependency direction is intended to keep domain/runtime code independent of front ends. It deliberately contains no Electron, browser shell, embedded web UI, or webview. Build with the .NET 11 SDK:

```sh
dotnet build SpecCode.sln -c Release
dotnet run --project src/SpecCode.Cli -- --help
```

On Windows, Visual Studio/MSVC Build Tools may be installed alongside .NET, but C# itself is compiled by the .NET SDK's Roslyn compiler; MSVC is not a C# compiler. Native C/C++ dependencies, should the eventual port require them, can be built with MSVC.

## Port status

This repository is OpenCode, a large multi-package AI coding agent (CLI, server, protocol/client SDKs, providers, terminal UI, desktop GUI, plugins, and supporting services). The original source is preserved at the repository root, and a point-in-time reference copy is in `../.reference-temp/`. The project set is still an early scaffold. Implemented so far: core domain/runtime contracts, validated JSON/environment configuration, lexical workspace-path checking, conservative tool permission policy, a JSON-backed atomic conversation store, a bounded model/tool orchestration loop, minimal protocol DTOs, basic CLI commands (`config`, `new`, `sessions`, `show`, `help`, `version`), a loopback-only JSON API for health and session CRUD, partial utility ports for path/hash/retry/filesystem operations, and initial schema slices for identifiers, finish reasons, events, and common config documents. See `PORT_STATUS.md` for exact gaps; all tests are authored but have not been run. The API is a backend service only; it serves no HTML or browser UI. Provider integrations, interactive chat, API parity, tools, authorization, plugins, terminal UI, and most other modules remain unimplemented. It is **not** a complete or behavior-compatible port. Reaching full parity requires porting the subsystems and their tests incrementally; claiming a complete port at this stage would be misleading.

## Intended implementation order

1. Core domain, configuration, storage, and permission primitives.
2. Protocol contracts and compatibility tests against the original API.
3. Provider-neutral AI streaming and the provider adapters.
4. Server/API and persistence/migration behavior.
5. Native CLI/TUI, tools, plugins, SDKs, then native desktop shell and ancillary packages.

Each stage needs executable tests and parity checks before being considered complete.

The desktop application and browser-based GUI are intentionally out of scope for this native CLI bootstrap. Any future desktop interface should use native .NET UI technology rather than wrapping a web application.

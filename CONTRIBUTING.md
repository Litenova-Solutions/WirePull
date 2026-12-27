# Contributing to WirePull

Thank you for your interest in contributing to WirePull.

## Prerequisites

- `.NET 11` SDK matching [global.json](global.json)
- Linux Native AOT build tools (`clang`, `zlib1g-dev`, `libfreetype-dev`, `libfontconfig-dev`)

## Engineering Rules

Read [AGENTS.md](AGENTS.md) before making architectural changes. Key invariants enforced by the build and tests:

- Strict `WirePull.<Feature>.Abstractions` + `WirePull.<Feature>` split with a single public factory per implementation assembly and `internal sealed` collaborators.
- Zero `InternalsVisibleTo`; all tests verify public factories, abstractions, and real loopback HTTP/IPC boundaries.
- Zero reflection and zero runtime JSON serialization reflection (all JSON uses `[JsonSerializable]` source generation).
- Keep `WirePull.Transfers`, `WirePull.Catalog`, `WirePull.Bridge`, and `WirePull.Workbench` OS-agnostic.
- At most 10 `.cs` files per folder and one top-level type per file.
- Practical XML documentation comments on all `src/` types and members (`TreatWarningsAsErrors=true`, `CS1591`, and StyleCop analyzers are enforced).

## Local Verification

Run these checks before opening a pull request:

```bash
dotnet build WirePull.slnx -c Release
dotnet test tests/WirePull.Tests/WirePull.Tests.csproj -c Release --no-build
dotnet publish src/WirePull.Linux/WirePull.Linux.csproj -c Release -r linux-x64 -o artifacts/publish/linux-x64
./artifacts/publish/linux-x64/wirepull --dump-frame /tmp/wirepull-dark.ppm --theme dark --demo
./artifacts/publish/linux-x64/wirepull --dump-frame /tmp/wirepull-dialog.ppm --theme dark --demo --transfer-dialog
```

## Pull Request Process

1. Open an issue first for substantial features or architectural changes.
2. Keep pull requests focused on one change with tests covering new behavior or bug fixes.
3. Update [CHANGELOG.md](CHANGELOG.md) when adding user-visible changes.

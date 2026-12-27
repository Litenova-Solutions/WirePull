# WirePull Engineering Guide

WirePull targets `.NET 11` with `PublishAot=true`, `IsAotCompatible=true`, `EnableTrimAnalyzer=true`, and `TreatWarningsAsErrors=true`.

## Architectural Rules

- Every subsystem uses a strict `WirePull.<Feature>.Abstractions` + `WirePull.<Feature>` split. Implementation assemblies expose only a single public factory class; all internal collaborators are `internal sealed`.
- Zero `InternalsVisibleTo`. Tests verify behavior exclusively through public factories, abstractions, and real local loopback HTTP/IPC boundaries.
- Zero reflection and zero runtime JSON serialization reflection: all JSON serialization uses `[JsonSerializable]` source generation.
- Keep `WirePull.Transfers`, `WirePull.Catalog`, `WirePull.Bridge`, and `WirePull.Workbench` OS-agnostic so future Windows/macOS hosts reuse them unchanged alongside platform backends of `DirectPixels`.
- Keep folders clean (at most 10 `.cs` files per folder, one top-level type per file).
- Use practical XML documentation comments on all `src/` types and members (`CS1591` and StyleCop documentation rules are enforced as errors).

## Verification Commands

```bash
dotnet build WirePull.slnx -c Release
dotnet test tests/WirePull.Tests/WirePull.Tests.csproj -c Release --no-build
dotnet publish src/WirePull.Linux/WirePull.Linux.csproj -c Release -r linux-x64 -o artifacts/publish/linux-x64
```

Headless visual regression dump:

```bash
./artifacts/publish/linux-x64/wirepull --dump-frame /tmp/wirepull-dark.ppm --theme dark --demo
./artifacts/publish/linux-x64/wirepull --dump-frame /tmp/wirepull-light.ppm --theme light --demo
```

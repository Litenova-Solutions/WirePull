## Summary

Describe what changed and why.

## Verification

- [ ] `dotnet build WirePull.slnx -c Release`
- [ ] `dotnet test tests/WirePull.Tests/WirePull.Tests.csproj -c Release --no-build`
- [ ] `dotnet publish src/WirePull.Linux/WirePull.Linux.csproj -c Release -r linux-x64 -o artifacts/publish/linux-x64`
- [ ] Verified headless `--dump-frame` (Workbench and `--transfer-dialog`) when UI changed

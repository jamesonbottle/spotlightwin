# Decisions

## Stage 0

- **Versions (read from nuget.org and dotnet.microsoft.com, 2026-12-29):** .NET SDK 11.0.101,
  Windows App SDK 2.7.2, CsWin32 0.3.382, StreamJsonRpc 2.26.154, xunit.v3 4.0.4,
  BenchmarkDotNet 0.15.8 (latest stable).
- **Package age:** the 12-month update requirement was dropped by the owner on 2026-12-29.
- **Core tests:** exit code 8 (no tests) is ignored until Stage 1.
- **Stage 0 gate (CI, windows-2025, x64, commit 12e930a):** WinUI builds and AOT-publishes on
  .NET 11 with warnings as errors, so no .NET 10 fallback. arm64 is not yet published.

---
applyTo: "tests/**/*.cs,tests/**/*.html"
---

# Offline test and fixture guidance

- Keep tests deterministic and independent of Adult Empire availability and live HTTP.
- Store representative, sanitized HTML under `tests/AdultDVDEmpire.Tests/Fixtures/`.
- Cover both list and grid search markup, incomplete markup, match ranking, and safety boundaries with focused cases.
- Keep fixtures free of credentials, personal library paths, and unnecessary site content.
- When changing `manifest.json`, verify every `targetAbi` parses with `System.Version.TryParse`.
- Run `dotnet test tests/AdultDVDEmpire.Tests/AdultDVDEmpire.Tests.csproj` after test or parser changes.

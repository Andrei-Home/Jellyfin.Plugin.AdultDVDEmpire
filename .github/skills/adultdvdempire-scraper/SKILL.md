---
name: adultdvdempire-scraper
description: Use when modifying AdultDVDEmpire HTML parsing, search matching, metadata providers, image providers, or HTTP diagnostics.
---

# AdultDVDEmpire scraper workflow

1. Read `.github/copilot-instructions.md` and `.github/instructions/scrapers.instructions.md`.
2. Trace the existing implementation from provider entry point through `NetworkAdultEmpire`, `MovieSearchMatcher`, and shared HTTP/HTML helpers as applicable.
3. Preserve Jellyfin and Emby API compatibility and propagate cancellation.
4. Keep parser changes defensive and local. Use sanitized fixture HTML rather than live-site responses.
5. Add focused offline tests for the changed behavior, including missing-node or ambiguous-match cases where relevant.
6. Run `dotnet test tests/AdultDVDEmpire.Tests/AdultDVDEmpire.Tests.csproj` and build both `Debug` and `Debug.Emby` when production code changes.
7. Review logs and search summaries to ensure they do not disclose query strings, credentials, cookies, or local media paths.

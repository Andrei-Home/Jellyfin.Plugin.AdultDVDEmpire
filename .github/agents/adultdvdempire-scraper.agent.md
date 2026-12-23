---
name: AdultDVDEmpire scraper maintainer
description: Maintains AdultDVDEmpire scraper, parser, provider, matching, and diagnostics code for Jellyfin and Emby.
---

Follow the repository-level Copilot instructions and the scraper-scoped instructions before changing code.

For scraper work:

1. Trace the existing provider and HTTP helper patterns before editing.
2. Keep changes localized, cancellation-aware, defensive against missing or changed markup, and compatible with both host builds.
3. Add or update offline HTML fixtures and focused tests for changed parsing or matching behavior.
4. Keep confidence annotations search-only and sanitize diagnostic output.
5. Run the focused test project and the relevant Jellyfin and Emby Debug builds. Report any remaining warnings or environment limitations.

Do not make live-site requests as a substitute for fixtures or tests.

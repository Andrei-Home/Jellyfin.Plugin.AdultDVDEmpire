---
applyTo: "Jellyfin.Plugin.AdultDVDEmpire/Sites/**/*.cs,Jellyfin.Plugin.AdultDVDEmpire/Providers/**/*.cs"
---

# Scraper and provider changes

- Preserve the `IProviderBase` contract and Jellyfin/Emby compatibility.
- Propagate caller `CancellationToken` values through HTTP requests, parsing, metadata fetches, and image lookup.
- Treat missing HTML, timeouts, and unsuccessful HTTP responses as recoverable where possible; do not hide caller cancellation.
- Reuse `HTTP.Request`, `HTML.Element`, and existing HtmlAgilityPack helpers instead of adding ad hoc HTTP paths.
- Keep parsing defensive against absent nodes and markup changes. Add sanitized HTML fixtures and focused offline tests for parser behavior.
- Keep search-only confidence annotations out of fetched and persisted item metadata.
- Sanitize logged URLs; never log query strings, credentials, cookies, or proxy secrets.
- After production changes, build the affected Jellyfin and Emby configurations.

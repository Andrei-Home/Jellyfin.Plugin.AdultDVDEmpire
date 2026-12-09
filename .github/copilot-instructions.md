# Workspace Instructions: Jellyfin.Plugin.AdultDVDEmpire

This repository contains AdultDVDEmpire, a metadata provider plugin for Jellyfin and Emby that scrapes adult-video metadata from supported site and network endpoints.

## Project overview

- Solution: `AdultDVDEmpire.sln`
- Main project: `Jellyfin.Plugin.AdultDVDEmpire/AdultDVDEmpire.csproj`
- Root namespace: `AdultDVDEmpire`
- The plugin is primarily a scraper/metadata provider and should preserve compatibility with both Jellyfin and Emby APIs.

## Repository layout

- `Jellyfin.Plugin.AdultDVDEmpire/`
  - `Plugin.cs`: plugin entry point and registration
  - `Consts.cs`: shared constants and default values
  - `Configuration/`: plugin settings UI and configuration model
  - `Providers/`: metadata and image providers
  - `Sites/`: site/network scraper implementations
  - `Helpers/`: shared helpers and utility code
  - `ScheduledTasks/`: database cleanup/update tasks
  - `ExternalIds/`: external IDs for scenes and performers
  - `Extensions/`: shared C# extensions
- `data/`: bundled JSON metadata for actors, genres, and sites
- `patch_people.py`: maintenance script used when patching people metadata initialization across scrapers

## Build and target framework rules

Use the correct configuration for the intended platform:

- `Debug` and `Release` target `net10.0` for Jellyfin
- `Debug.Emby` and `Release.Emby` target `netstandard2.1` for Emby
- `__EMBY__` is the key compile switch for Emby-only compatibility code
- `Debug` builds enable analyzers; `Release` builds run ILRepack for dependency bundling

Common build commands:

```bash
dotnet build -c Debug
dotnet build -c Release
dotnet build -c Debug.Emby
dotnet build -c Release.Emby
```

## Coding guidelines

### Platform compatibility

- Keep code working for both Jellyfin and Emby builds unless explicitly guarded with `#if __EMBY__`.
- When surface APIs differ between SDKs, prefer compatibility shims and platform-specific branches instead of broad conditional refactoring.
- Do not introduce framework-specific references that break the other target.

### Scraper implementation

- Site/network implementations should follow the `IProviderBase` contract.
- Propagate `CancellationToken` through scraping, metadata fetches, and image lookups.
- Treat missing HTML, timeouts, and HTTP failures as recoverable scraper states. Return empty results when appropriate rather than crashing the caller.
- Prefer `HTTP.Request(...)`, `HTML.Element(...)`, or `HtmlAgilityPack` helpers already used in the project instead of ad hoc network code.
- Keep parsing logic defensive and resilient to site layout changes.

### Metadata initialization

- Maintain consistent `MetadataResult<BaseItem>` setup when creating results.
- Use this pattern when initializing people lists:

```csharp
var result = new MetadataResult<BaseItem> { Item = new Movie() };
var people = new List<PersonInfo>();
result.People = people;
```

- Do not leave `People` unset when a result expects performer metadata.

### Style and safety

- Keep naming consistent with the surrounding C# codebase.
- Use explicit access modifiers and avoid unnecessary `var` when the type is unclear.
- Prefer async/await and graceful error handling over exception-heavy control flow.
- Avoid introducing broad dependency changes without checking both Jellyfin and Emby targets.
- When changing scraper behavior, favor the smallest localized fix and validate with a targeted build for the affected configuration.

## Verification expectations

Before finishing a change, verify the relevant configuration still builds. For most C# updates, at minimum run the affected project build or the repo-level project build using the appropriate target framework.

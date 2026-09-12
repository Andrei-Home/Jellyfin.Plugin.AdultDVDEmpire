# Workspace Instructions: Jellyfin.Plugin.AdultDVDEmpire

This repository contains **AdultDVDEmpire**, a metadata provider plugin for **Jellyfin** and **Emby** that scrapes adult video metadata (titles, summaries, studios, release dates, performers, genres, poster/backdrop images) from various site/network endpoints.

---

## 1. Project Overview & Architecture

- **Solution File**: `AdultDVDEmpire.sln`
- **Main Project**: `Jellyfin.Plugin.AdultDVDEmpire/AdultDVDEmpire.csproj`
- **Core Namespace**: `AdultDVDEmpire`

### Project Structure
- `Jellyfin.Plugin.AdultDVDEmpire/`:
  - `Plugin.cs`: Entry point, plugin configuration, metadata definition, logger initialization.
  - `Consts.cs`: Static constants (URLs, defaults, DSNs).
  - `Configuration/`: `PluginConfiguration.cs` and embedded web UI (`configPage.html`).
  - `Providers/`:
    - `MovieProvider.cs`: Metadata provider for scenes/movies (`GetSearchResultsAsync`, `GetMetadataAsync`).
    - `MovieImageProvider.cs`: Poster/backdrop provider for movies/scenes.
    - `ActorProvider.cs` & `ActorImageProvider.cs`: Metadata and image providers for performers/actors.
  - `Sites/`: Web scrapers and network adapters.
    - `IProviderBase.cs`: Interface defining `Search`, `Update`, and `GetImages`.
    - Network scrapers (`Network1service.cs`, `NetworkAdultEmpire.cs`, `NetworkBang.cs`, `NetworkStrike3.cs`, etc.) and site scrapers (`SiteBangBros.cs`, `SiteClips4Sale.cs`, `SiteLegalPorno.cs`, etc.).
  - `Helpers/`:
    - `Actors.cs`, `Genres.cs`, `Helper.cs`, `Logger.cs`.
    - `Utils/`: Utility modules (`Analytics.cs`, `Base58.cs`, `Database.cs`, `GoogleSearch.cs`, `HTML.cs`, `HTTP.cs`, `ImageHelper.cs`, `LevenshteinDistance.cs`).
  - `ScheduledTasks/`: Jellyfin/Emby scheduled tasks (`UpdateDatabase.cs`, `CleanupActors.cs`, `CleanupGenres.cs`, `AddCollection.cs`, `CleanupServiceData.cs`).
  - `ExternalIds/`: External identifier definitions (`MovieID.cs`, `MovieURL.cs`, `ActorID.cs`, `ActorURL.cs`).
  - `Extensions/`: C# extension methods (`DictionaryExtension.cs`, `EnumerableExtension.cs`, `HtmlNodeExtension.cs`, `StringExtension.cs`).
- `data/`: Local database JSON files (`Actors.json`, `Genres.json`, `SiteList.json`) downloaded and managed by `Database.cs`.
- `patch_people.py`: Maintenance Python script used to patch or normalize `MetadataResult<BaseItem>` people collection initialization across scraper files.

---

## 2. Multi-Targeting & Build Configurations

The project supports dual compilation for **Jellyfin** (`net9.0`) and **Emby** (`netstandard2.1`).

| Configuration | Target Framework | Key Defines | Framework References |
| :--- | :--- | :--- | :--- |
| `Debug` | `net9.0` | `DEBUG` | `Jellyfin.Controller` |
| `Release` | `net9.0` | *(none)* | `Jellyfin.Controller` |
| `Debug.Emby` | `netstandard2.1` | `DEBUG;__EMBY__` | `MediaBrowser.Server.Core` |
| `Release.Emby` | `netstandard2.1` | `__EMBY__` | `MediaBrowser.Server.Core` |

### Assembly Merging (ILRepack)
Release builds (`Release` and `Release.Emby`) run **ILRepack** via `ILRepack.targets` after compilation to bundle external dependencies (`FlareSolverrSharp`, `HtmlAgilityPack`, `HttpClient.Caching`, `HttpToSocks5Proxy`, `Newtonsoft.Json`) directly into `AdultDVDEmpire.dll`.

---

## 3. Development & Coding Guidelines

### Dual-Platform Compatibility (`#if __EMBY__`)
- Use `#if __EMBY__` preprocessor checks whenever referencing Emby vs Jellyfin SDK differences (e.g. `IHttpClient` vs `IHttpClientFactory`, logging abstraction differences).
- Ensure new features or refactorings maintain compatibility with both target configurations.

### Scraper Development (`Sites/`)
- All site/network scrapers implement `IProviderBase`:
  ```csharp
  Task<List<RemoteSearchResult>> Search(int[] siteNum, string searchTitle, DateTime? searchDate, CancellationToken cancellationToken);
  Task<MetadataResult<BaseItem>> Update(int[] siteNum, string[] sceneID, CancellationToken cancellationToken);
  Task<IEnumerable<RemoteImageInfo>> GetImages(int[] siteNum, string[] sceneID, BaseItem item, CancellationToken cancellationToken);
  ```
- Use `HTTP.Request(...)` and `HTML.Element(...)` or `HtmlAgilityPack` methods for fetching and parsing web pages.
- Handle network timeouts, HTTP errors, and missing HTML elements gracefully without throwing unhandled exceptions.
- Pass and propagate `CancellationToken` throughout async methods.
- Always initialize people lists consistently:
  ```csharp
  var result = new MetadataResult<BaseItem> { Item = new Movie() };
  var people = new List<PersonInfo>();
  result.People = people;
  ```

### Code Style & Analyzers
- `StyleCop.Analyzers` and `Microsoft.CodeAnalysis.NetAnalyzers` are enabled in `Debug` builds.
- Use explicit visibility modifiers, consistent naming conventions, and XML comments where appropriate.
- Prefer async/await with `.ConfigureAwait(false)` for library/background execution.

---

## 4. Useful Terminal Commands

### Building
```bash
# Build Jellyfin version (Debug)
dotnet build -c Debug

# Build Jellyfin version (Release)
dotnet build -c Release

# Build Emby version (Debug)
dotnet build -c Debug.Emby

# Build Emby version (Release)
dotnet build -c Release.Emby
```

### Running Utility Scripts
```bash
# Run people initialization patch script across scrapers
python3 patch_people.py
```

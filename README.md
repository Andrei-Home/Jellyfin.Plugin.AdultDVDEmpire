# AdultDVDEmpire

AdultDVDEmpire is a metadata provider that helps fill Jellyfin/Emby with information for Adult Empire videos by pulling metadata from the original site.

[![GPL 2.0 License](https://img.shields.io/github/license/Andrei-Home/Jellyfin.Plugin.AdultDVDEmpire)](./LICENSE)
[![Current Release](https://img.shields.io/github/release/Andrei-Home/Jellyfin.Plugin.AdultDVDEmpire)](https://github.com/Andrei-Home/Jellyfin.Plugin.AdultDVDEmpire/releases/latest)
[![Build status](https://img.shields.io/github/actions/workflow/status/Andrei-Home/Jellyfin.Plugin.AdultDVDEmpire/release.yml?branch=main)](https://github.com/Andrei-Home/Jellyfin.Plugin.AdultDVDEmpire/releases/tag/nightly)

------------

## Install
- Repository (Jellyfin only):
  - Add this URL to your Jellyfin Plugin Repositories list:
    `https://raw.githubusercontent.com/Andrei-Home/Jellyfin.Plugin.AdultDVDEmpire/main/manifest.json`
- Manual:
  - Download archive from [Latest Release](https://github.com/Andrei-Home/Jellyfin.Plugin.AdultDVDEmpire/releases/latest)
  - Extract the contents into your server's `plugins/AdultDVDEmpire/` directory
  - Follow the [Jellyfin Plugin Documentation](https://jellyfin.org/docs/general/server/plugins/index.html)

## Features
- Scrapes any available Metadata, including:
  - Scene Title
  - Scene Summary
  - Studio
  - Release Date
  - Genres / Categories / Tags
  - PornStars
  - Movie Poster(s) / Background Art
- Ranked search alternatives with heuristic match confidence and matching signals
- Manual connection diagnostics with HTTP status and elapsed time
- Dry-run identification for library movies missing Adult Empire IDs, with a separate high-confidence apply task

## Building from Source

### Prerequisites
- [.NET 10.0 SDK](https://dotnet.microsoft.com/download) or newer
- Git

### Build Targets

The project supports two target platforms using build configurations:

| Platform | Configuration | Target Framework | Description |
|---|---|---|---|
| **Jellyfin** | `Debug` | `net10.0` | Development build with code analyzers enabled |
| **Jellyfin** | `Release` | `net10.0` | Production build bundled with ILRepack |
| **Emby** | `Debug.Emby` | `netstandard2.1` | Emby development build |
| **Emby** | `Release.Emby` | `netstandard2.1` | Emby production build bundled with ILRepack |

### Build Commands

```bash
# Build for Jellyfin (Debug)
dotnet build -c Debug

# Build for Jellyfin (Release - bundles dependencies)
dotnet build -c Release

# Build for Emby (Debug)
dotnet build -c Debug.Emby

# Build for Emby (Release - bundles dependencies)
dotnet build -c Release.Emby
```

Release outputs:
- **Jellyfin**: `Jellyfin.Plugin.AdultDVDEmpire/bin/Release/net10.0/`
- **Emby**: `Jellyfin.Plugin.AdultDVDEmpire/bin/Release.Emby/netstandard2.1/`

## Releasing and Packaging

### Automated GitHub Release
A GitHub Actions workflow is provided in `.github/workflows/release.yml`:
- **Official Release**: Push a version tag (e.g. `v1.1.2`) to trigger an automated release build, zip packaging, MD5 checksum computation, and publication to GitHub Releases.
  ```bash
  git tag v1.1.2
  git push origin v1.1.2
  ```
- **Development / Nightly**: Pushes to `main` or manual triggers via **Run workflow** (`workflow_dispatch`) in the Actions tab automatically publish to the `nightly` pre-release.

### Manual Packaging
To package release archives manually:

**Jellyfin**:
```bash
dotnet build -c Release
mkdir -p package-jellyfin
cp Jellyfin.Plugin.AdultDVDEmpire/bin/Release/net10.0/AdultDVDEmpire.dll package-jellyfin/Jellyfin.Plugin.AdultDVDEmpire.dll
cp Jellyfin.Plugin.AdultDVDEmpire/bin/Release/net10.0/AdultDVDEmpire.pdb package-jellyfin/Jellyfin.Plugin.AdultDVDEmpire.pdb
cp -r Jellyfin.Plugin.AdultDVDEmpire/bin/Release/net10.0/data package-jellyfin/
cd package-jellyfin && zip -r ../Jellyfin.Plugin.AdultDVDEmpire.zip . && cd ..
md5sum Jellyfin.Plugin.AdultDVDEmpire.zip
```

**Emby**:
```bash
dotnet build -c Release.Emby
mkdir -p package-emby
cp Jellyfin.Plugin.AdultDVDEmpire/bin/Release.Emby/netstandard2.1/AdultDVDEmpire.dll package-emby/Emby.Plugins.AdultDVDEmpire.dll
cp Jellyfin.Plugin.AdultDVDEmpire/bin/Release.Emby/netstandard2.1/AdultDVDEmpire.pdb package-emby/Emby.Plugins.AdultDVDEmpire.pdb
cp -r Jellyfin.Plugin.AdultDVDEmpire/bin/Release.Emby/netstandard2.1/data package-emby/
cd package-emby && zip -r ../Emby.Plugins.AdultDVDEmpire.zip . && cd ..
md5sum Emby.Plugins.AdultDVDEmpire.zip
```

### Updating `manifest.json` for Jellyfin
When publishing a new release, add an entry under `versions` in `manifest.json`:
- `version`: The plugin version (e.g. `1.1.2`).
- `changelog`: Brief summary of changes.
- `targetAbi`: Minimum compatible Jellyfin server version in `System.Version` format (e.g. `10.11.0.0`).
- `sourceUrl`: Direct download URL for `Jellyfin.Plugin.AdultDVDEmpire.zip` on the GitHub Release:
  `https://github.com/Andrei-Home/Jellyfin.Plugin.AdultDVDEmpire/releases/download/v<version>/Jellyfin.Plugin.AdultDVDEmpire.zip`
- `checksum`: The MD5 hash of `Jellyfin.Plugin.AdultDVDEmpire.zip`.
- `timestamp`: Release timestamp in `YYYY-MM-DD HH:mm:ss` format.

## File Naming

### Here are some Adult Empire naming structures we recommend:
- `Adult Empire` - `YYYY-MM-DD` - `Scene Name` `.[ext]`
- `Adult Empire` - `Scene Name` `.[ext]`
- `Adult Empire` - `YYYY-MM-DD` - `Actor(s)` `.[ext]`
- `Adult Empire` - `Actor(s)` `.[ext]`

Real world examples:
- `Adult Empire - 2024-01-31 - Scene Title.mp4`
- `Adult Empire - Scene Title.mp4`
- `Adult Empire - 2024-01-31 - Performer Name.mp4`
- `Adult Empire - Performer One Performer Two.mp4`

Scene ID and direct URL forms can be used for exact Adult Empire lookups. See the [manual searching document](./docs/manualsearch.md) for more information.

#### If you would prefer to integrate a Scene ID into your filenames:
- `Adult Empire` - `YYYY-MM-DD` - `SceneID` `.[ext]`
- `Adult Empire` - `SceneID` `.[ext]`
- `Adult Empire` - `SceneID` - `Scene Name` `.[ext]`

Real world examples:
- `Adult Empire - 2024-01-31 - 123456`
- `Adult Empire - 123456 - Scene Title`
- `Adult Empire - https://www.adultdvdempire.com/scene/123456`

## Supported Site

The reimplementation targets one scraper only: Adult Empire. See the [Adult Empire search and filename documentation](./docs/manualsearch.md) for supported inputs and examples.

# AdultDVDEmpire

AdultDVDEmpire is a metadata provider that helps fill Jellyfin/Emby with information for Adult Empire videos by pulling metadata from the original site.

[![GPL 2.0 License](https://img.shields.io/github/license/DirtyRacer1337/Jellyfin.Plugin.AdultDVDEmpire)](./LICENSE)
[![Current Release](https://img.shields.io/github/release/DirtyRacer1337/Jellyfin.Plugin.AdultDVDEmpire)](https://github.com/DirtyRacer1337/Jellyfin.Plugin.AdultDVDEmpire/releases/latest)
[![Build status](https://img.shields.io/github/actions/workflow/status/DirtyRacer1337/Jellyfin.Plugin.AdultDVDEmpire/release.yml)](https://github.com/DirtyRacer1337/Jellyfin.Plugin.AdultDVDEmpire/releases/tag/nightly)

------------

## Install
- Repository (Jellyfin only):
  - Add to the list this URL `https://raw.githubusercontent.com/DirtyRacer1337/Jellyfin.Plugin.AdultDVDEmpire/master/manifest.json`
- Manual:
  - Download Archive from [Latest Release](https://github.com/DirtyRacer1337/Jellyfin.Plugin.AdultDVDEmpire/releases/latest)
  - Follow the [Instruction](https://jellyfin.org/docs/general/server/plugins/index.html)

## Features
- Scrapes any available Metadata, including:
  - Scene Title
  - Scene Summary
  - Studio
  - Release Date
  - Genres / Categories / Tags
  - PornStars
  - Movie Poster(s) / Background Art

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

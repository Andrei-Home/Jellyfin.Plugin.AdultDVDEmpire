---
name: adultdvdempire-release
description: Use when preparing or publishing an AdultDVDEmpire release for Jellyfin and Emby.
---

# AdultDVDEmpire release workflow

1. Read `.github/copilot-instructions.md`, `.github/instructions/release-manifest.instructions.md`, and `.github/workflows/release.yml`.
2. Inspect the worktree, branch, remote, current release, tags, project version fields, and `manifest.json`. Do not include unrelated changes.
3. Select the next appropriate version only when the user has authorized release preparation; ask if the intended version or release type is not clear.
4. Ensure the project version fields and manifest release entry agree. Keep the current Jellyfin minimum ABI as a valid full version (`10.11.0.0`); `System.Version.Parse` rejects major-only `"12"`.
5. Build `Release` and `Release.Emby` and inspect the expected archive contents.
6. Set the manifest checksum from the actual published Jellyfin ZIP or CI-generated `.md5` file, not a separately repacked local archive.
7. Commit and push, create a version tag, and publish GitHub assets only when explicitly requested.
8. Verify the tagged GitHub Actions workflow, release assets, checksums, and current `main` manifest. Report whether a binary rebuild or metadata-only correction was made.

# AdultDVDEmpire Reimplementation Plan

This document is the implementation brief for rebuilding AdultDVDEmpire from scratch with GitHub Copilot. The goal is behavioral parity with the existing plugin while producing a clearer, testable, and maintainable codebase.

## Outcome

Build a Jellyfin metadata plugin, with Emby compatibility where practical, that can:

- identify adult scenes from filenames, titles, dates, IDs, and URLs;
- search Adult Empire and return ranked metadata matches;
- fetch scene metadata, performers, genres, studio, release date, and external IDs;
- fetch and validate poster and backdrop images;
- resolve actor metadata and images;
- cache and maintain the bundled site, actor, and genre data;
- expose the existing configuration options through the embedded plugin page;
- run scheduled cleanup and database update tasks;
- build and package both Jellyfin and Emby variants.

Do not copy implementation code from the old project. Reconstruct the Adult Empire behavior from public interfaces, documented behavior, fixtures, and tests.

## Copilot Working Rules

1. Work on one task at a time and keep each change buildable.
2. Before editing, locate the owning interface, nearby call sites, and an existing test or fixture.
3. Preserve public plugin identifiers, provider IDs, configuration property names, and serialized data formats unless a task explicitly approves a migration.
4. Pass `CancellationToken` through every network and scraper operation.
5. Treat remote HTML as untrusted and changeable: missing nodes, malformed dates, invalid URLs, timeouts, rate limits, and unexpected status codes must produce a controlled result or diagnostic, not an unhandled exception.
6. Keep host-specific APIs behind compatibility adapters and compile both target configurations after host-facing changes.
7. Never add real credentials, cookies, proxy passwords, or production analytics identifiers to source control.
8. Add or update a focused test before moving to the next behavior whenever the behavior can be tested without a live website.
9. Keep scraper-specific selectors and transformations inside the scraper; keep shared normalization and transport logic in shared services.
10. When a remote site is unavailable, use saved HTML fixtures and deterministic tests rather than weakening error handling.

## Target Architecture

Use these boundaries in the new implementation:

```text
Plugin host adapters
  -> Movie / Actor provider adapters
    -> Identification and ranking services
      -> Site registry and scraper implementations
        -> HTTP, cache, proxy, and anti-bot transport
          -> Parsing, normalization, image validation, and persistence
```

Suggested projects or folders:

- `Plugin/`: plugin entry point, manifest metadata, configuration page registration.
- `Compatibility/`: Jellyfin and Emby type differences, HTTP abstractions, logging, dates.
- `Providers/`: movie, actor, and image provider adapters.
- `Identification/`: filename parsing, URL/ID parsing, Adult Empire selection, title/date normalization, ranking.
- `Sites/`: the `IProviderBase` contract, Adult Empire scraper, and shared scraper helpers.
- `Transport/`: HTTP client, headers, proxy, FlareSolverr integration, retry policy, caching.
- `Parsing/`: HTML/JSON parsing helpers and safe conversion functions.
- `Metadata/`: scene, person, genre, studio, and image normalization.
- `Persistence/`: bundled JSON data, local cache, database hash/versioning, atomic updates.
- `ScheduledTasks/`: update and cleanup jobs.
- `Tests/`: unit tests, parser fixtures, contract tests, and optional live smoke tests.

## Work Breakdown

### Phase 0: Repository and behavior inventory

- [ ] **P0.1** Create a clean branch or worktree and record the baseline repository state.
  - Done when: `git status --short` is understood and unrelated user changes are preserved.
- [ ] **P0.2** Inventory all current source files, configuration properties, public IDs, embedded resources, JSON files, scheduled tasks, and Adult Empire behavior.
  - Done when: the inventory links each retained responsibility to a planned new location and explicitly excludes every other scraper.
- [ ] **P0.3** Record externally observable behavior from `README.md`, `docs/manualsearch.md`, `docs/sitelist.md`, and the plugin manifest.
  - Done when: filename conventions, manual ID/URL behavior, install metadata, and Adult Empire search capabilities are captured as acceptance criteria.
- [ ] **P0.4** Identify behaviors that require compatibility rather than redesign: plugin GUID, plugin name `AdultDVDEmpire`, configuration keys, provider ID encoding, Adult Empire site number, data JSON shape, and release packaging.
  - Done when: a compatibility table exists and is reviewed before implementation begins.
- [ ] **P0.5** Add the new test project and a placeholder CI/build command without changing runtime behavior.
  - Done when: tests run successfully even though no production code has been ported.

### Phase 1: Build foundation and host compatibility

- [ ] **P1.1** Create the solution/project structure and target `net9.0` for Jellyfin plus `netstandard2.1` for Emby.
  - Done when: Debug and Release configurations exist for both hosts.
- [ ] **P1.2** Add package references deliberately and document why each package is needed: host SDK, HTML parsing, JSON, caching, proxy, image processing, analyzers, and release bundling.
  - Done when: restore is reproducible and no package is included only because it existed in the old project.
- [ ] **P1.3** Implement host-neutral logging, HTTP, response disposal, cancellation, date, and configuration abstractions.
  - Done when: provider and scraper code does not use conditional compilation for ordinary business logic.
- [ ] **P1.4** Implement the `AdultDVDEmpire` plugin entry point with its stable name and GUID, configuration registration, embedded web page registration, and safe initialization order.
  - Done when: the plugin loads with empty/default configuration and does not perform network work in its constructor.
- [ ] **P1.5** Add build analyzers and nullable/reference safety policy appropriate to the selected target frameworks.
  - Done when: warnings are reviewed, not blindly suppressed, and both Debug targets compile.

### Phase 2: Configuration, persistence, and transport

- [ ] **P2.1** Recreate configuration properties and defaults, including search site, search URL, proxy, caching, image validation, analytics, actor/genre, auto-identification, and JAV naming options.
  - Done when: serialized configuration remains compatible with existing installations and sensitive values are never logged.
- [ ] **P2.2** Implement configuration normalization and validation for URLs, ports, enum values, whitespace, and mutually dependent options.
  - Done when: invalid settings produce useful validation errors or safe defaults.
- [ ] **P2.3** Implement bundled data loading for `Actors.json`, `Genres.json`, and a reduced `SiteList.json` containing only Adult Empire.
  - Done when: missing, malformed, outdated, and partially populated data are handled deterministically.
- [ ] **P2.4** Implement data version/hash tracking and atomic local updates.
  - Done when: interrupted updates cannot leave truncated JSON and repeated updates are idempotent.
- [ ] **P2.5** Implement the HTTP transport with user agent, timeout, cancellation, status handling, proxy support, SSL policy, bounded retries, and cache policy.
  - Done when: unit tests cover success, timeout, cancellation, non-success status, retry exhaustion, proxy configuration, and cache hit/miss.
- [ ] **P2.6** Add the optional FlareSolverr transport behind an explicit configuration switch.
  - Done when: the normal HTTP path remains usable without FlareSolverr and a failed anti-bot request returns a controlled diagnostic.
- [ ] **P2.7** Add structured request diagnostics with redaction of tokens, passwords, cookies, and authorization headers.
  - Done when: debug logs are useful for reproducing scraper failures without exposing secrets.

### Phase 3: Shared domain model and identification

- [ ] **P3.1** Define internal scene, performer, genre, studio, image, site, and provider-ID models.
  - Done when: models do not depend on Jellyfin or Emby types.
- [ ] **P3.2** Define the scraper contract equivalent to `Search`, `Update`, and `GetImages`, with cancellation and typed failure results.
  - Done when: a fake scraper can be used in provider tests without network access.
- [ ] **P3.3** Implement the Adult Empire registry entry using the stable legacy identifier `AdultDVDEmpire` and site number `45:0`.
  - Done when: Adult Empire names and aliases resolve to one provider and every other site fails with a clear unsupported-site result.
- [ ] **P3.4** Implement filename parsing for Adult Empire name/alias, date, scene ID, direct URL, title, and performer-only forms documented by the project.
  - Done when: table-driven tests cover all README examples, ambiguous names, punctuation, missing dates, and invalid IDs.
- [ ] **P3.5** Implement title cleanup, abbreviation expansion, site-name removal, date extraction, and culture-invariant normalization.
  - Done when: normalization is deterministic and does not mutate the caller’s input.
- [ ] **P3.6** Implement scene provider-ID encoding/decoding with validation and backward compatibility for existing IDs.
  - Done when: malformed IDs never cause an indexing exception and valid IDs round-trip exactly.
- [ ] **P3.7** Implement candidate ranking using title similarity, date distance, scene index, and explicit IDs/URLs.
  - Done when: ranking tests prove exact ID matches and date matches outrank weaker title-only matches.

### Phase 4: Provider adapters and metadata normalization

- [ ] **P4.1** Implement the movie metadata provider adapter around the internal identification and scraper services.
  - Done when: search returns empty results for invalid input, respects cancellation, and never leaks scraper exceptions to the host.
- [ ] **P4.2** Implement metadata retrieval with explicit-ID lookup first and optional auto-identification second.
  - Done when: auto-identification can be disabled and an explicit provider ID is preserved through the result.
- [ ] **P4.3** Implement common metadata normalization: HTML decoding, trimmed names/overviews, `XXX` rating, premiere date, production year, studio deduplication/title casing, genres, people, and external URL IDs.
  - Done when: normalization tests cover null, empty, duplicate, malformed, and mixed-case values.
- [ ] **P4.4** Implement movie image provider behavior for primary, backdrop, and alternate images.
  - Done when: invalid URLs, unsupported content, oversized images, and disabled validation are tested.
- [ ] **P4.5** Implement actor metadata and actor image provider adapters.
  - Done when: performer names, aliases, IDs, URLs, images, and missing records map consistently to host models.
- [ ] **P4.6** Implement actor cleanup and preferred naming rules, including Japanese and Western naming styles.
  - Done when: naming tests cover ordering, aliases, local database preference, and unknown performers.
- [ ] **P4.7** Implement genre cleanup and configured sorting behavior.
  - Done when: alphabetical and positions-last modes are deterministic and duplicate genres are removed.

### Phase 5: Adult Empire scraper

Implement exactly one scraper: Adult Empire. Do not create migration tasks, registry entries, selectors, fixtures, or tests for other networks or sites. Preserve the legacy provider label `AdultDVDEmpire` where it is part of an existing identifier, while displaying the user-facing name as Adult Empire.

- [ ] **P5.1** Build shared HTML/JSON parsing helpers with safe selectors, URL resolution, date parsing, image extraction, and diagnostics.
  - Done when: malformed fixture documents return partial data instead of throwing.
- [ ] **P5.2** Implement and test the Adult Empire scraper end to end using saved fixtures.
  - Done when: search, update, image extraction, missing fields, changed markup, and cancellation all have tests.
- [ ] **P5.3** Implement Adult Empire-specific pagination, locale/date parsing, anti-bot handling, and any API authentication required by the site.
  - Done when: each Adult Empire special case has a fixture, a failure-mode test, and a documented live-site assumption.
- [ ] **P5.4** Add a scraper contract test suite for the Adult Empire implementation.
  - Done when: the registered scraper is tested for cancellation, empty response, malformed response, valid result mapping, and image behavior.
- [ ] **P5.5** Add optional Adult Empire live smoke tests that are disabled by default and require explicit environment configuration.
  - Done when: CI never depends on an adult site being online, while maintainers can run targeted diagnostics locally.

### Phase 6: Scheduled tasks and operational behavior

- [ ] **P6.1** Implement database update scheduling with progress, cancellation, retry, and resumability.
  - Done when: a failed item does not prevent later items from being processed and rerunning is safe.
- [ ] **P6.2** Implement cleanup tasks for actors, genres, service data, and collections.
  - Done when: cleanup is conservative, dry-run capable where possible, and covered by fake repository tests.
- [ ] **P6.3** Implement analytics as opt-in/disableable and non-blocking.
  - Done when: analytics failure never causes metadata failure and payloads contain no credentials or media content.
- [ ] **P6.4** Implement bounded concurrency and rate limiting for bulk operations.
  - Done when: concurrency is configurable, cancellation works, and the transport cannot create unbounded tasks.

### Phase 7: Configuration UI and packaging

- [ ] **P7.1** Rebuild the embedded configuration page from the configuration contract.
  - Done when: every supported setting has a labeled control, default value, validation, and persisted round trip, with Adult Empire as the only site option.
- [ ] **P7.2** Add accessible error, loading, and save states without putting secrets into the DOM or logs.
  - Done when: keyboard navigation and invalid form submission are tested manually.
- [ ] **P7.3** Recreate manifest and release metadata, including versioning, changelog, repository URL, and package layout.
  - Done when: the produced archive has the expected DLL, data files, embedded page, and dependency behavior.
- [ ] **P7.4** Recreate release dependency merging only after Debug builds and tests pass.
  - Done when: IL-repacked output loads in a clean host-like directory and does not duplicate or omit required assemblies.

### Phase 8: Verification and release readiness

- [ ] **P8.1** Run formatting, analyzers, unit tests, fixture tests, and both target-framework builds from the repository root.
- [ ] **P8.2** Verify cancellation and timeout behavior for every network-facing provider path.
- [ ] **P8.3** Verify configuration migration from representative existing JSON configurations.
- [ ] **P8.4** Verify provider-ID compatibility against representative existing library items.
- [ ] **P8.5** Install the package in a disposable Jellyfin instance and verify search, identify, refresh, images, actors, genres, configuration, scheduled tasks, and restart behavior.
- [ ] **P8.6** Run the same smoke checklist against Emby when an Emby environment is available.
- [ ] **P8.7** Document Adult Empire limitations, required tokens, rate limits, anti-bot requirements, and recovery steps.
- [ ] **P8.8** Create a release candidate only after all required checks pass and the working tree contains no generated build artifacts.

## Required Test Matrix

At minimum, automate these cases:

- empty, null, whitespace-only, punctuation-heavy, and very long search titles;
- Adult Empire-prefixed filenames with and without dates;
- direct URLs and scene IDs, including malformed and unknown IDs;
- exact title/date match, title-only match, date-only conflict, and no-match ranking;
- HTML entities, missing nodes, duplicate people, duplicate studios, invalid dates, and invalid image URLs;
- HTTP success, redirect, timeout, cancellation, retry exhaustion, non-success status, cache hit, cache miss, proxy failure, and FlareSolverr failure;
- disabled actors, genres, caching, analytics, SSL checks, image validation, image-size checks, and auto-identification;
- Jellyfin and Emby compilation paths;
- database update interruption and cleanup idempotence;
- configuration serialization, migration, validation, and secret redaction.

## Definition Of Done

The reimplementation is complete only when all of the following are true:

- all planned production tasks are checked off or explicitly deferred with a reason;
- the plugin is named `AdultDVDEmpire`, and its stable GUID, provider IDs, configuration keys, and data formats are compatible;
- the only registered scraper is Adult Empire and it performs no network calls in constructors;
- all network operations are cancellable, bounded, and diagnosable;
- unit and fixture tests pass without network access;
- Jellyfin Debug and Release builds pass;
- Emby Debug and Release builds pass, or the exact blocked SDK incompatibility is documented;
- a clean package installs and performs the core search, metadata, image, actor, and configuration workflows;
- known limitations and operational setup are documented for maintainers.

## Suggested Copilot Prompt For Each Task

Use this prompt shape when starting a task:

> Implement task `<TASK-ID>` from `docs/reimplementation-plan.md`. First inspect the nearest interface, caller, fixture, and existing test. State the smallest behavior hypothesis and the focused check that can falsify it. Make only the changes needed for this task, preserve compatibility contracts, add or update focused tests, run the task’s validation command from the repository root, and report changed files, test results, and any blocked assumptions.

## Repository Validation Commands

Run these from the repository root:

```bash
dotnet restore AdultDVDEmpire.sln
dotnet build AdultDVDEmpire.sln -c Debug
dotnet build AdultDVDEmpire.sln -c Release
dotnet build AdultDVDEmpire.sln -c Debug.Emby
dotnet build AdultDVDEmpire.sln -c Release.Emby
dotnet test AdultDVDEmpire.sln -c Debug
```

Add project-specific test, formatting, and packaging commands as soon as those tools are selected. Keep live-site tests separate from the default `dotnet test` path.
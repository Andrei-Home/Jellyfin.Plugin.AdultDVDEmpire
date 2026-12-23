# Feature Implementation Plan

This plan covers four improvements to the AdultDVDEmpire plugin: parser tests, match confidence and alternatives, library identification/repair, and search/HTTP diagnostics. Preserve Jellyfin and Emby compatibility throughout.

## Current implementation seams

- Search query parsing and candidate scoring are in `Helpers/Utils/MovieSearchMatcher.cs`.
- Adult Empire HTML parsing and candidate construction are in `Sites/NetworkAdultEmpire.cs`.
- `MovieProvider.GetSearchResults` returns ranked `RemoteSearchResult` objects; `SearchWithQuery` already returns multiple ranked matches.
- HTTP is centralized in `Helpers/Utils/HTTP.cs`, but its static implementation makes deterministic network tests and detailed per-request diagnostics difficult.
- Scheduled maintenance tasks implement `IScheduledTask` in `ScheduledTasks/`; library tasks use `ILibraryManager` and have Jellyfin/Emby conditional API calls.
- There is no test project. The project already targets `net10.0` for Jellyfin and `netstandard2.1` for Emby.

## Phase 1 — Parser fixtures and tests

1. Add a `tests` project targeting a supported test runtime, initially `net10.0`, and reference the plugin project.
2. Keep parsing/scoring tests independent of live HTTP. Add representative, sanitized HTML fixtures for search list/grid layouts and scene detail pages, including missing fields and alternate markup.
3. Test `MovieSearchMatcher.ParseQuery`, `BuildSearchQueries`, and `RankCandidates` for direct IDs/URLs, title and date matching, segmented filenames, ties, empty input, and no-match input.
4. Test HTML parsing for title, release date, studio, categories, performers, image URLs, and graceful handling of incomplete or changed markup. Extract only the smallest parser seam needed to test the existing private parsing logic.
5. Add regression cases whenever a production parser bug is found. Do not make tests depend on Adult Empire availability or the current live HTML.

**Exit criteria:** focused tests pass repeatably offline; fixtures exercise both supported search layouts and incomplete-page behavior; Jellyfin and Emby builds still compile.

## Phase 2 — Match confidence and alternatives

1. Refactor ranking to retain a structured match record: candidate, numeric score, and the strongest contributing signals (such as exact ID, title similarity, and date agreement). Keep the existing ranking order and tie-break behavior.
2. Treat the current score as a ranking score, not a probability. Add confidence bands only after defining and testing thresholds against fixtures; avoid showing an uncalibrated score as a percentage.
3. Preserve the existing multiple-result behavior and make alternatives predictable: stable ordering, duplicate scene-ID removal, and a documented maximum if host UI performance requires one.
4. Check what Jellyfin and Emby actually display from `RemoteSearchResult`. Surface confidence and short match reasons in a search-result-only field (for example, its overview) only if both hosts render it without persisting it as scraped metadata. Otherwise defer visible confidence to diagnostics rather than adding a custom API solely for presentation.
5. Keep final metadata retrieval based on the selected provider ID and freshly fetched source page; never copy diagnostic annotations into the movie's saved overview.

**Exit criteria:** tests demonstrate correct ordering and confidence bands for exact, strong, ambiguous, and weak matches; alternatives remain available; neither host stores match annotations as item metadata.

## Phase 3 — Search and HTTP diagnostics

1. Introduce a small injectable HTTP boundary around the existing static `HTTP.Request` implementation. Keep the existing production handler configuration and use a fake implementation in tests.
2. Measure request duration and record status code or a categorized failure (transport, timeout, cancellation, unsuccessful HTTP status), while allowing cancellation to propagate normally.
3. Add structured search diagnostics: normalized query summary, number of search requests, candidate counts by layout, ranking outcomes, selected confidence band, and elapsed time. Avoid logging credentials, proxy details, tokens, cookies, or unnecessarily complete URLs.
4. Add a manual diagnostic action compatible with both hosts, likely as a scheduled task that runs a bounded search/probe and writes a concise summary to the host task log. Confirm host support and UI affordances before choosing a configuration-page action; the plugin currently has no custom API endpoint.
5. Keep diagnostics opt-in or at debug level where they add per-item detail. Do not send new analytics or external telemetry as part of this feature.

**Exit criteria:** fake-HTTP tests cover success, non-success status, timeout/transport failure, and cancellation; task/log output distinguishes network failure from a valid search with zero results and does not expose secrets.

## Phase 4 — Library identification and repair task

1. Add a dry-run task that enumerates eligible movie items through `ILibraryManager`, skips items already carrying a valid AdultDVDEmpire provider ID, and reuses the normal query parser and search/ranking path.
2. Produce an actionable summary: examined, skipped, no-match, ambiguous, and high-confidence candidates. For ambiguous matches, include a small number of alternatives and enough title/date context to review them in the task log.
3. Add a separate apply task or explicit apply mode so scanning cannot silently modify the library. Only apply automatically when the confidence band is high and the top result is separated from the next alternative by a tested minimum margin.
4. Before applying, preserve existing provider IDs and user-authored metadata. Set the selected AdultDVDEmpire ID, then trigger a metadata refresh using the host-supported API; isolate Jellyfin/Emby differences with narrow conditional code.
5. Honor cancellation, report progress, and bound request volume (sequential or small bounded concurrency, with a delay/rate limit). Do not retry every item indefinitely or overwrite existing IDs without an explicit repair policy.
6. Make task behavior and its safeguards visible in the task description and related documentation. Keep the initial default dry-run only.

**Exit criteria:** task tests cover already-identified items, no matches, ambiguous matches, safe high-confidence matches, cancellation, and update/refresh behavior. A dry run performs no library writes; apply mode never changes ambiguous or already-identified items by default.

## Cross-platform and release validation

- Run the focused test suite and build `Debug` and `Debug.Emby` after each production-code phase.
- Build `Release` and `Release.Emby` before release to catch packaging/conditional-compilation issues.
- Keep fixtures and logs free of credentials and personal library paths.
- Update `README.md` and manual-search documentation when task usage or search-result presentation becomes user-visible.

## Implementation order and dependencies

1. **Tests and fixtures** establish a reliable baseline for the parser and ranking changes.
2. **Confidence and alternatives** should build on those tests and supply the reusable scoring result needed by repair and diagnostics.
3. **Diagnostics** introduces the testable HTTP seam and observability shared by later library scans.
4. **Identification/repair** comes last because it can modify library state and depends on stable ranking, clear confidence gates, and useful failure reporting.

The host-specific display of confidence and metadata-refresh APIs are explicit discovery checks in phases 2 and 4; verify them against both supported host builds before committing to a user-facing design.

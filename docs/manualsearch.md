# AdultDVDEmpire Manual Search: Adult Empire

The `AdultDVDEmpire` reimplementation supports manual searches for Adult Empire only. The legacy provider name is `AdultDVDEmpire` and the stable site number is `45:0`.

## Search Inputs

A search can contain these parts, in this order:

- `Adult Empire` or an approved Adult Empire alias;
- a release date in `YYYY-MM-DD` format;
- one or more performer names;
- the scene title;
- a scene ID or direct scene URL.

The site name is optional when the configured default site is Adult Empire. Including it is recommended because it makes filenames and manual searches unambiguous.

## Enhanced Search

Adult Empire supports enhanced matching using:

- title search;
- performer search;
- release-date matching;
- scene-ID matching.

The implementation should combine available inputs, rank exact scene-ID matches first, then prefer matching dates and titles, and return an empty result for invalid or unsupported input.

Search results include a heuristic match-strength label and matching signals in the result overview. These labels are ranking guidance, not calibrated probabilities. Alternative candidates remain available as separate search results; close top matches are marked for review.

## Library Identification Tasks

Two manual scheduled tasks are available:

- **Identify Missing Adult Empire Movies (Dry Run)** scans library movies without an AdultDVDEmpire ID and reports proposed high-confidence matches without changing the library.
- **Apply High-Confidence Adult Empire Identifications** applies only exact-ID matches or high-confidence exact-title matches with a clear score margin over the next alternative, then requests a metadata refresh.

Run the dry-run task first and review the server log before choosing the apply task. Ambiguous, lower-confidence, and unmatched items are not changed. Neither task runs automatically.

**Test Adult Empire Connection** is a separate manual task that reports the endpoint's HTTP status and request duration. Search and request diagnostics are available in the server log; query parameters and URL credentials are omitted from request URL logging.

## Examples

Recommended filename/search forms:

- `Adult Empire - 2024-01-31 - Scene Title`
- `Adult Empire - Scene Title`
- `Adult Empire - 2024-01-31 - Performer Name`
- `Adult Empire - Scene ID`
- `Adult Empire - 2024-01-31 - Scene ID - Scene Title`
- `Adult Empire - Direct Scene URL`

The compatibility parser should also recognize the legacy provider label:

- `AdultDVDEmpire - 2024-01-31 - Scene Title`
- `AdultDVDEmpire - Scene ID`

## Unsupported Sites

Do not use another network or site name as a fallback. The reimplementation intentionally discards all other scrapers. An unsupported site must produce a clear unsupported-site result rather than being routed to Adult Empire accidentally.
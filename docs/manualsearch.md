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
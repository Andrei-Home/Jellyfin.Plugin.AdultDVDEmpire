using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using AdultDVDEmpire.Helpers;
using AdultDVDEmpire.Helpers.Utils;
using HtmlAgilityPack;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.Providers;
using MediaBrowser.Model.Entities;
using MediaBrowser.Model.Providers;

namespace AdultDVDEmpire.Sites
{
    public class NetworkAdultEmpire : IProviderBase
    {
        private static readonly string[] SupportedDateFormats = new[]
        {
            "MM/dd/yyyy",
            "M/d/yyyy",
            "MM/d/yyyy",
            "M/dd/yyyy",
            "MMM dd yyyy",
            "MMM d yyyy",
            "yyyy-MM-dd",
        };

        public async Task<List<RemoteSearchResult>> Search(int[] siteNum, string searchTitle, DateTime? searchDate, CancellationToken cancellationToken)
        {
            if (siteNum == null || string.IsNullOrWhiteSpace(searchTitle))
            {
                return new List<RemoteSearchResult>();
            }

            var movieInfo = new MovieInfo
            {
                Name = searchTitle,
                PremiereDate = searchDate,
                Year = searchDate?.Year,
            };

            var parsedQuery = MovieSearchMatcher.ParseQuery(
                movieInfo,
                Plugin.Instance?.Name ?? "AdultDVDEmpire",
                Plugin.Instance?.Configuration?.DefaultSiteName ?? "AdultDVDEmpire");

            return await this.SearchWithQuery(siteNum, parsedQuery, cancellationToken).ConfigureAwait(false);
        }

        public async Task<MetadataResult<BaseItem>> Update(int[] siteNum, string[] sceneID, CancellationToken cancellationToken)
        {
            var result = new MetadataResult<BaseItem>()
            {
                Item = new Movie(),
            };

            var people = new List<PersonInfo>();

            if (sceneID == null || sceneID.Length == 0 || string.IsNullOrWhiteSpace(sceneID[0]))
            {
                return result;
            }

            string sceneURL = Helper.Decode(sceneID[0]);

            if (!sceneURL.StartsWith("http", StringComparison.OrdinalIgnoreCase))
            {
                sceneURL = Helper.GetSearchBaseURL(siteNum) + sceneURL;
            }

            var sceneData = await GetPageData(sceneURL, siteNum, cancellationToken).ConfigureAwait(false);
            if (sceneData == null || !sceneData.HasChildNodes)
            {
                Logger.Warning($"Adult DVD Empire returned no HTML for '{sceneURL}'.");
                return result;
            }

            string movieName = WebUtility.HtmlDecode(sceneData.SelectSingleText("//h1[contains(@class, 'title')]/text()")).Trim();
            if (string.IsNullOrEmpty(movieName))
            {
                movieName = WebUtility.HtmlDecode(sceneData.SelectSingleText("//h1/text()")).Trim();
            }

            if (string.IsNullOrEmpty(movieName))
            {
                Logger.Warning($"Adult DVD Empire page '{sceneURL}' did not contain a movie title.");
                return result;
            }

            result.Item.ExternalId = sceneURL;

            if (string.IsNullOrEmpty(result.Item.OriginalTitle))
            {
                result.Item.OriginalTitle = movieName;
            }

            result.Item.Name = movieName;

            string overview = sceneData.SelectSingleText("//div[contains(@class, 'synopsis-content')]//p/text()").Trim();
            if (string.IsNullOrEmpty(overview))
            {
                overview = sceneData.SelectSingleText("//h4[contains(@class, 'synopsis')]/text()").Trim();
            }

            result.Item.Overview = overview;

            var studioName = WebUtility.HtmlDecode(sceneData.SelectSingleText("//a[contains(@href, '/studio/') or @label='Studio' or @Label='Studio']/text()")).Trim();
            if (!string.IsNullOrEmpty(studioName))
            {
                result.Item.AddStudio(studioName);
            }

            var sceneDate = sceneData.SelectSingleText("//small[contains(text(), 'Released')]/following-sibling::text()").Trim();
            if (string.IsNullOrEmpty(sceneDate))
            {
                sceneDate = sceneData.SelectSingleText("//li[small[contains(text(), 'Released')]]/text()").Trim();
            }

            if (TryParseAdultEmpireDate(sceneDate, out var sceneDateObj))
            {
                result.Item.PremiereDate = sceneDateObj;
            }

            result.Item.Name = FormatDisplayTitle(movieName, result.Item.PremiereDate?.Year);

            var genreNode = sceneData.SelectNodesSafe("//a[contains(@href, '/category/') or @label='Category' or @Label='Category']");
            var addedGenres = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var genreLink in genreNode)
            {
                var genreName = WebUtility.HtmlDecode(genreLink.InnerText).Trim();
                if (!string.IsNullOrEmpty(genreName) && addedGenres.Add(genreName))
                {
                    result.Item.AddGenre(genreName);
                }
            }

            var actorsNode = sceneData.SelectNodesSafe("//strong[contains(., 'Starring:')]/parent::*//a[contains(@href, '/performer/') or contains(@href, '-pornstars.html')]");
            if (actorsNode == null || actorsNode.Count == 0)
            {
                actorsNode = sceneData.SelectNodesSafe("//a[contains(@href, '/performer/') or contains(@href, '-pornstars.html') or @label='Performer' or @label='Performers - detail' or @Label='Performer' or @Label='Performers - detail' or contains(@class, 'PerformerName')]");
            }

            var addedActors = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var actorLink in actorsNode)
            {
                var href = actorLink.GetAttributeValue("href", string.Empty);
                if (href.IndexOf("-directors.html", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    continue;
                }

                string actorName = WebUtility.HtmlDecode(actorLink.InnerText).Trim(),
                    actorPhoto = actorLink.SelectSingleText(".//img/@src").Trim();

                if (string.IsNullOrEmpty(actorName) || !addedActors.Add(actorName))
                {
                    continue;
                }

                var res = new PersonInfo
                {
                    Name = actorName,
                };

                if (!string.IsNullOrEmpty(actorPhoto) && actorPhoto.IndexOf("pixel.gif", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    res.ImageUrl = actorPhoto;
                }

                people.Add(res);
            }

            result.People = people;

            Logger.Info($"Adult DVD Empire actor extraction for '{result.Item.Name}' found {people.Count} actor(s) from {actorsNode.Count} matching link(s).");

            return result;
        }

        public async Task<IEnumerable<RemoteImageInfo>> GetImages(int[] siteNum, string[] sceneID, BaseItem item, CancellationToken cancellationToken)
        {
            var result = new List<RemoteImageInfo>();

            if (sceneID == null)
            {
                return result;
            }

            var sceneURL = Helper.Decode(sceneID[0]);
            if (!sceneURL.StartsWith("http", StringComparison.OrdinalIgnoreCase))
            {
                sceneURL = Helper.GetSearchBaseURL(siteNum) + sceneURL;
            }

            var sceneData = await GetPageData(sceneURL, siteNum, cancellationToken).ConfigureAwait(false);
            if (sceneData == null || !sceneData.HasChildNodes)
            {
                return result;
            }

            var poster = sceneData.SelectSingleText("//a[@id='front-cover']/@data-href").Trim();
            if (string.IsNullOrEmpty(poster))
            {
                poster = sceneData.SelectSingleText("//meta[@property='og:image']/@content").Trim();
            }

            if (!string.IsNullOrEmpty(poster))
            {
                result.Add(new RemoteImageInfo
                {
                    Url = poster,
                    Type = ImageType.Primary,
                });
            }

            var sceneImages = sceneData.SelectNodesSafe("//a[@rel='scenescreenshots']");
            foreach (var sceneImage in sceneImages)
            {
                var href = sceneImage.Attributes["href"]?.Value;
                if (!string.IsNullOrEmpty(href))
                {
                    result.Add(new RemoteImageInfo
                    {
                        Url = href,
                        Type = ImageType.Backdrop,
                    });
                }
            }

            return result;
        }

        internal static List<MovieSearchMatcher.MovieSearchCandidate> ParseSearchCandidates(HtmlNode data, int[] siteNum, int rankPenaltyOffset)
        {
            var listNodes = data.SelectNodesSafe("//div[contains(concat(' ', normalize-space(@class), ' '), ' list-view-item ')]");
            if (listNodes != null && listNodes.Count > 0)
            {
                return ParseListViewCandidates(listNodes, siteNum, rankPenaltyOffset);
            }

            var gridNodes = data.SelectNodesSafe("//div[contains(concat(' ', normalize-space(@class), ' '), ' product-card ')]");
            return ParseGridViewCandidates(gridNodes, siteNum, rankPenaltyOffset);
        }

        internal async Task<List<RemoteSearchResult>> SearchWithQuery(int[] siteNum, MovieSearchMatcher.ParsedMovieQuery query, CancellationToken cancellationToken)
        {
            var matches = await this.SearchWithQueryScored(siteNum, query, cancellationToken).ConfigureAwait(false);
            return matches.Select(match => match.Result).ToList();
        }

        internal async Task<List<ScoredSearchResult>> SearchWithQueryScored(int[] siteNum, MovieSearchMatcher.ParsedMovieQuery query, CancellationToken cancellationToken)
        {
            var searchStopwatch = Stopwatch.StartNew();
            var results = new List<ScoredSearchResult>();
            if (siteNum == null || query == null)
            {
                return results;
            }

            // 1. Direct URL or explicit scene ID lookup when present.
            if (!string.IsNullOrWhiteSpace(query.DirectScenePath))
            {
                var directResults = await TryLookupDirectPath(this, siteNum, query.DirectScenePath, query.SearchDate, cancellationToken).ConfigureAwait(false);
                if (directResults.Count > 0)
                {
                    AddDirectMatchSummary(directResults, "direct URL");
                    return directResults.Select(result => new ScoredSearchResult(result, 1000d, MovieSearchMatcher.MatchConfidence.Exact)).ToList();
                }
            }

            if (!string.IsNullOrWhiteSpace(query.ExplicitSceneId))
            {
                var directResults = await TryLookupDirectPath(this, siteNum, $"/{query.ExplicitSceneId}", query.SearchDate, cancellationToken).ConfigureAwait(false);
                if (directResults.Count > 0)
                {
                    AddDirectMatchSummary(directResults, "scene ID");
                    return directResults.Select(result => new ScoredSearchResult(result, 1000d, MovieSearchMatcher.MatchConfidence.Exact)).ToList();
                }
            }

            // 2. Build prioritized search queries (full query first, then core segment/base-title fallbacks when helpful).
            var searchQueries = query.BuildSearchQueries();
            if (searchQueries.Count == 0)
            {
                return results;
            }

            var collectedCandidates = new List<MovieSearchMatcher.MovieSearchCandidate>();
            var requestCount = 0;
            for (var qIndex = 0; qIndex < searchQueries.Count && qIndex < 3; qIndex++)
            {
                var queryText = searchQueries[qIndex];
                var url = BuildListSearchUrl(siteNum, queryText);
                Logger.Info($"AdultDVDEmpire search query [{qIndex + 1}/{Math.Min(searchQueries.Count, 3)}] (text length: {queryText.Length}).");

                requestCount++;
                var data = await GetPageData(url, siteNum, cancellationToken).ConfigureAwait(false);
                if (data != null && data.HasChildNodes)
                {
                    var pageCandidates = ParseSearchCandidates(data, siteNum, qIndex * 10);
                    collectedCandidates.AddRange(pageCandidates);
                }

                // Only run fallback queries if the primary query returned nothing, had low confidence, or input had multi-segment structure (e.g. "Studio - Title").
                if (qIndex == 0 && searchQueries.Count > 1 && query.Segments.Count < 2 && collectedCandidates.Count > 0)
                {
                    var preliminaryRanked = MovieSearchMatcher.RankCandidates(collectedCandidates, query);
                    if (preliminaryRanked.Count > 0 && preliminaryRanked[0].Score >= 95.0)
                    {
                        break;
                    }
                }
            }

            var rankedCandidates = MovieSearchMatcher.RankCandidates(collectedCandidates, query);
            var ambiguousTopMatch = rankedCandidates.Count > 1
                && rankedCandidates[0].Score >= 80d
                && rankedCandidates[0].Score - rankedCandidates[1].Score < 12d;
            for (var index = 0; index < rankedCandidates.Count; index++)
            {
                var candidate = rankedCandidates[index];
                var res = new RemoteSearchResult
                {
                    ProviderIds = { { Plugin.Instance.Name, candidate.SceneId } },
                    Name = FormatDisplayTitle(candidate.Title, null),
                    ImageUrl = candidate.PosterUrl,
                    PremiereDate = candidate.PremiereDate,
                    ProductionYear = candidate.ProductionYear ?? candidate.TitleYear ?? candidate.PremiereDate?.Year,
                };

                var overview = candidate.BuildOverviewSummary();
                var matchSummary = MovieSearchMatcher.BuildMatchSummary(candidate, query, index + 1, ambiguousTopMatch);
                res.Overview = string.IsNullOrWhiteSpace(overview) ? matchSummary : $"{matchSummary} | {overview}";

                results.Add(new ScoredSearchResult(
                    res,
                    candidate.Score,
                    MovieSearchMatcher.GetConfidence(candidate.Score),
                    MovieSearchMatcher.HasExactTitleMatch(candidate, query)));
            }

            searchStopwatch.Stop();
            Logger.Info($"AdultDVDEmpire search diagnostics: {requestCount} request(s), {collectedCandidates.Count} candidate(s), {results.Count} result(s), {searchStopwatch.ElapsedMilliseconds} ms.");
            return results;
        }

        private static void AddDirectMatchSummary(IEnumerable<RemoteSearchResult> results, string matchType)
        {
            foreach (var result in results)
            {
                var summary = $"Match: Exact ({matchType})";
                result.Overview = string.IsNullOrWhiteSpace(result.Overview) ? summary : $"{summary} | {result.Overview}";
            }
        }

        private static async Task<List<RemoteSearchResult>> TryLookupDirectPath(
            IProviderBase provider,
            int[] siteNum,
            string rawPath,
            DateTime? searchDate,
            CancellationToken cancellationToken)
        {
            try
            {
                var fullUri = rawPath.StartsWith("http", StringComparison.OrdinalIgnoreCase)
                    ? new Uri(rawPath)
                    : new Uri(Helper.GetSearchBaseURL(siteNum) + (rawPath.StartsWith("/", StringComparison.Ordinal) ? rawPath : "/" + rawPath));

                var encodedSceneId = new[] { Helper.Encode(fullUri.AbsolutePath) };
                return await Helper.GetSearchResultsFromUpdate(provider, siteNum, encodedSceneId, searchDate, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                Logger.Debug($"Direct lookup for '{rawPath}' failed: {ex.Message}");
                return new List<RemoteSearchResult>();
            }
        }

        private static string BuildListSearchUrl(int[] siteNum, string queryText)
        {
            var baseUrl = Helper.GetSearchSearchURL(siteNum) + Uri.EscapeDataString(queryText);
            if ((baseUrl.IndexOf("adultdvdempire.com", StringComparison.OrdinalIgnoreCase) >= 0
                || baseUrl.IndexOf("adultempire.com", StringComparison.OrdinalIgnoreCase) >= 0)
                && baseUrl.IndexOf("view=", StringComparison.OrdinalIgnoreCase) < 0)
            {
                baseUrl += baseUrl.IndexOf('?') >= 0 ? "&view=list" : "?view=list";
            }

            return baseUrl;
        }

        private static List<MovieSearchMatcher.MovieSearchCandidate> ParseListViewCandidates(HtmlNodeCollection listNodes, int[] siteNum, int rankPenaltyOffset)
        {
            var candidates = new List<MovieSearchMatcher.MovieSearchCandidate>(listNodes.Count);
            var index = 0;

            foreach (var itemNode in listNodes)
            {
                var titleLink = itemNode.SelectSingleNode(".//div[contains(@class, 'list-view-item-info__title')]//a[@label='Title' or @Label='Title']")
                    ?? itemNode.SelectSingleNode(".//div[contains(@class, 'list-view-item-info__title')]//a")
                    ?? itemNode.SelectSingleNode(".//a[@label='Title' or @Label='Title']");

                var coverLink = itemNode.SelectSingleNode(".//div[contains(@class, 'list-view-item-cover')]//a");

                var href = (titleLink?.GetAttributeValue("href", string.Empty) ?? string.Empty).Trim();
                if (string.IsNullOrEmpty(href))
                {
                    href = (coverLink?.GetAttributeValue("href", string.Empty) ?? string.Empty).Trim();
                }

                if (string.IsNullOrEmpty(href) || !TryResolveAbsolutePath(siteNum, href, out var absolutePath))
                {
                    continue;
                }

                var rawTitle = MovieSearchMatcher.CollapseWhitespace(WebUtility.HtmlDecode(titleLink?.InnerText ?? string.Empty));
                if (string.IsNullOrWhiteSpace(rawTitle) && titleLink != null)
                {
                    rawTitle = WebUtility.HtmlDecode(titleLink.GetAttributeValue("title", string.Empty)).Trim();
                    if (string.IsNullOrWhiteSpace(rawTitle))
                    {
                        rawTitle = WebUtility.HtmlDecode(titleLink.GetAttributeValue("aria-label", string.Empty))
                            .Replace("View ", string.Empty, StringComparison.OrdinalIgnoreCase)
                            .Trim();
                    }
                }

                if (string.IsNullOrWhiteSpace(rawTitle) && coverLink != null)
                {
                    rawTitle = WebUtility.HtmlDecode(coverLink.GetAttributeValue("title", string.Empty)).Trim();
                    if (string.IsNullOrWhiteSpace(rawTitle))
                    {
                        rawTitle = WebUtility.HtmlDecode(coverLink.GetAttributeValue("aria-label", string.Empty))
                            .Replace("View ", string.Empty, StringComparison.OrdinalIgnoreCase)
                            .Trim();
                    }
                }

                if (string.IsNullOrWhiteSpace(rawTitle))
                {
                    continue;
                }

                var titleYear = ExtractTitleYear(itemNode, titleLink);
                var releaseDate = ExtractReleaseDate(itemNode);
                var studio = ExtractStudio(itemNode);
                var performers = ExtractPerformers(itemNode);
                var posterUrl = GetBestPosterUrl(itemNode);
                var canonicalMovieId = ExtractCanonicalMovieId(posterUrl, itemNode);
                var formatPriority = DetermineFormatPriority(absolutePath, itemNode);

                var candidate = new MovieSearchMatcher.MovieSearchCandidate
                {
                    SceneId = Helper.Encode(absolutePath),
                    RawPath = absolutePath,
                    CanonicalMovieId = canonicalMovieId,
                    Title = rawTitle,
                    PosterUrl = posterUrl,
                    PremiereDate = releaseDate,
                    TitleYear = titleYear,
                    ProductionYear = titleYear ?? releaseDate?.Year,
                    Studio = studio,
                    FormatPriority = formatPriority,
                    SiteRank = index + rankPenaltyOffset,
                };

                candidate.Performers.AddRange(performers);
                candidate.AlternateTitles.Add(rawTitle);
                candidate.AlternatePaths.Add(absolutePath.ToLowerInvariant());

                var availableOnLinks = itemNode.SelectNodesSafe(".//a[contains(@category, 'AvailableOn') or contains(@Category, 'AvailableOn')]");
                foreach (var altLink in availableOnLinks)
                {
                    var altHref = altLink.GetAttributeValue("href", string.Empty).Trim();
                    if (!string.IsNullOrEmpty(altHref) && TryResolveAbsolutePath(siteNum, altHref, out var altPath))
                    {
                        candidate.AlternatePaths.Add(altPath.ToLowerInvariant());
                    }
                }

                candidates.Add(candidate);
                index++;
            }

            return candidates;
        }

        private static List<MovieSearchMatcher.MovieSearchCandidate> ParseGridViewCandidates(HtmlNodeCollection gridNodes, int[] siteNum, int rankPenaltyOffset)
        {
            var candidates = new List<MovieSearchMatcher.MovieSearchCandidate>(gridNodes.Count);
            var index = 0;

            foreach (var cardNode in gridNodes)
            {
                var href = cardNode.SelectSingleText(".//div[contains(@class, 'item-title')]//a/@href").Trim();
                if (string.IsNullOrEmpty(href))
                {
                    href = cardNode.SelectSingleText(".//a/@href").Trim();
                }

                if (string.IsNullOrEmpty(href) || !TryResolveAbsolutePath(siteNum, href, out var absolutePath))
                {
                    continue;
                }

                var sceneName = GetBestSceneName(cardNode);
                if (string.IsNullOrWhiteSpace(sceneName))
                {
                    continue;
                }

                var posterUrl = GetBestPosterUrl(cardNode);
                var canonicalMovieId = ExtractCanonicalMovieId(posterUrl, cardNode);
                var formatPriority = DetermineFormatPriority(absolutePath, cardNode);

                var candidate = new MovieSearchMatcher.MovieSearchCandidate
                {
                    SceneId = Helper.Encode(absolutePath),
                    RawPath = absolutePath,
                    CanonicalMovieId = canonicalMovieId,
                    Title = sceneName,
                    PosterUrl = posterUrl,
                    FormatPriority = formatPriority,
                    SiteRank = index + rankPenaltyOffset,
                };

                candidate.AlternateTitles.Add(sceneName);
                candidate.AlternatePaths.Add(absolutePath.ToLowerInvariant());
                candidates.Add(candidate);
                index++;
            }

            return candidates;
        }

        private static bool TryResolveAbsolutePath(int[] siteNum, string href, out string absolutePath)
        {
            absolutePath = string.Empty;
            if (string.IsNullOrWhiteSpace(href) || href.StartsWith("javascript:", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            var cleanHref = href.Trim();
            var fullUrl = cleanHref.StartsWith("http", StringComparison.OrdinalIgnoreCase)
                ? cleanHref
                : Helper.GetSearchBaseURL(siteNum) + (cleanHref.StartsWith("/", StringComparison.Ordinal) ? cleanHref : "/" + cleanHref);

            if (Uri.TryCreate(fullUrl, UriKind.Absolute, out var uri))
            {
                absolutePath = uri.AbsolutePath;
                return !string.IsNullOrWhiteSpace(absolutePath);
            }

            return false;
        }

        private static int? ExtractTitleYear(HtmlNode itemNode, HtmlNode titleLink)
        {
            if (titleLink != null)
            {
                var sibling = titleLink.NextSibling;
                while (sibling != null)
                {
                    if (sibling.NodeType == HtmlNodeType.Text)
                    {
                        var text = WebUtility.HtmlDecode(sibling.InnerText);
                        var siblingMatch = Regex.Match(text, @"\((?<year>19[7-9]\d|20[0-3]\d)\)");
                        if (siblingMatch.Success
                            && int.TryParse(siblingMatch.Groups["year"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var yr))
                        {
                            return yr;
                        }
                    }

                    sibling = sibling.NextSibling;
                }
            }

            var titleContainerText = WebUtility.HtmlDecode(itemNode.SelectSingleText(".//div[contains(@class, 'list-view-item-info__title')]"));
            var matches = Regex.Matches(titleContainerText, @"\((?<year>19[7-9]\d|20[0-3]\d)\)");
            if (matches.Count > 0)
            {
                var lastMatch = matches[matches.Count - 1];
                if (int.TryParse(lastMatch.Groups["year"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var yr))
                {
                    return yr;
                }
            }

            return null;
        }

        private static DateTime? ExtractReleaseDate(HtmlNode itemNode)
        {
            var detailItems = itemNode.SelectNodesSafe(".//ul[contains(@class, 'item-details')]//li");
            foreach (var li in detailItems)
            {
                var smallText = li.SelectSingleText(".//small").Trim();
                if (!string.Equals(smallText, "released", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var rawText = WebUtility.HtmlDecode(li.InnerText);
                var cleanedDate = Regex.Replace(rawText, @"^\s*released\s*", string.Empty, RegexOptions.IgnoreCase).Trim();
                if (TryParseAdultEmpireDate(cleanedDate, out var parsedDate))
                {
                    return parsedDate;
                }
            }

            return null;
        }

        private static bool TryParseAdultEmpireDate(string rawDate, out DateTime parsedDate)
        {
            parsedDate = default;
            if (string.IsNullOrWhiteSpace(rawDate))
            {
                return false;
            }

            var clean = MovieSearchMatcher.CollapseWhitespace(WebUtility.HtmlDecode(rawDate));
            return DateTime.TryParseExact(
                clean,
                SupportedDateFormats,
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out parsedDate);
        }

        private static string ExtractStudio(HtmlNode itemNode)
        {
            var studioLink = itemNode.SelectSingleNode(".//a[@label='Studio Link' or @Label='Studio Link' or contains(@href, '/studio/')]");
            if (studioLink == null)
            {
                return string.Empty;
            }

            var fromAttr = WebUtility.HtmlDecode(studioLink.GetAttributeValue("title", string.Empty)).Trim();
            if (!string.IsNullOrWhiteSpace(fromAttr))
            {
                return fromAttr;
            }

            var rawText = WebUtility.HtmlDecode(studioLink.InnerText);
            rawText = Regex.Replace(rawText, @"^\s*studio\s*", string.Empty, RegexOptions.IgnoreCase);
            return MovieSearchMatcher.CollapseWhitespace(rawText);
        }

        private static List<string> ExtractPerformers(HtmlNode itemNode)
        {
            var performers = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            var actorLinks = itemNode.SelectNodesSafe(".//a[contains(@href, '-pornstars.html') or contains(@href, '/performer/') or starts-with(normalize-space(@label), 'Performer') or starts-with(normalize-space(@Label), 'Performer')]");
            foreach (var link in actorLinks)
            {
                var href = link.GetAttributeValue("href", string.Empty);
                var label = link.GetAttributeValue("label", string.Empty);
                if (href.IndexOf("-directors.html", StringComparison.OrdinalIgnoreCase) >= 0
                    || string.Equals(label.Trim(), "Director", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var name = WebUtility.HtmlDecode(link.GetAttributeValue("title", string.Empty)).Trim();
                if (string.IsNullOrWhiteSpace(name))
                {
                    name = MovieSearchMatcher.CollapseWhitespace(WebUtility.HtmlDecode(link.InnerText));
                }

                if (!string.IsNullOrWhiteSpace(name) && seen.Add(name))
                {
                    performers.Add(name);
                }
            }

            return performers;
        }

        private static string ExtractCanonicalMovieId(string posterUrl, HtmlNode containerNode)
        {
            if (!string.IsNullOrWhiteSpace(posterUrl))
            {
                var posterMatch = Regex.Match(posterUrl, @"/movie/(?<id>\d+)\b", RegexOptions.IgnoreCase);
                if (posterMatch.Success)
                {
                    return posterMatch.Groups["id"].Value;
                }
            }

            var cartButton = containerNode.SelectSingleNode(".//*[contains(@onclick, 'addToDigitalCart')]");
            if (cartButton != null)
            {
                var onclick = cartButton.GetAttributeValue("onclick", string.Empty);
                var cartMatch = Regex.Match(onclick, @"addToDigitalCart\([^,]+,\s*'(?<id>\d+)'");
                if (cartMatch.Success)
                {
                    return cartMatch.Groups["id"].Value;
                }
            }

            return string.Empty;
        }

        private static int DetermineFormatPriority(string path, HtmlNode containerNode)
        {
            if (path.IndexOf("-porn-videos.html", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return 3;
            }

            if (path.IndexOf("-porn-movies.html", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return 2;
            }

            if (path.IndexOf("-blu-ray.html", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return 1;
            }

            var contentType = containerNode.SelectSingleText(".//div[contains(@class, 'content-type') or contains(@class, 'product-type')]");
            if (contentType.IndexOf("Video On Demand", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return 3;
            }

            if (contentType.IndexOf("DVD", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return 2;
            }

            if (contentType.IndexOf("Blu-ray", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return 1;
            }

            return 0;
        }

        private static string FormatDisplayTitle(string title, int? year)
        {
            if (string.IsNullOrWhiteSpace(title))
            {
                return string.Empty;
            }

            var cleanTitle = WebUtility.HtmlDecode(title).Trim();
            if (year.HasValue && !Regex.IsMatch(cleanTitle, @"\(\d{4}\)$|\s\d{4}$|\s[-–]\s\d{4}$", RegexOptions.IgnoreCase))
            {
                return $"{cleanTitle} ({year.Value})";
            }

            return cleanTitle;
        }

        private static string GetBestSceneName(HtmlNode searchResult)
        {
            var title = WebUtility.HtmlDecode(searchResult.SelectSingleText(".//div[contains(@class, 'product-details__item-title') or contains(@class, 'item-title')]//a/@title")).Trim();
            if (!string.IsNullOrWhiteSpace(title))
            {
                return title;
            }

            title = WebUtility.HtmlDecode(searchResult.SelectSingleText(".//a/@title")).Trim();
            if (!string.IsNullOrWhiteSpace(title))
            {
                return title;
            }

            title = WebUtility.HtmlDecode(searchResult.SelectSingleText(".//a/@aria-label")).Replace("View ", string.Empty, StringComparison.OrdinalIgnoreCase).Trim();
            if (!string.IsNullOrWhiteSpace(title))
            {
                return title;
            }

            title = WebUtility.HtmlDecode(searchResult.SelectSingleText(".//div[contains(@class, 'product-details__item-title') or contains(@class, 'item-title')]/a/text()")).Trim();
            if (!string.IsNullOrWhiteSpace(title))
            {
                return title;
            }

            title = WebUtility.HtmlDecode(searchResult.SelectSingleText(".//a/text()")).Trim();
            return title;
        }

        private static string GetBestPosterUrl(HtmlNode searchResult)
        {
            var imageNodes = searchResult.SelectNodesSafe(".//img");
            foreach (var imageNode in imageNodes)
            {
                var nodeClass = imageNode.GetAttributeValue("class", string.Empty);
                if (nodeClass.IndexOf("headshot", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    continue;
                }

                foreach (var attributeName in new[] { "data-srcset", "srcset", "data-lazy-srcset", "data-src", "data-lazy-src", "src" })
                {
                    var value = imageNode.GetAttributeValue(attributeName, string.Empty).Trim();
                    if (string.IsNullOrWhiteSpace(value)
                        || value.Contains("blank", StringComparison.OrdinalIgnoreCase)
                        || value.Contains("pixel.gif", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    if (attributeName.Equals("data-srcset", StringComparison.OrdinalIgnoreCase)
                        || attributeName.Equals("srcset", StringComparison.OrdinalIgnoreCase)
                        || attributeName.Equals("data-lazy-srcset", StringComparison.OrdinalIgnoreCase))
                    {
                        var bestCandidate = GetLargestSrcSetCandidate(value);
                        if (!string.IsNullOrWhiteSpace(bestCandidate))
                        {
                            return bestCandidate;
                        }
                    }

                    return value;
                }
            }

            return string.Empty;
        }

        private static string GetLargestSrcSetCandidate(string srcSetValue)
        {
            if (string.IsNullOrWhiteSpace(srcSetValue))
            {
                return string.Empty;
            }

            var bestCandidate = string.Empty;
            var bestScore = -1d;

            foreach (var part in srcSetValue.Split(',', StringSplitOptions.RemoveEmptyEntries))
            {
                var candidate = part.Trim();
                if (string.IsNullOrWhiteSpace(candidate))
                {
                    continue;
                }

                var tokens = candidate.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (tokens.Length == 0)
                {
                    continue;
                }

                var url = tokens[0];
                if (string.IsNullOrWhiteSpace(url))
                {
                    continue;
                }

                var score = GetImageCandidateScore(candidate);
                if (score > bestScore)
                {
                    bestScore = score;
                    bestCandidate = url;
                }
            }

            return bestCandidate;
        }

        private static double GetImageCandidateScore(string candidate)
        {
            var match = Regex.Match(candidate, @"(?<size>\d+(?:\.\d+)?)\s*(?<unit>[wx])", RegexOptions.IgnoreCase);
            if (match.Success)
            {
                var size = double.Parse(match.Groups["size"].Value, CultureInfo.InvariantCulture);
                var unit = match.Groups["unit"].Value;
                return unit.Equals("w", StringComparison.OrdinalIgnoreCase) ? size : size * 1000;
            }

            if (candidate.Contains("@2x", StringComparison.OrdinalIgnoreCase)
                || candidate.Contains("@3x", StringComparison.OrdinalIgnoreCase)
                || candidate.Contains("@4x", StringComparison.OrdinalIgnoreCase))
            {
                var multiplier = Regex.Match(candidate, @"@(\d+(?:\.\d+)?)x", RegexOptions.IgnoreCase);
                if (multiplier.Success)
                {
                    return double.Parse(multiplier.Groups[1].Value, CultureInfo.InvariantCulture) * 1000;
                }
            }

            return 0d;
        }

        private static async Task<HtmlNode> GetPageData(string url, int[] siteNum, CancellationToken cancellationToken)
        {
            var data = await HTML.ElementFromURL(url, cancellationToken).ConfigureAwait(false);
            if (data == null)
            {
                return null;
            }

            if (data.SelectSingleNode("//button[@id='ageConfirmationButton']") != null)
            {
                var ageConfUrl = Helper.GetSearchBaseURL(siteNum) + "/Account/AgeConfirmation?ageConfirmationClicked=true";
                await HTTP.Request(ageConfUrl, cancellationToken).ConfigureAwait(false);
                data = await HTML.ElementFromURL(url, cancellationToken).ConfigureAwait(false);
            }

            return data;
        }
    }
}

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using System.Web;
using AdultDVDEmpire.Helpers;
using AdultDVDEmpire.Helpers.Utils;
using AdultDVDEmpire.Sites;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.Providers;
using MediaBrowser.Model.Providers;

#if __EMBY__
using MediaBrowser.Common.Net;
#else
using System.IO;
using System.Net.Http;
#endif

namespace AdultDVDEmpire.Providers
{
    public class MovieProvider : IRemoteMetadataProvider<Movie, MovieInfo>
    {
        public MovieProvider()
        {
            Database.LoadAll();
        }

        public string Name => Plugin.Instance.Name;

        public async Task<IEnumerable<RemoteSearchResult>> GetSearchResults(MovieInfo searchInfo, CancellationToken cancellationToken)
        {
            var result = new List<RemoteSearchResult>();

            Database.LoadAll();

            if (searchInfo == null)
            {
                return result;
            }

            (int[] siteNum, string siteName) site = (new int[2] { 45, 0 }, "AdultDVDEmpire");
            var defaultSiteName = Plugin.Instance?.Configuration?.DefaultSiteName ?? site.siteName;
            var parsedQuery = MovieSearchMatcher.ParseQuery(searchInfo, this.Name, defaultSiteName);

            if (string.IsNullOrWhiteSpace(parsedQuery.CleanTitle)
                && string.IsNullOrWhiteSpace(parsedQuery.DirectScenePath)
                && string.IsNullOrWhiteSpace(parsedQuery.ExplicitSceneId))
            {
                return result;
            }

            var searchDate = parsedQuery.SearchDate.HasValue
                ? parsedQuery.SearchDate.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                : string.Empty;

            Logger.Info($"searchInfo.Name: {searchInfo.Name} (Year: {searchInfo.Year?.ToString(CultureInfo.InvariantCulture) ?? "none"}, Path: {searchInfo.Path ?? "none"})");
            Logger.Info($"site: {site.siteNum[0]}:{site.siteNum[1]} ({site.siteName})");
            Logger.Info($"parsedQuery.CleanTitle: '{parsedQuery.CleanTitle}', Year: {parsedQuery.SearchYear?.ToString(CultureInfo.InvariantCulture) ?? "none"}, Date: {searchDate}, DirectPath: '{parsedQuery.DirectScenePath}', SceneId: '{parsedQuery.ExplicitSceneId}'");

            var provider = Helper.GetProviderBySiteID(site.siteNum[0]);
            if (provider != null)
            {
                Logger.Info($"provider: {provider}");

                try
                {
                    if (provider is NetworkAdultEmpire adultEmpireProvider)
                    {
                        result = await adultEmpireProvider.SearchWithQuery(site.siteNum, parsedQuery, cancellationToken).ConfigureAwait(false);
                    }
                    else
                    {
                        result = await provider.Search(site.siteNum, parsedQuery.CleanTitle, parsedQuery.SearchDate, cancellationToken).ConfigureAwait(false);
                        result = RankFallbackResults(result, parsedQuery, this.Name);
                    }

                    Logger.Info($"Provider '{provider}' returned {result?.Count ?? 0} ranked search results.");
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception e)
                {
                    Logger.Error($"Search error: \"{e}\"");

                    await Analytics.Send(
                        new AnalyticsExeption
                        {
                            Request = searchInfo.Name,
                            SiteNum = site.siteNum,
                            SearchTitle = parsedQuery.CleanTitle,
                            SearchDate = parsedQuery.SearchDate,
                            ProviderName = provider.ToString(),
                            Exception = e,
                        }, cancellationToken).ConfigureAwait(false);
                }

                if (result.Any())
                {
                    var prefix = $"{site.siteNum[0]}#{site.siteNum[1]}#";
                    foreach (var scene in result)
                    {
                        if (scene.ProviderIds.TryGetValue(this.Name, out var existingId)
                            && !existingId.StartsWith(prefix, StringComparison.Ordinal))
                        {
                            scene.ProviderIds[this.Name] = prefix + existingId;
                        }

                        scene.Name = WebUtility.HtmlDecode(scene.Name ?? string.Empty).Trim();
                        if (!scene.ProductionYear.HasValue && scene.PremiereDate.HasValue)
                        {
                            scene.ProductionYear = scene.PremiereDate.Value.Year;
                        }

                        Logger.Info($"Suggested movie: '{scene.Name}' (Year: {scene.ProductionYear?.ToString(CultureInfo.InvariantCulture) ?? "none"}, ID: {scene.ProviderIds[this.Name]}, Date: {scene.PremiereDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)})");
                    }
                }
            }

            Logger.Info($"Returning {result?.Count ?? 0} search results for '{searchInfo.Name}'");
            return result;
        }

        public async Task<MetadataResult<Movie>> GetMetadata(MovieInfo info, CancellationToken cancellationToken)
        {
            var result = new MetadataResult<Movie>
            {
                HasMetadata = false,
                Item = new Movie(),
            };

            if (info == null)
            {
                return result;
            }

            DateTime? premiereDateObj = null;
            if (info.PremiereDate.HasValue)
            {
#if __EMBY__
                premiereDateObj = info.PremiereDate.Value.DateTime;
#else
                premiereDateObj = info.PremiereDate.Value;
#endif
            }

            string[] curID = null;
            var sceneID = info.ProviderIds;
            if (sceneID.TryGetValue(this.Name, out var externalID))
            {
                curID = externalID.Split('#');
            }

            if ((!sceneID.ContainsKey(this.Name) || curID == null || curID.Length < 3) && !Plugin.Instance.Configuration.DisableAutoIdentify)
            {
                var searchResults = await this.GetSearchResults(info, cancellationToken).ConfigureAwait(false);
                if (searchResults.Any())
                {
                    var first = searchResults.First();

                    sceneID = first.ProviderIds;

                    sceneID.TryGetValue(this.Name, out externalID);
                    curID = externalID.Split('#');

                    if (first.PremiereDate.HasValue)
                    {
#if __EMBY__
                        premiereDateObj = first.PremiereDate.Value.DateTime;
#else
                        premiereDateObj = first.PremiereDate.Value;
#endif
                    }
                }
            }

            if (curID == null)
            {
                return result;
            }

            var siteNum = new int[2] { int.Parse(curID[0], CultureInfo.InvariantCulture), int.Parse(curID[1], CultureInfo.InvariantCulture) };

            var provider = Helper.GetProviderBySiteID(siteNum[0]);
            if (provider != null)
            {
                Logger.Info($"Fetching metadata for item '{info.Name}' using provider '{provider}' (SiteNum: {siteNum[0]}:{siteNum[1]}, Site ID: {string.Join("#", curID.Skip(2))})");
                Logger.Info($"AdultDVDEmpire ID: {externalID}");

                MetadataResult<BaseItem> res = null;
                try
                {
                    res = await provider.Update(siteNum, curID.Skip(2).ToArray(), cancellationToken).ConfigureAwait(false);
                }
                catch (Exception e)
                {
                    Logger.Error($"Update error: \"{e}\"");

                    await Analytics.Send(
                        new AnalyticsExeption
                        {
                            Request = string.Join("#", curID.Skip(2)),
                            SiteNum = siteNum,
                            SearchTitle = info.Name,
                            SearchDate = premiereDateObj,
                            ProviderName = provider.ToString(),
                            Exception = e,
                        }, cancellationToken).ConfigureAwait(false);
                }

                if (res != null)
                {
                    result.HasMetadata = true;
                    result.Item = (Movie)res.Item;
                    result.People = res.People;
                    Logger.Info($"Scraper '{provider}' returned {result.People?.Count ?? 0} actor(s) for '{info.Name}'.");
                }

                if (result.HasMetadata)
                {
                    result.Item.OfficialRating = "XXX";
                    result.Item.ProviderIds.Update(this.Name, sceneID[this.Name]);

                    result.Item.Name = HttpUtility.HtmlDecode(result.Item.Name).Trim();

                    if (!string.IsNullOrEmpty(result.Item.Overview))
                    {
                        result.Item.Overview = HttpUtility.HtmlDecode(result.Item.Overview).Trim();
                    }

                    result.Item.AddStudio(Helper.GetSearchSiteName(siteNum));
                    var newStudios = new List<string>();
                    foreach (var studio in result.Item.Studios)
                    {
                        var studioName = studio.Trim();

                        if (studioName.All(char.IsLower))
                        {
                            studioName = CultureInfo.InvariantCulture.TextInfo.ToTitleCase(studioName);
                        }

                        if (!newStudios.Contains(studioName, StringComparer.OrdinalIgnoreCase))
                        {
                            newStudios.Add(studioName);
                        }
                    }

                    result.Item.Studios = newStudios.ToArray();

                    if (!result.Item.PremiereDate.HasValue)
                    {
                        result.Item.PremiereDate = premiereDateObj;
                    }

                    if (result.Item.PremiereDate.HasValue)
                    {
                        result.Item.ProductionYear = result.Item.PremiereDate.Value.Year;
                    }

                    if (result.People != null && result.People.Any())
                    {
                        var actorCountBeforeCleanup = result.People.Count;
                        result.People = Actors.Cleanup(result);
                        Logger.Info($"Actor cleanup for '{result.Item.Name}' changed {actorCountBeforeCleanup} actor(s) to {result.People.Count} actor(s).");
                    }

                    if (result.Item.Genres != null && result.Item.Genres.Any())
                    {
                        result.Item.Genres = Genres.Cleanup(result.Item.Genres, result.Item.Name, result.People);
                    }

                    if (!string.IsNullOrEmpty(result.Item.ExternalId))
                    {
                        result.Item.ProviderIds.Update(this.Name + "URL", result.Item.ExternalId);
                    }
                }
            }

            return result;
        }

#if __EMBY__
        public Task<HttpResponseInfo> GetImageResponse(string url, CancellationToken cancellationToken)
#else
        public Task<HttpResponseMessage> GetImageResponse(string url, CancellationToken cancellationToken)
#endif
        {
            return Helper.GetImageResponse(url, cancellationToken);
        }

        private static List<RemoteSearchResult> RankFallbackResults(List<RemoteSearchResult> rawResults, MovieSearchMatcher.ParsedMovieQuery query, string providerName)
        {
            if (rawResults == null || rawResults.Count <= 1)
            {
                return rawResults ?? new List<RemoteSearchResult>();
            }

            var map = new Dictionary<MovieSearchMatcher.MovieSearchCandidate, RemoteSearchResult>();
            var candidates = new List<MovieSearchMatcher.MovieSearchCandidate>(rawResults.Count);
            for (var i = 0; i < rawResults.Count; i++)
            {
                var item = rawResults[i];
                item.ProviderIds.TryGetValue(providerName, out var sceneId);

                DateTime? premiereDate = null;
                if (item.PremiereDate.HasValue)
                {
#if __EMBY__
                    premiereDate = item.PremiereDate.Value.DateTime;
#else
                    premiereDate = item.PremiereDate.Value;
#endif
                }

                var candidate = new MovieSearchMatcher.MovieSearchCandidate
                {
                    SceneId = sceneId ?? i.ToString(CultureInfo.InvariantCulture),
                    RawPath = "/" + (sceneId ?? i.ToString(CultureInfo.InvariantCulture)),
                    Title = WebUtility.HtmlDecode(item.Name ?? string.Empty).Trim(),
                    PremiereDate = premiereDate,
                    ProductionYear = item.ProductionYear ?? premiereDate?.Year,
                    SiteRank = i,
                };

                candidates.Add(candidate);
                map[candidate] = item;
            }

            var ranked = MovieSearchMatcher.RankCandidates(candidates, query);
            return ranked.Where(c => map.ContainsKey(c)).Select(c => map[c]).ToList();
        }
    }
}

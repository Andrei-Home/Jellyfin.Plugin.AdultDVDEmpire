using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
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
        public async Task<List<RemoteSearchResult>> Search(int[] siteNum, string searchTitle, DateTime? searchDate, CancellationToken cancellationToken)
        {
            var result = new List<RemoteSearchResult>();
            if (siteNum == null)
            {
                return result;
            }

            var searchTitleSplit = searchTitle.Split(' ');
            if (int.TryParse(searchTitleSplit.First(), out var id) && id > 100)
            {
                searchTitle = string.Join(" ", searchTitleSplit.Skip(1));
                var sceneURL = new Uri(Helper.GetSearchBaseURL(siteNum) + $"/{searchTitleSplit.First()}");
                var sceneID = new List<string> { Helper.Encode(sceneURL.AbsolutePath) };

                var searchResult = await Helper.GetSearchResultsFromUpdate(this, siteNum, sceneID.ToArray(), searchDate, cancellationToken).ConfigureAwait(false);
                if (searchResult.Any())
                {
                    result.AddRange(searchResult);

                    return result;
                }
            }

            if (string.IsNullOrEmpty(searchTitle))
            {
                return result;
            }

            var url = Helper.GetSearchSearchURL(siteNum) + Uri.EscapeDataString(searchTitle);
            var data = await GetPageData(url, siteNum, cancellationToken).ConfigureAwait(false);

            var searchResults = data.SelectNodesSafe("//div[contains(@class, 'product-card')]");
            foreach (var searchResult in searchResults)
            {
                var href = searchResult.SelectSingleText(".//a/@href").Trim();
                if (string.IsNullOrEmpty(href))
                {
                    continue;
                }

                var sceneURL = new Uri(Helper.GetSearchBaseURL(siteNum) + href);
                string curID = Helper.Encode(sceneURL.AbsolutePath);

                string sceneName = searchResult.SelectSingleText(".//div[contains(@class, 'product-details__item-title') or contains(@class, 'item-title')]/a/text()").Trim();
                if (string.IsNullOrEmpty(sceneName))
                {
                    sceneName = searchResult.SelectSingleText(".//a/@title").Trim();
                }

                if (string.IsNullOrEmpty(sceneName))
                {
                    sceneName = searchResult.SelectSingleText(".//a/@aria-label").Replace("View ", string.Empty).Trim();
                }

                string posterURL = GetBestPosterUrl(searchResult);

                var res = new RemoteSearchResult
                {
                    ProviderIds = { { Plugin.Instance.Name, curID } },
                    Name = sceneName,
                    ImageUrl = posterURL,
                };

                result.Add(res);
            }

            return result;
        }

        public async Task<MetadataResult<BaseItem>> Update(int[] siteNum, string[] sceneID, CancellationToken cancellationToken)
        {
            var result = new MetadataResult<BaseItem>()
            {
                Item = new Movie(),
            };

            var people = new List<PersonInfo>();

            if (sceneID == null)
            {
                return result;
            }

            string sceneURL = Helper.Decode(sceneID[0]);

            if (!sceneURL.StartsWith("http", StringComparison.OrdinalIgnoreCase))
            {
                sceneURL = Helper.GetSearchBaseURL(siteNum) + sceneURL;
            }

            var sceneData = await GetPageData(sceneURL, siteNum, cancellationToken).ConfigureAwait(false);
            if (sceneData == null)
            {
                Logger.Warning($"Adult DVD Empire returned no HTML for '{sceneURL}'.");
                return result;
            }

            result.Item.ExternalId = sceneURL;

            string movieName = sceneData.SelectSingleText("//h1[contains(@class, 'title')]/text()").Trim();
            if (string.IsNullOrEmpty(movieName))
            {
                movieName = sceneData.SelectSingleText("//h1/text()").Trim();
            }

            result.Item.Name = movieName;

            string overview = sceneData.SelectSingleText("//div[contains(@class, 'synopsis-content')]//p/text()").Trim();
            if (string.IsNullOrEmpty(overview))
            {
                overview = sceneData.SelectSingleText("//h4[contains(@class, 'synopsis')]/text()").Trim();
            }

            result.Item.Overview = overview;

            var studioName = sceneData.SelectSingleText("//a[contains(@href, '/studio/') or @Label='Studio']/text()").Trim();
            if (!string.IsNullOrEmpty(studioName))
            {
                result.Item.AddStudio(studioName);
            }

            var sceneDate = sceneData.SelectSingleText("//small[contains(text(), 'Released')]/following-sibling::text()").Trim();
            if (string.IsNullOrEmpty(sceneDate))
            {
                sceneDate = sceneData.SelectSingleText("//li[small[contains(text(), 'Released')]]/text()").Trim();
            }

            if (DateTime.TryParseExact(sceneDate, "MMM dd yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var sceneDateObj))
            {
                result.Item.PremiereDate = sceneDateObj;
            }

            var genreNode = sceneData.SelectNodesSafe("//a[contains(@href, '/category/') or @Label='Category']");
            var addedGenres = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var genreLink in genreNode)
            {
                var genreName = genreLink.InnerText.Trim();
                if (!string.IsNullOrEmpty(genreName) && addedGenres.Add(genreName))
                {
                    result.Item.AddGenre(genreName);
                }
            }

            var actorsNode = sceneData.SelectNodesSafe("//strong[contains(., 'Starring:')]/parent::*//a[contains(@href, '/performer/') or contains(@href, '-pornstars.html')]");
            if (actorsNode == null || actorsNode.Count == 0)
            {
                actorsNode = sceneData.SelectNodesSafe("//a[contains(@href, '/performer/') or contains(@href, '-pornstars.html') or @Label='Performer' or @Label='Performers - detail' or contains(@class, 'PerformerName')]");
            }

            var addedActors = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var actorLink in actorsNode)
            {
                string actorName = actorLink.InnerText.Trim(),
                    actorPhoto = actorLink.SelectSingleText(".//img/@src").Trim();

                if (string.IsNullOrEmpty(actorName) || !addedActors.Add(actorName))
                {
                    continue;
                }

                var res = new PersonInfo
                {
                    Name = actorName,
                };

                if (!string.IsNullOrEmpty(actorPhoto))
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

        private static string GetBestPosterUrl(HtmlNode searchResult)
        {
            var imageNode = searchResult.SelectSingleNode(".//img");
            if (imageNode == null)
            {
                return string.Empty;
            }

            foreach (var attributeName in new[] { "data-srcset", "srcset", "data-src", "src" })
            {
                var value = imageNode.GetAttributeValue(attributeName, string.Empty).Trim();
                if (string.IsNullOrWhiteSpace(value) || value.Contains("blank", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (attributeName.Equals("data-srcset", StringComparison.OrdinalIgnoreCase) || attributeName.Equals("srcset", StringComparison.OrdinalIgnoreCase))
                {
                    var candidate = value.Split(',').Select(part => part.Trim()).Where(part => !string.IsNullOrWhiteSpace(part)).Select(part => part.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()).FirstOrDefault(url => !string.IsNullOrWhiteSpace(url));
                    if (!string.IsNullOrWhiteSpace(candidate))
                    {
                        return candidate;
                    }
                }

                return value;
            }

            return string.Empty;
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

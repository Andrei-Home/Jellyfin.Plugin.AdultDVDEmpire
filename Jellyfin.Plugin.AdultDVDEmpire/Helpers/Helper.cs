using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using AdultDVDEmpire.Helpers.Utils;
using AdultDVDEmpire.Sites;
using MediaBrowser.Model.Entities;
using MediaBrowser.Model.Providers;

#if __EMBY__
using MediaBrowser.Common.Net;
#else
using System.Net.Http;
#endif

namespace AdultDVDEmpire.Helpers
{
    internal static class Helper
    {
        public static string BaseURL { get; set; } = "https://www.adultdvdempire.com";

        public static string SearchURL { get; set; } = "https://www.adultdvdempire.com/allsearch/search?q=";

        public static string GetSearchSiteName(int[] siteNum)
        {
            return "AdultDVDEmpire";
        }

        public static string GetSearchBaseURL(int[] siteNum)
        {
            return BaseURL;
        }

        public static string GetSearchSearchURL(int[] siteNum)
        {
            if (!string.IsNullOrEmpty(Plugin.Instance.Configuration.SearchURL))
            {
                return Plugin.Instance.Configuration.SearchURL;
            }

            return SearchURL;
        }

        public static string Encode(string text)
            => Base58.EncodePlain(Encoding.UTF8.GetBytes(text));

        public static string Decode(string base64Text)
            => Encoding.UTF8.GetString(Base58.DecodePlain(base64Text) ?? Array.Empty<byte>());

        public static (int[] siteNum, string siteName) GetSiteFromTitle(string title)
        {
            return (new int[2] { 45, 0 }, "AdultDVDEmpire");
        }

        public static string GetClearTitle(string title, string siteName = "")
        {
            if (string.IsNullOrEmpty(title))
            {
                return title;
            }

            string clearName = System.Net.WebUtility.HtmlDecode(title);
            clearName = CultureInfo.InvariantCulture.TextInfo.ToTitleCase(clearName);

            clearName = clearName.Replace(".com", string.Empty, StringComparison.OrdinalIgnoreCase);

            if (!string.IsNullOrEmpty(siteName))
            {
                var sitePattern = Regex.Escape(siteName);
                clearName = Regex.Replace(clearName, @"\b" + sitePattern + @"\b", string.Empty, RegexOptions.IgnoreCase);
            }

            clearName = Regex.Replace(clearName, @"\bAdult\s+DVD\s+Empire\b|\bAdult\s+Empire\b|\bAdultEmpire\b", string.Empty, RegexOptions.IgnoreCase);

            clearName = Regex.Replace(clearName, @"[^a-zA-Z0-9 ']", " ");

            clearName = string.Join(" ", clearName.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));

            return clearName;
        }

        public static (string searchTitle, DateTime? searchDateObj) GetDateFromTitle(string title)
        {
            string searchDate,
                   searchTitle = title;
            var regExRules = new Dictionary<string, string>
            {
                { @"\b[0-9]{4} [0-9]{2} [0-9]{2}\b", "yyyy MM dd" },
                { @"\b[0-9]{2} [0-9]{2} [0-9]{2}\b", "yy MM dd" },
            };
            var searchData = (searchTitle, default(DateTime?));

            foreach (var regExRule in regExRules)
            {
                var regEx = Regex.Match(searchTitle, regExRule.Key);
                if (regEx.Groups.Count > 0)
                {
                    if (DateTime.TryParseExact(regEx.Groups[0].Value, regExRule.Value, CultureInfo.InvariantCulture, DateTimeStyles.None, out var searchDateObj))
                    {
                        searchDate = searchDateObj.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                        searchTitle = Regex.Replace(searchTitle, regExRule.Key, string.Empty).Trim();

                        searchTitle = string.Join(" ", searchTitle.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));

                        searchData = (searchTitle, searchDateObj);
                        break;
                    }
                }
            }

            return searchData;
        }

        public static string ReplaceAbbrieviation(string title)
        {
            if (string.IsNullOrEmpty(title))
            {
                return string.Empty;
            }

            if (Database.SiteList.Abbrieviations == null)
            {
                Database.LoadAll();
            }

            var newTitle = title + " ";

            if (Database.SiteList.Abbrieviations != null)
            {
                foreach (var abbrieviation in Database.SiteList.Abbrieviations)
                {
                    if (string.IsNullOrEmpty(abbrieviation.Key))
                    {
                        continue;
                    }

                    var regex = new Regex(abbrieviation.Key + " ", RegexOptions.IgnoreCase);
                    if (regex.IsMatch(newTitle))
                    {
                        newTitle = regex.Replace(newTitle, (abbrieviation.Value ?? string.Empty) + " ", 1);
                        break;
                    }
                }
            }

            newTitle = newTitle.Trim();

            return newTitle;
        }

        public static IProviderBase GetProviderBySiteID(int siteID)
        {
            return new NetworkAdultEmpire();
        }

        public static async Task<List<RemoteSearchResult>> GetSearchResultsFromUpdate(IProviderBase provider, int[] siteNum, string[] sceneID, DateTime? searchDate, CancellationToken cancellationToken)
        {
            var result = new List<RemoteSearchResult>();

            var sceneData = await provider.Update(siteNum, sceneID, cancellationToken).ConfigureAwait(false);
            if (!string.IsNullOrEmpty(sceneData.Item.Name)
                && !string.Equals(sceneData.Item.Name, "Unknown Title", StringComparison.OrdinalIgnoreCase))
            {
                sceneData.Item.ProviderIds[Plugin.Instance.Name] = string.Join("#", sceneID);
                var posters = (await provider.GetImages(siteNum, sceneID, sceneData.Item, cancellationToken).ConfigureAwait(false)).Where(o => o.Type == ImageType.Primary);

                var res = new RemoteSearchResult
                {
                    ProviderIds = sceneData.Item.ProviderIds,
                    Name = sceneData.Item.Name,
                    PremiereDate = sceneData.Item.PremiereDate,
                    ProductionYear = sceneData.Item.PremiereDate?.Year,
                };

                if (searchDate.HasValue && !res.PremiereDate.HasValue)
                {
                    res.PremiereDate = searchDate.Value;
                    res.ProductionYear = searchDate.Value.Year;
                }

                if (!string.IsNullOrEmpty(sceneData.Item.OriginalTitle)
                    && !sceneData.Item.Name.StartsWith(sceneData.Item.OriginalTitle, StringComparison.OrdinalIgnoreCase))
                {
                    res.Name = $"{sceneData.Item.OriginalTitle} {sceneData.Item.Name}";
                }

                if (posters.Any())
                {
                    res.ImageUrl = posters.First().Url;
                }

                result.Add(res);
            }

            return result;
        }

        public static string GetSiteNameFromTitle(string searchTitle)
        {
            return $"AdultDVDEmpire {GetClearTitle(searchTitle, string.Empty)}";
        }

        public static byte[] ConvertFromBase64String(string input)
        {
            if (string.IsNullOrWhiteSpace(input))
            {
                return null;
            }

            try
            {
                var working = input.Replace('-', '+').Replace('_', '/');
                while (working.Length % 4 != 0)
                {
                    working += '=';
                }

                return Convert.FromBase64String(working);
            }
            catch (Exception)
            {
                return null;
            }
        }

#if __EMBY__
        public static Task<HttpResponseInfo> GetImageResponse(string url, CancellationToken cancellationToken)
        {
            return Plugin.Http.GetResponse(new HttpRequestOptions
            {
                CancellationToken = cancellationToken,
                Url = url,
                EnableDefaultUserAgent = false,
                UserAgent = HTTP.GetUserAgent(),
            });
        }
#else
        public static Task<HttpResponseMessage> GetImageResponse(string url, CancellationToken cancellationToken)
        {
            var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.TryAddWithoutValidation("User-Agent", HTTP.GetUserAgent());

            return Plugin.Http.CreateClient().SendAsync(request, cancellationToken);
        }
#endif

        public static DateTime GetLinkerTime(Assembly assembly)
        {
            const string BuildVersionMetadataPrefix = "+build";

            var attribute = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>();
            if (attribute?.InformationalVersion != null)
            {
                var value = attribute.InformationalVersion;
                var index = value.IndexOf(BuildVersionMetadataPrefix);
                if (index > 0)
                {
                    value = value.Substring(index + BuildVersionMetadataPrefix.Length);
                    return DateTime.ParseExact(value, "yyyy-MM-ddTHH:mm:ss:fffZ", CultureInfo.InvariantCulture);
                }
            }

            return default;
        }
    }
}

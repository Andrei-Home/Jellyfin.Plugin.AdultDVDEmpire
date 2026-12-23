using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using MediaBrowser.Controller.Providers;

namespace AdultDVDEmpire.Helpers.Utils
{
    internal static class MovieSearchMatcher
    {
        private static readonly HashSet<string> TechnicalNoiseTokens = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "2160p",
            "1080p",
            "1080i",
            "720p",
            "576p",
            "540p",
            "480p",
            "360p",
            "4k",
            "uhd",
            "fhd",
            "hdrip",
            "webrip",
            "webdl",
            "bluray",
            "bdrip",
            "brrip",
            "dvdrip",
            "dvdscr",
            "hdtv",
            "pdtv",
            "x264",
            "x265",
            "h264",
            "h265",
            "hevc",
            "avc",
            "xvid",
            "divx",
            "aac",
            "ac3",
            "eac3",
            "dts",
            "mp4",
            "mkv",
            "avi",
            "wmv",
            "m4v",
            "mov",
            "xxx",
            "rq",
            "kleenex",
            "ktr",
            "vsex",
            "xcite",
            "gagball",
        };

        private static readonly HashSet<string> StopWords = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "a",
            "an",
            "the",
            "and",
            "of",
            "in",
            "on",
            "at",
            "to",
            "for",
            "with",
            "by",
            "from",
        };

        private static readonly HashSet<string> GenericFileNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "movie",
            "video",
            "feature",
            "full",
            "scene",
            "disc1",
            "disc2",
            "cd1",
            "cd2",
            "dvd",
            "stream",
        };

        private static readonly Dictionary<string, string> RomanSequelMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "ii", "2" },
            { "iii", "3" },
            { "iv", "4" },
            { "vi", "6" },
            { "vii", "7" },
            { "viii", "8" },
            { "ix", "9" },
            { "xi", "11" },
            { "xii", "12" },
        };

        public enum MatchConfidence
        {
            Low = 0,
            Medium = 1,
            High = 2,
            Exact = 3,
        }

        public static ParsedMovieQuery ParseQuery(MovieInfo searchInfo, string providerName, string defaultSiteName)
        {
            var parsed = new ParsedMovieQuery();
            if (searchInfo == null)
            {
                return parsed;
            }

            // 1. Check explicit ProviderIds from manual Identify dialog or item metadata.
            if (searchInfo.ProviderIds != null)
            {
                if (!string.IsNullOrWhiteSpace(providerName)
                    && searchInfo.ProviderIds.TryGetValue(providerName + "URL", out var providerUrl)
                    && !string.IsNullOrWhiteSpace(providerUrl))
                {
                    var extractedUrlPath = TryExtractAdultEmpirePath(providerUrl);
                    if (!string.IsNullOrEmpty(extractedUrlPath))
                    {
                        parsed.DirectScenePath = extractedUrlPath;
                    }
                }

                if (string.IsNullOrEmpty(parsed.DirectScenePath)
                    && !string.IsNullOrWhiteSpace(providerName)
                    && searchInfo.ProviderIds.TryGetValue(providerName, out var externalId)
                    && !string.IsNullOrWhiteSpace(externalId))
                {
                    parsed.DirectScenePath = ResolveDirectPathFromExternalId(externalId.Trim());
                }
            }

            // 2. Select raw query text (incorporating file path when configured or when Name is empty).
            var rawInput = searchInfo.Name?.Trim() ?? string.Empty;
            if ((Plugin.Instance?.Configuration?.UseFilePath == true || string.IsNullOrWhiteSpace(rawInput))
                && !string.IsNullOrWhiteSpace(searchInfo.Path))
            {
                var pathCandidate = ExtractTitleFromFilePath(searchInfo.Path);
                if (!string.IsNullOrWhiteSpace(pathCandidate))
                {
                    rawInput = pathCandidate;
                }
            }

            parsed.RawInput = rawInput;

            DateTime? fallbackDate = null;
            if (searchInfo.PremiereDate.HasValue)
            {
#if __EMBY__
                fallbackDate = searchInfo.PremiereDate.Value.DateTime;
#else
                fallbackDate = searchInfo.PremiereDate.Value;
#endif
            }

            var working = WebUtility.HtmlDecode(rawInput);

            // 3. Extract direct AdultDVDEmpire URL from raw input before stripping punctuation.
            var urlInText = TryExtractAdultEmpirePath(working);
            if (!string.IsNullOrEmpty(urlInText))
            {
                if (string.IsNullOrEmpty(parsed.DirectScenePath))
                {
                    parsed.DirectScenePath = urlInText;
                }

                working = Regex.Replace(working, @"https?://[^\s]+", " ", RegexOptions.IgnoreCase);
            }

            working = Helper.ReplaceAbbrieviation(working);

            // 4. Strip provider / site prefixes ("Adult Empire", "AdultDVDEmpire", "Adult DVD Empire", DefaultSiteName).
            working = StripSitePrefixes(working, defaultSiteName);

            // 5. Extract full release date (YYYY-MM-DD, YYYY.MM.DD, YY.MM.DD, MM-DD-YYYY, etc.) before punctuation removal.
            var dateExtraction = ExtractDateFromRawText(working);
            working = dateExtraction.remainingText;
            parsed.SearchDate = dateExtraction.date ?? fallbackDate;

            // 6. Extract bracketed metadata tags [1080p], [ADE-123456], (2005), [2005], etc.
            var yearFromBrackets = ExtractYearAndCleanBrackets(ref working);

            // 7. Split dash-separated segments ("Adult Empire - 1719053 - Scene Title" or "Studio - Title").
            var rawSegments = Regex.Split(working, @"\s+[-–—]\s+")
                .Select(CleanTitleSegment)
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .ToList();

            // Check if any segment (or the entire input) is an explicit numeric AdultDVDEmpire item ID.
            if (rawSegments.Count == 1 && Regex.IsMatch(rawSegments[0], @"^\d{3,10}$"))
            {
                var numericVal = int.Parse(rawSegments[0], CultureInfo.InvariantCulture);
                if (!IsLikelyReleaseYear(numericVal) || searchInfo.Year == null)
                {
                    parsed.ExplicitSceneId = rawSegments[0];
                }
            }
            else if (rawSegments.Count >= 2)
            {
                for (var i = 0; i < rawSegments.Count; i++)
                {
                    if (Regex.IsMatch(rawSegments[i], @"^\d{5,10}$"))
                    {
                        parsed.ExplicitSceneId = rawSegments[i];
                        rawSegments.RemoveAt(i);
                        break;
                    }
                }
            }

            foreach (var seg in rawSegments)
            {
                var cleanedSeg = StripSitePrefixes(seg, defaultSiteName);
                cleanedSeg = CleanTitleSegment(cleanedSeg);
                if (!string.IsNullOrWhiteSpace(cleanedSeg))
                {
                    parsed.Segments.Add(cleanedSeg);
                }
            }

            var combinedTitle = parsed.Segments.Count > 0
                ? string.Join(" ", parsed.Segments)
                : CleanTitleSegment(working);

            // 8. Check for trailing standalone 4-digit year (e.g., "Pirates 2005") when preceded by title words.
            int? trailingYear = null;
            var trailingYearMatch = Regex.Match(combinedTitle, @"^(?<prefix>.+?)\s+(?<year>(?:19[7-9]\d|20[0-3]\d))$");
            if (trailingYearMatch.Success)
            {
                var prefix = CollapseWhitespace(trailingYearMatch.Groups["prefix"].Value);
                var candidateYear = int.Parse(trailingYearMatch.Groups["year"].Value, CultureInfo.InvariantCulture);
                if (!string.IsNullOrWhiteSpace(prefix)
                    && IsLikelyReleaseYear(candidateYear)
                    && !Regex.IsMatch(prefix, @"\b(?:part|vol|volume|episode|scene|no)\s*$", RegexOptions.IgnoreCase))
                {
                    trailingYear = candidateYear;
                    combinedTitle = prefix;

                    if (parsed.Segments.Count > 0)
                    {
                        var lastIdx = parsed.Segments.Count - 1;
                        var segMatch = Regex.Match(parsed.Segments[lastIdx], @"^(?<prefix>.+?)\s+(?:19[7-9]\d|20[0-3]\d)$");
                        if (segMatch.Success)
                        {
                            parsed.Segments[lastIdx] = CollapseWhitespace(segMatch.Groups["prefix"].Value);
                        }
                        else if (Regex.IsMatch(parsed.Segments[lastIdx], @"^(?:19[7-9]\d|20[0-3]\d)$"))
                        {
                            parsed.Segments.RemoveAt(lastIdx);
                        }
                    }
                }
            }

            parsed.SearchYear = parsed.SearchDate?.Year ?? yearFromBrackets ?? trailingYear ?? searchInfo.Year;
            parsed.CleanTitle = CollapseWhitespace(combinedTitle);

            return parsed;
        }

        public static List<MovieSearchCandidate> DeduplicateCandidates(IEnumerable<MovieSearchCandidate> candidates)
        {
            var kept = new List<MovieSearchCandidate>();
            if (candidates == null)
            {
                return kept;
            }

            foreach (var candidate in candidates)
            {
                if (candidate == null || IsNonMovieProductPath(candidate.RawPath))
                {
                    continue;
                }

                var normalizedPath = NormalizePathKey(candidate.RawPath);
                if (!string.IsNullOrEmpty(candidate.Title))
                {
                    candidate.AlternateTitles.Add(candidate.Title);
                }

                if (!string.IsNullOrEmpty(normalizedPath))
                {
                    candidate.AlternatePaths.Add(normalizedPath);
                }

                MovieSearchCandidate existing = null;
                for (var i = 0; i < kept.Count; i++)
                {
                    if (AreSameMovieAcrossFormats(kept[i], candidate, normalizedPath))
                    {
                        existing = kept[i];
                        break;
                    }
                }

                if (existing == null)
                {
                    kept.Add(candidate);
                }
                else
                {
                    MergeDuplicateCandidate(existing, candidate);
                }
            }

            return kept;
        }

        public static List<MovieSearchCandidate> RankCandidates(IEnumerable<MovieSearchCandidate> candidates, ParsedMovieQuery query)
        {
            var deduplicated = DeduplicateCandidates(candidates);
            if (deduplicated.Count == 0)
            {
                return deduplicated;
            }

            foreach (var candidate in deduplicated)
            {
                candidate.Score = ScoreCandidate(candidate, query);
            }

            var ordered = deduplicated
                .OrderByDescending(c => c.Score)
                .ThenBy(c => c.SiteRank)
                .ThenByDescending(c => c.FormatPriority)
                .ToList();

            // When multiple queries ran, prune extreme low-score noise if strong matches exist.
            var topScore = ordered[0].Score;
            if (topScore >= 75.0 && ordered.Count > 10)
            {
                ordered = ordered
                    .Where((c, idx) => idx < 10 || c.Score >= 25.0)
                    .ToList();
            }

            return ordered;
        }

        public static double ScoreCandidate(MovieSearchCandidate candidate, ParsedMovieQuery query)
        {
            if (candidate == null || query == null)
            {
                return 0d;
            }

            if (candidate.IsDirectMatch)
            {
                return 1000d;
            }

            if (!string.IsNullOrEmpty(query.DirectScenePath)
                && string.Equals(NormalizePathKey(candidate.RawPath), NormalizePathKey(query.DirectScenePath), StringComparison.OrdinalIgnoreCase))
            {
                return 1000d;
            }

            if (!string.IsNullOrEmpty(query.ExplicitSceneId)
                && PathContainsSceneId(candidate.RawPath, query.ExplicitSceneId))
            {
                return 950d;
            }

            var queryNorm = NormalizeForComparison(query.CleanTitle);
            var queryTokens = Tokenize(queryNorm);

            // 1. Evaluate Studio & Performer matches and find tokens explained by them.
            var studioBonus = 0d;
            var explainedTokens = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (!string.IsNullOrWhiteSpace(candidate.Studio))
            {
                var studioTokens = Tokenize(NormalizeForComparison(candidate.Studio));
                if (studioTokens.Count > 0 && ContainsAllTokens(queryTokens, studioTokens))
                {
                    studioBonus = 18d;
                    foreach (var st in studioTokens)
                    {
                        explainedTokens.Add(st);
                    }
                }
            }

            var performerBonus = 0d;
            var matchedPerformerCount = 0;
            foreach (var performer in candidate.Performers)
            {
                var perfTokens = Tokenize(NormalizeForComparison(performer));
                if (perfTokens.Count >= 2 && ContainsAllTokens(queryTokens, perfTokens))
                {
                    matchedPerformerCount++;
                    foreach (var pt in perfTokens)
                    {
                        explainedTokens.Add(pt);
                    }
                }
            }

            if (matchedPerformerCount > 0)
            {
                performerBonus = Math.Min(35d, 20d + ((matchedPerformerCount - 1) * 10d));
            }

            // Build candidate query representations: full query, residual query (without studio/performer tokens), and segments.
            var queryVariants = new List<(string norm, List<string> tokens, double weight)>();
            if (queryTokens.Count > 0)
            {
                queryVariants.Add((queryNorm, queryTokens, 1.0));
            }

            if (explainedTokens.Count > 0)
            {
                var residualTokens = queryTokens.Where(t => !explainedTokens.Contains(t)).ToList();
                if (residualTokens.Count > 0)
                {
                    queryVariants.Add((string.Join(" ", residualTokens), residualTokens, 1.0));
                }
            }

            if (query.Segments.Count >= 2)
            {
                foreach (var seg in query.Segments)
                {
                    var segNorm = NormalizeForComparison(seg);
                    var segTokens = Tokenize(segNorm);
                    if (segTokens.Count > 0 && !string.Equals(segNorm, queryNorm, StringComparison.Ordinal))
                    {
                        // Only treat a single segment as a full title query with slight discount unless other segments were explained.
                        var otherTokens = queryTokens.Where(t => !segTokens.Contains(t)).ToList();
                        var unexplainedOthers = otherTokens.Count(t => !explainedTokens.Contains(t));
                        var segWeight = unexplainedOthers == 0 ? 1.0 : Math.Max(0.76, 0.92 - (0.04 * unexplainedOthers));
                        queryVariants.Add((segNorm, segTokens, segWeight));
                    }
                }
            }

            // Build title representations for the candidate (primary title, alternate format titles, base title before subtitle).
            var titleVariants = BuildCandidateTitleVariants(candidate);

            var bestTitleScore = 0d;
            if (queryVariants.Count > 0 && titleVariants.Count > 0)
            {
                foreach (var qv in queryVariants)
                {
                    foreach (var tv in titleVariants)
                    {
                        var pairScore = ComputeTitlePairScore(qv.norm, qv.tokens, tv.norm, tv.tokens) * qv.weight * tv.weight;
                        if (pairScore > bestTitleScore)
                        {
                            bestTitleScore = pairScore;
                        }
                    }
                }
            }
            else if (matchedPerformerCount > 0 && queryTokens.Count > 0 && queryTokens.All(t => explainedTokens.Contains(t)))
            {
                // Pure performer search (e.g., "Adult Empire - 2005-09-26 - Jesse Jane").
                bestTitleScore = 60d;
            }

            if (matchedPerformerCount > 0 && queryTokens.Count > 0 && queryTokens.All(t => explainedTokens.Contains(t)))
            {
                bestTitleScore = Math.Max(bestTitleScore, 60d);
            }

            // 2. Date & Year alignment score.
            var dateYearScore = ComputeDateAndYearScore(candidate, query);

            // 3. AdultDVDEmpire native search engine rank tie-breaker (max +6 points, gentle decay).
            var siteRelevanceBonus = Math.Max(0d, 6.0 - (candidate.SiteRank * 0.15));

            // 4. Slight preference for VOD / rich metadata entry when everything else ties.
            var formatBonus = candidate.FormatPriority * 0.25;

            return bestTitleScore + studioBonus + performerBonus + dateYearScore + siteRelevanceBonus + formatBonus;
        }

        public static MatchConfidence GetConfidence(double score)
        {
            if (score >= 900d)
            {
                return MatchConfidence.Exact;
            }

            if (score >= 115d)
            {
                return MatchConfidence.High;
            }

            return score >= 80d ? MatchConfidence.Medium : MatchConfidence.Low;
        }

        public static bool HasExactTitleMatch(MovieSearchCandidate candidate, ParsedMovieQuery query)
        {
            if (candidate == null || query == null || string.IsNullOrWhiteSpace(query.CleanTitle))
            {
                return false;
            }

            var queryNorm = NormalizeForComparison(query.CleanTitle);
            return BuildCandidateTitleVariants(candidate)
                .Any(variant => string.Equals(queryNorm, variant.norm, StringComparison.Ordinal));
        }

        public static string BuildMatchSummary(MovieSearchCandidate candidate, ParsedMovieQuery query, int rank, bool ambiguousTopMatch)
        {
            var reasons = new List<string>();
            var queryPath = NormalizePathKey(query.DirectScenePath);
            if (!string.IsNullOrEmpty(queryPath)
                && string.Equals(queryPath, NormalizePathKey(candidate.RawPath), StringComparison.OrdinalIgnoreCase))
            {
                reasons.Add("direct URL");
            }
            else if (!string.IsNullOrEmpty(query.ExplicitSceneId)
                && PathContainsSceneId(candidate.RawPath, query.ExplicitSceneId))
            {
                reasons.Add("scene ID");
            }

            var queryNorm = NormalizeForComparison(query.CleanTitle);
            if (!string.IsNullOrEmpty(queryNorm))
            {
                var queryTokens = Tokenize(queryNorm);
                var titleMatch = HasExactTitleMatch(candidate, query);
                if (titleMatch)
                {
                    reasons.Add("exact title");
                }
                else if (BuildCandidateTitleVariants(candidate)
                    .Any(variant => ComputeTitlePairScore(queryNorm, queryTokens, variant.norm, variant.tokens) >= 70d))
                {
                    reasons.Add("title similarity");
                }

                if (!string.IsNullOrWhiteSpace(candidate.Studio)
                    && ContainsAllTokens(queryTokens, Tokenize(NormalizeForComparison(candidate.Studio))))
                {
                    reasons.Add("studio");
                }

                if (candidate.Performers.Any(performer =>
                    Tokenize(NormalizeForComparison(performer)) is var performerTokens
                    && performerTokens.Count >= 2
                    && ContainsAllTokens(queryTokens, performerTokens)))
                {
                    reasons.Add("performer");
                }
            }

            if (query.SearchDate.HasValue
                && candidate.PremiereDate.HasValue
                && query.SearchDate.Value.Date == candidate.PremiereDate.Value.Date)
            {
                reasons.Add("release date");
            }

            if (ambiguousTopMatch && rank == 1)
            {
                reasons.Add("close alternative exists");
            }

            var reasonSummary = reasons.Count > 0 ? $" ({string.Join(", ", reasons)})" : string.Empty;
            return $"Match {rank}: {GetConfidence(candidate.Score)}{reasonSummary}";
        }

        public static string NormalizeForComparison(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return string.Empty;
            }

            var decoded = WebUtility.HtmlDecode(text);

            // Strip diacritics / accents (e.g. é -> e) via Unicode FormD decomposition.
            var formD = decoded.Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder(formD.Length);
            foreach (var ch in formD)
            {
                var category = CharUnicodeInfo.GetUnicodeCategory(ch);
                if (category != UnicodeCategory.NonSpacingMark)
                {
                    sb.Append(ch);
                }
            }

            var normalized = sb.ToString().Normalize(NormalizationForm.FormC).ToLowerInvariant();

            // Remove apostrophes inside words so "stagnetti's" and "stagnettis" match identically.
            normalized = Regex.Replace(normalized, @"(?<=\w)['’`](?=\w)", string.Empty);

            // Normalize '&' to ' and '.
            normalized = normalized.Replace("&", " and ");

            // Keep alphanumeric spaces only.
            normalized = Regex.Replace(normalized, @"[^a-z0-9]+", " ");
            var rawTokens = normalized.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (rawTokens.Length == 0)
            {
                return string.Empty;
            }

            // Normalize Roman numeral sequels in sequel positions (trailing or after part/vol/scene).
            for (var i = 0; i < rawTokens.Length; i++)
            {
                if (RomanSequelMap.TryGetValue(rawTokens[i], out var arabicDigit))
                {
                    var isTrailing = i == rawTokens.Length - 1 && rawTokens.Length >= 2;
                    var afterMarker = i > 0 && (rawTokens[i - 1] == "part" || rawTokens[i - 1] == "pt" || rawTokens[i - 1] == "vol" || rawTokens[i - 1] == "volume");
                    if (isTrailing || afterMarker)
                    {
                        rawTokens[i] = arabicDigit;
                    }
                }
            }

            return string.Join(" ", rawTokens);
        }

        internal static string ExtractBaseTitleBeforeSubtitle(string title)
        {
            if (string.IsNullOrWhiteSpace(title))
            {
                return string.Empty;
            }

            var match = Regex.Match(title, @"^(?<base>.+?)\s*(?::|\s[-–—]\s)\s*.+$");
            if (match.Success)
            {
                var candidate = CollapseWhitespace(match.Groups["base"].Value);
                if (candidate.Length >= 3)
                {
                    return candidate;
                }
            }

            return string.Empty;
        }

        internal static string CollapseWhitespace(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return string.Empty;
            }

            return string.Join(" ", value.Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries));
        }

        internal static string TryExtractAdultEmpirePath(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return string.Empty;
            }

            var urlMatch = Regex.Match(
                text,
                @"https?://(?:www\.)?(?:adultdvdempire|adultempire)\.com(?<path>/[^\s""'<>]+)",
                RegexOptions.IgnoreCase);
            if (urlMatch.Success)
            {
                return CleanExtractedPath(urlMatch.Groups["path"].Value);
            }

            if (text.StartsWith("/", StringComparison.Ordinal) && Regex.IsMatch(text, @"^/\d+"))
            {
                return CleanExtractedPath(text);
            }

            return string.Empty;
        }

        private static string CleanExtractedPath(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return string.Empty;
            }

            var clean = path.Trim();
            var hashIdx = clean.IndexOf('#');
            if (hashIdx > 0)
            {
                clean = clean.Substring(0, hashIdx);
            }

            var queryIdx = clean.IndexOf('?');
            if (queryIdx > 0)
            {
                clean = clean.Substring(0, queryIdx);
            }

            return clean;
        }

        private static string ResolveDirectPathFromExternalId(string externalId)
        {
            var urlPath = TryExtractAdultEmpirePath(externalId);
            if (!string.IsNullOrEmpty(urlPath))
            {
                return urlPath;
            }

            var parts = externalId.Split('#');
            var candidate = parts.Length >= 3 ? parts[2] : externalId;

            if (Regex.IsMatch(candidate, @"^\d{3,10}$"))
            {
                return "/" + candidate;
            }

            var decoded = Helper.Decode(candidate);
            if (!string.IsNullOrWhiteSpace(decoded) && (decoded.StartsWith("/", StringComparison.Ordinal) || decoded.StartsWith("http", StringComparison.OrdinalIgnoreCase)))
            {
                var fromDecoded = TryExtractAdultEmpirePath(decoded);
                return !string.IsNullOrEmpty(fromDecoded) ? fromDecoded : decoded;
            }

            return string.Empty;
        }

        private static string ExtractTitleFromFilePath(string filePath)
        {
            var fileName = Path.GetFileNameWithoutExtension(filePath)?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(fileName) || GenericFileNames.Contains(fileName))
            {
                var parentDir = Path.GetDirectoryName(filePath);
                if (!string.IsNullOrWhiteSpace(parentDir))
                {
                    var folderName = Path.GetFileName(parentDir)?.Trim() ?? string.Empty;
                    if (!string.IsNullOrWhiteSpace(folderName))
                    {
                        return folderName;
                    }
                }
            }

            return fileName;
        }

        private static string StripSitePrefixes(string text, string defaultSiteName)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return string.Empty;
            }

            var working = Regex.Replace(text, @"\.com\b", " ", RegexOptions.IgnoreCase);

            var prefixes = new List<string>
            {
                "Adult DVD Empire",
                "AdultDVDEmpire",
                "Adult Empire",
                "AdultEmpire",
            };

            if (!string.IsNullOrWhiteSpace(defaultSiteName))
            {
                prefixes.Add(defaultSiteName.Trim());
            }

            foreach (var prefix in prefixes.OrderByDescending(p => p.Length))
            {
                var pattern = @"(?:^\s*|\b)" + Regex.Escape(prefix) + @"(?:\b|\s*[-–—:]\s*)";
                working = Regex.Replace(working, pattern, " ", RegexOptions.IgnoreCase);
            }

            return CollapseWhitespace(working);
        }

        private static (string remainingText, DateTime? date) ExtractDateFromRawText(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return (string.Empty, null);
            }

            // 1. 4-digit year first: YYYY-MM-DD, YYYY.MM.DD, YYYY_MM_DD, YYYY MM DD
            var isoMatch = Regex.Match(text, @"\b(?<y>19[7-9]\d|20[0-3]\d)[-._ ](?<m>0[1-9]|1[0-2])[-._ ](?<d>0[1-9]|[12]\d|3[01])\b");
            if (isoMatch.Success)
            {
                var dateText = $"{isoMatch.Groups["y"].Value}-{isoMatch.Groups["m"].Value}-{isoMatch.Groups["d"].Value}";
                if (DateTime.TryParseExact(dateText, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt))
                {
                    var remaining = text.Remove(isoMatch.Index, isoMatch.Length);
                    return (CollapseWhitespace(remaining), dt);
                }
            }

            // 2. MM-DD-YYYY or MM.DD.YYYY
            var usMatch = Regex.Match(text, @"\b(?<m>0[1-9]|1[0-2])[-._ ](?<d>0[1-9]|[12]\d|3[01])[-._ ](?<y>19[7-9]\d|20[0-3]\d)\b");
            if (usMatch.Success)
            {
                var dateText = $"{usMatch.Groups["y"].Value}-{usMatch.Groups["m"].Value}-{usMatch.Groups["d"].Value}";
                if (DateTime.TryParseExact(dateText, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt))
                {
                    var remaining = text.Remove(usMatch.Index, usMatch.Length);
                    return (CollapseWhitespace(remaining), dt);
                }
            }

            // 3. 2-digit year scene release format: YY.MM.DD or YY-MM-DD (require explicit punctuation separator or 2-digit padded tokens)
            var shortMatch = Regex.Match(text, @"\b(?<y>\d{2})[-._ ](?<m>0[1-9]|1[0-2])[-._ ](?<d>0[1-9]|[12]\d|3[01])\b");
            if (shortMatch.Success)
            {
                var dateText = $"{shortMatch.Groups["y"].Value}-{shortMatch.Groups["m"].Value}-{shortMatch.Groups["d"].Value}";
                if (DateTime.TryParseExact(dateText, "yy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt)
                    && IsLikelyReleaseYear(dt.Year))
                {
                    var remaining = text.Remove(shortMatch.Index, shortMatch.Length);
                    return (CollapseWhitespace(remaining), dt);
                }
            }

            return (text, null);
        }

        private static int? ExtractYearAndCleanBrackets(ref string text)
        {
            int? foundYear = null;

            // Extract parenthesized or bracketed 4-digit year: (2005), [2005]
            var yearMatches = Regex.Matches(text, @"[\(\[](?<year>19[7-9]\d|20[0-3]\d)[\)\]]");
            foreach (Match match in yearMatches)
            {
                if (int.TryParse(match.Groups["year"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var yr)
                    && IsLikelyReleaseYear(yr))
                {
                    foundYear = yr;
                }
            }

            text = Regex.Replace(text, @"[\(\[](?:19[7-9]\d|20[0-3]\d)[\)\]]", " ");

            // Strip square-bracket tags like [1080p], [WEBRip], [XXX]
            text = Regex.Replace(text, @"\[[^\]]{1,32}\]", " ");

            // Strip parenthesized technical tags like (1080p), (XXX), (HD)
            text = Regex.Replace(
                text,
                @"\((?:2160p|1080p|720p|480p|4k|uhd|hd|sd|xxx|webrip|web-dl|dvdrip|bluray|uncut|hdrip)\)",
                " ",
                RegexOptions.IgnoreCase);

            return foundYear;
        }

        private static string CleanTitleSegment(string segment)
        {
            if (string.IsNullOrWhiteSpace(segment))
            {
                return string.Empty;
            }

            // Replace dots/underscores used as filename separators while preserving apostrophes and colons.
            var working = segment.Replace('_', ' ');
            working = Regex.Replace(working, @"(?<!\b(?:dr|mr|mrs|ms|st|vs|vol|pt))\.", " ", RegexOptions.IgnoreCase);

            // Truncate standard scene-release suffix tails starting with ".XXX.1080p..." or " XXX 1080p..."
            working = Regex.Replace(
                working,
                @"\b(?:xxx\s+(?:2160p|1080p|720p|480p|webrip|web|dvdrip|bluray|x264|x265|hevc)|(?:2160p|1080p|720p|480p)\s+(?:webrip|web|bluray|dvdrip|hdtv|x264|x265|hevc|h264|h265|mp4|mkv)).*$",
                " ",
                RegexOptions.IgnoreCase);

            // Clean remaining non-title characters while preserving letters (including Unicode), digits, apostrophes, '&', and ':'.
            working = Regex.Replace(working, @"[^\p{L}\p{Nd}'’&:]+", " ");

            var tokens = working.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var filtered = new List<string>(tokens.Length);
            foreach (var token in tokens)
            {
                var bareToken = token.Trim(':', '\'', '’');
                if (string.IsNullOrEmpty(bareToken))
                {
                    continue;
                }

                if (TechnicalNoiseTokens.Contains(bareToken))
                {
                    continue;
                }

                filtered.Add(token);
            }

            return CollapseWhitespace(string.Join(" ", filtered));
        }

        private static bool IsLikelyReleaseYear(int year)
            => year >= 1970 && year <= (DateTime.UtcNow.Year + 1);

        private static bool IsNonMovieProductPath(string rawPath)
        {
            if (string.IsNullOrWhiteSpace(rawPath))
            {
                return true;
            }

            return rawPath.IndexOf("-novelties.html", StringComparison.OrdinalIgnoreCase) >= 0
                || rawPath.IndexOf("-sex-toys.html", StringComparison.OrdinalIgnoreCase) >= 0
                || rawPath.IndexOf("/sextoy/", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static string NormalizePathKey(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return string.Empty;
            }

            return CleanExtractedPath(path).Trim().ToLowerInvariant();
        }

        private static bool PathContainsSceneId(string rawPath, string sceneId)
        {
            if (string.IsNullOrWhiteSpace(rawPath) || string.IsNullOrWhiteSpace(sceneId))
            {
                return false;
            }

            return Regex.IsMatch(rawPath, @"(?:^|/)" + Regex.Escape(sceneId) + @"(?:/|$|-)");
        }

        private static bool AreSameMovieAcrossFormats(MovieSearchCandidate a, MovieSearchCandidate b, string bNormalizedPath)
        {
            var aNormalizedPath = NormalizePathKey(a.RawPath);
            if (!string.IsNullOrEmpty(aNormalizedPath)
                && string.Equals(aNormalizedPath, bNormalizedPath, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            // Explicit "Available on:" cross-format link on AdultDVDEmpire list view.
            if ((!string.IsNullOrEmpty(bNormalizedPath) && a.AlternatePaths.Contains(bNormalizedPath))
                || (!string.IsNullOrEmpty(aNormalizedPath) && b.AlternatePaths.Contains(aNormalizedPath)))
            {
                return true;
            }

            // Shared canonical AdultEmpire movie ID from boxcover asset (/movie/{id}).
            if (!string.IsNullOrEmpty(a.CanonicalMovieId)
                && string.Equals(a.CanonicalMovieId, b.CanonicalMovieId, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            // Same normalized title + same year + same non-empty studio across VOD / DVD / Blu-ray.
            if (a.FormatPriority != b.FormatPriority
                && !string.IsNullOrWhiteSpace(a.Studio)
                && string.Equals(a.Studio, b.Studio, StringComparison.OrdinalIgnoreCase))
            {
                var aYear = a.TitleYear ?? a.ProductionYear ?? a.PremiereDate?.Year;
                var bYear = b.TitleYear ?? b.ProductionYear ?? b.PremiereDate?.Year;
                if (aYear.HasValue && bYear.HasValue && aYear.Value == bYear.Value)
                {
                    var aNorm = NormalizeForComparison(a.Title);
                    var bNorm = NormalizeForComparison(b.Title);
                    if (!string.IsNullOrEmpty(aNorm) && string.Equals(aNorm, bNorm, StringComparison.Ordinal))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static void MergeDuplicateCandidate(MovieSearchCandidate target, MovieSearchCandidate incoming)
        {
            foreach (var altTitle in incoming.AlternateTitles)
            {
                target.AlternateTitles.Add(altTitle);
            }

            if (!string.IsNullOrWhiteSpace(incoming.Title))
            {
                target.AlternateTitles.Add(incoming.Title);
            }

            foreach (var altPath in incoming.AlternatePaths)
            {
                target.AlternatePaths.Add(altPath);
            }

            if (incoming.SiteRank < target.SiteRank)
            {
                target.SiteRank = incoming.SiteRank;
            }

            if (incoming.IsDirectMatch)
            {
                target.IsDirectMatch = true;
            }

            // Prefer higher format priority (VOD > DVD > Blu-ray) for the primary ID/URL while preserving richest metadata.
            if (incoming.FormatPriority > target.FormatPriority)
            {
                target.SceneId = incoming.SceneId;
                target.RawPath = incoming.RawPath;
                target.FormatPriority = incoming.FormatPriority;
                if (!string.IsNullOrWhiteSpace(incoming.Title))
                {
                    target.Title = incoming.Title;
                }
            }

            if (string.IsNullOrWhiteSpace(target.PosterUrl) && !string.IsNullOrWhiteSpace(incoming.PosterUrl))
            {
                target.PosterUrl = incoming.PosterUrl;
            }

            if (string.IsNullOrWhiteSpace(target.CanonicalMovieId) && !string.IsNullOrWhiteSpace(incoming.CanonicalMovieId))
            {
                target.CanonicalMovieId = incoming.CanonicalMovieId;
            }

            if (!target.PremiereDate.HasValue && incoming.PremiereDate.HasValue)
            {
                target.PremiereDate = incoming.PremiereDate;
            }

            if (!target.TitleYear.HasValue && incoming.TitleYear.HasValue)
            {
                target.TitleYear = incoming.TitleYear;
            }

            if (!target.ProductionYear.HasValue && incoming.ProductionYear.HasValue)
            {
                target.ProductionYear = incoming.ProductionYear;
            }

            if (string.IsNullOrWhiteSpace(target.Studio) && !string.IsNullOrWhiteSpace(incoming.Studio))
            {
                target.Studio = incoming.Studio;
            }

            if (incoming.Performers.Count > 0)
            {
                var existingSet = new HashSet<string>(target.Performers, StringComparer.OrdinalIgnoreCase);
                foreach (var perf in incoming.Performers)
                {
                    if (existingSet.Add(perf))
                    {
                        target.Performers.Add(perf);
                    }
                }
            }
        }

        private static List<(string norm, List<string> tokens, double weight)> BuildCandidateTitleVariants(MovieSearchCandidate candidate)
        {
            var variants = new List<(string norm, List<string> tokens, double weight)>();
            var seen = new HashSet<string>(StringComparer.Ordinal);

            void AddVariant(string raw, double weight)
            {
                var norm = NormalizeForComparison(raw);
                if (string.IsNullOrEmpty(norm) || !seen.Add(norm))
                {
                    return;
                }

                var tokens = Tokenize(norm);
                if (tokens.Count > 0)
                {
                    variants.Add((norm, tokens, weight));
                }
            }

            AddVariant(candidate.Title, 1.0);

            foreach (var alt in candidate.AlternateTitles)
            {
                AddVariant(alt, 0.99);
            }

            var baseMain = ExtractBaseTitleBeforeSubtitle(candidate.Title);
            if (!string.IsNullOrEmpty(baseMain))
            {
                AddVariant(baseMain, 0.94);
            }

            foreach (var alt in candidate.AlternateTitles)
            {
                var baseAlt = ExtractBaseTitleBeforeSubtitle(alt);
                if (!string.IsNullOrEmpty(baseAlt))
                {
                    AddVariant(baseAlt, 0.93);
                }
            }

            return variants;
        }

        private static double ComputeTitlePairScore(
            string queryNorm,
            List<string> queryTokens,
            string titleNorm,
            List<string> titleTokens)
        {
            if (string.IsNullOrEmpty(queryNorm) || string.IsNullOrEmpty(titleNorm))
            {
                return 0d;
            }

            // Exact normalized title match.
            if (string.Equals(queryNorm, titleNorm, StringComparison.Ordinal))
            {
                return 115d;
            }

            // 1. Normalized character Levenshtein similarity [0..1].
            var maxLen = Math.Max(queryNorm.Length, titleNorm.Length);
            var editDistance = LevenshteinDistance.Calculate(queryNorm, titleNorm);
            var charSim = maxLen > 0 && editDistance >= 0
                ? Math.Max(0d, 1.0 - ((double)editDistance / maxLen))
                : 0d;

            // 2. Prefix / start-anchor similarity [0..1] (rewards "Pirates 2" matching "Pirates 2: ..." over "Girl Pirates 2").
            var prefixSim = ComputePrefixSimilarity(queryNorm, titleNorm, queryTokens, titleTokens);

            // 3. Content-weighted fuzzy token F1 [0..1].
            var tokenF1 = ComputeWeightedTokenF1(queryTokens, titleTokens);

            // 4. Ordered token sequence / phrase similarity [0..1].
            var orderSim = ComputeOrderedTokenSimilarity(queryTokens, titleTokens);

            var baseScore = ((tokenF1 * 0.45) + (charSim * 0.25) + (prefixSim * 0.20) + (orderSim * 0.10)) * 100.0;

            // Penalize candidates that prepend extra modifier words before the query (e.g. "Girl Pirates" vs "Pirates").
            if (titleTokens.Count > queryTokens.Count
                && queryTokens.Count > 0
                && !TokensFuzzyEqual(queryTokens[0], titleTokens[0]))
            {
                baseScore -= Math.Min(14d, 7d * IndexOfFirstMatchingToken(titleTokens, queryTokens[0]));
            }

            // 5. Sequel / volume number consistency check.
            var querySequel = ExtractSequelNumber(queryTokens);
            var titleSequel = ExtractSequelNumber(titleTokens);
            if (querySequel.HasValue)
            {
                if (titleSequel.HasValue && querySequel.Value == titleSequel.Value)
                {
                    baseScore += 18d;
                }
                else
                {
                    baseScore -= 28d;
                }
            }
            else
            {
                if (!titleSequel.HasValue || titleSequel.Value == 1)
                {
                    baseScore += 6d;
                }
                else
                {
                    baseScore -= 14d;
                }
            }

            return Math.Max(0d, baseScore);
        }

        private static double ComputePrefixSimilarity(
            string queryNorm,
            string titleNorm,
            List<string> queryTokens,
            List<string> titleTokens)
        {
            if (titleNorm.StartsWith(queryNorm + " ", StringComparison.Ordinal))
            {
                return 0.95;
            }

            if (queryNorm.StartsWith(titleNorm + " ", StringComparison.Ordinal))
            {
                return 0.88;
            }

            var commonPrefixChars = 0;
            var minChars = Math.Min(queryNorm.Length, titleNorm.Length);
            while (commonPrefixChars < minChars && queryNorm[commonPrefixChars] == titleNorm[commonPrefixChars])
            {
                commonPrefixChars++;
            }

            var charPrefixRatio = minChars > 0 ? (double)commonPrefixChars / minChars : 0d;

            var commonPrefixTokens = 0;
            var minTokens = Math.Min(queryTokens.Count, titleTokens.Count);
            while (commonPrefixTokens < minTokens && TokensFuzzyEqual(queryTokens[commonPrefixTokens], titleTokens[commonPrefixTokens]))
            {
                commonPrefixTokens++;
            }

            var tokenPrefixRatio = minTokens > 0 ? (double)commonPrefixTokens / minTokens : 0d;

            return (charPrefixRatio * 0.5) + (tokenPrefixRatio * 0.5);
        }

        private static double ComputeWeightedTokenF1(List<string> queryTokens, List<string> titleTokens)
        {
            if (queryTokens.Count == 0 || titleTokens.Count == 0)
            {
                return 0d;
            }

            double GetWeight(string token)
            {
                if (StopWords.Contains(token))
                {
                    return 0.25;
                }

                if (Regex.IsMatch(token, @"^\d+$"))
                {
                    return 1.25;
                }

                return 1.0;
            }

            var totalQueryWeight = queryTokens.Sum(GetWeight);
            var totalTitleWeight = titleTokens.Sum(GetWeight);
            if (totalQueryWeight <= 0d || totalTitleWeight <= 0d)
            {
                return 0d;
            }

            var usedTitleIndices = new HashSet<int>();
            var matchedQueryWeight = 0d;
            var matchedTitleWeight = 0d;

            foreach (var qToken in queryTokens)
            {
                var bestIdx = -1;
                var bestMatchQuality = 0d;

                for (var j = 0; j < titleTokens.Count; j++)
                {
                    if (usedTitleIndices.Contains(j))
                    {
                        continue;
                    }

                    var quality = GetTokenMatchQuality(qToken, titleTokens[j]);
                    if (quality > bestMatchQuality)
                    {
                        bestMatchQuality = quality;
                        bestIdx = j;
                    }
                }

                if (bestIdx >= 0 && bestMatchQuality > 0d)
                {
                    usedTitleIndices.Add(bestIdx);
                    matchedQueryWeight += GetWeight(qToken) * bestMatchQuality;
                    matchedTitleWeight += GetWeight(titleTokens[bestIdx]) * bestMatchQuality;
                }
            }

            var recall = matchedQueryWeight / totalQueryWeight;
            var precision = matchedTitleWeight / totalTitleWeight;
            if ((recall + precision) <= 0d)
            {
                return 0d;
            }

            return (2.0 * recall * precision) / (recall + precision);
        }

        private static double ComputeOrderedTokenSimilarity(List<string> queryTokens, List<string> titleTokens)
        {
            if (queryTokens.Count == 0 || titleTokens.Count == 0)
            {
                return 0d;
            }

            // Longest Common Subsequence over tokens (with fuzzy equality).
            var m = queryTokens.Count;
            var n = titleTokens.Count;
            var dp = new int[m + 1, n + 1];

            for (var i = 1; i <= m; i++)
            {
                for (var j = 1; j <= n; j++)
                {
                    if (TokensFuzzyEqual(queryTokens[i - 1], titleTokens[j - 1]))
                    {
                        dp[i, j] = dp[i - 1, j - 1] + 1;
                    }
                    else
                    {
                        dp[i, j] = Math.Max(dp[i - 1, j], dp[i, j - 1]);
                    }
                }
            }

            var lcs = dp[m, n];
            return (2.0 * lcs) / (m + n);
        }

        private static double GetTokenMatchQuality(string a, string b)
        {
            if (string.Equals(a, b, StringComparison.Ordinal))
            {
                return 1.0;
            }

            // Never fuzzy-match purely numeric tokens (e.g. "2" vs "3").
            if (Regex.IsMatch(a, @"^\d+$") || Regex.IsMatch(b, @"^\d+$"))
            {
                return 0d;
            }

            // Plural/singular stem match on words >= 4 chars (e.g. "pirate" vs "pirates").
            if (a.Length >= 4 && b.Length >= 4 && (a + "s" == b || b + "s" == a))
            {
                return 0.92;
            }

            // Single-edit typo tolerance on words >= 5 chars, or 2-edit tolerance on words >= 9 chars.
            var minLen = Math.Min(a.Length, b.Length);
            var maxLen = Math.Max(a.Length, b.Length);
            if (minLen >= 5 && (maxLen - minLen) <= 2)
            {
                var dist = LevenshteinDistance.Calculate(a, b);
                if (dist == 1)
                {
                    return 0.88;
                }

                if (dist == 2 && minLen >= 9)
                {
                    return 0.78;
                }
            }

            return 0d;
        }

        private static bool TokensFuzzyEqual(string a, string b)
            => GetTokenMatchQuality(a, b) >= 0.85;

        private static int IndexOfFirstMatchingToken(List<string> tokens, string target)
        {
            for (var i = 0; i < tokens.Count; i++)
            {
                if (TokensFuzzyEqual(tokens[i], target))
                {
                    return i;
                }
            }

            return 2;
        }

        private static int? ExtractSequelNumber(List<string> tokens)
        {
            if (tokens == null || tokens.Count < 2)
            {
                return null;
            }

            // Look for explicit markers ("vol 2", "volume 2", "part 2", "pt 2") or trailing sequel digits ("pirates 2").
            for (var i = 0; i < tokens.Count - 1; i++)
            {
                if ((tokens[i] == "vol" || tokens[i] == "volume" || tokens[i] == "part" || tokens[i] == "pt")
                    && int.TryParse(tokens[i + 1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var markedNum)
                    && markedNum >= 1 && markedNum <= 200)
                {
                    return markedNum;
                }
            }

            for (var i = tokens.Count - 1; i >= 1; i--)
            {
                if (int.TryParse(tokens[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out var num)
                    && num >= 1 && num <= 200)
                {
                    return num;
                }
            }

            return null;
        }

        private static double ComputeDateAndYearScore(MovieSearchCandidate candidate, ParsedMovieQuery query)
        {
            if (query.SearchDate.HasValue)
            {
                if (candidate.PremiereDate.HasValue)
                {
                    var dayDiff = Math.Abs((query.SearchDate.Value.Date - candidate.PremiereDate.Value.Date).TotalDays);
                    if (dayDiff < 1)
                    {
                        return 35d;
                    }

                    if (dayDiff <= 7)
                    {
                        return 28d;
                    }

                    if (dayDiff <= 31)
                    {
                        return 20d;
                    }

                    if (dayDiff <= 180)
                    {
                        return 14d;
                    }
                }

                // Fall back to year comparison (checking both TitleYear and PremiereDate.Year because DVD release date can lag copyright year by 1 year).
                return ScoreYearMatch(candidate, query.SearchDate.Value.Year);
            }

            if (query.SearchYear.HasValue)
            {
                return ScoreYearMatch(candidate, query.SearchYear.Value);
            }

            return 0d;
        }

        private static double ScoreYearMatch(MovieSearchCandidate candidate, int targetYear)
        {
            var candidateYears = new List<int>(2);
            if (candidate.TitleYear.HasValue)
            {
                candidateYears.Add(candidate.TitleYear.Value);
            }

            if (candidate.ProductionYear.HasValue && !candidateYears.Contains(candidate.ProductionYear.Value))
            {
                candidateYears.Add(candidate.ProductionYear.Value);
            }

            if (candidate.PremiereDate.HasValue && !candidateYears.Contains(candidate.PremiereDate.Value.Year))
            {
                candidateYears.Add(candidate.PremiereDate.Value.Year);
            }

            if (candidateYears.Count == 0)
            {
                return 0d;
            }

            var minYearDiff = candidateYears.Min(y => Math.Abs(y - targetYear));
            if (minYearDiff == 0)
            {
                return 25d;
            }

            if (minYearDiff == 1)
            {
                return 5d;
            }

            if (minYearDiff == 2)
            {
                return -10d;
            }

            return -Math.Min(28d, 10d + (minYearDiff * 4d));
        }

        private static List<string> Tokenize(string normalized)
        {
            if (string.IsNullOrWhiteSpace(normalized))
            {
                return new List<string>();
            }

            return normalized.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).ToList();
        }

        private static bool ContainsAllTokens(List<string> haystack, List<string> needle)
        {
            if (needle.Count == 0 || haystack.Count < needle.Count)
            {
                return false;
            }

            foreach (var n in needle)
            {
                if (!haystack.Any(h => string.Equals(h, n, StringComparison.Ordinal)))
                {
                    return false;
                }
            }

            return true;
        }

        internal sealed class ParsedMovieQuery
        {
            public string RawInput { get; set; } = string.Empty;

            public string CleanTitle { get; set; } = string.Empty;

            public DateTime? SearchDate { get; set; }

            public int? SearchYear { get; set; }

            public string DirectScenePath { get; set; } = string.Empty;

            public string ExplicitSceneId { get; set; } = string.Empty;

            public List<string> Segments { get; } = new List<string>();

            public List<string> BuildSearchQueries()
            {
                var queries = new List<string>();
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                void AddQuery(string candidate)
                {
                    if (string.IsNullOrWhiteSpace(candidate))
                    {
                        return;
                    }

                    var normalizedWhitespace = CollapseWhitespace(candidate);
                    if (normalizedWhitespace.Length < 2)
                    {
                        return;
                    }

                    if (seen.Add(normalizedWhitespace))
                    {
                        queries.Add(normalizedWhitespace);
                    }
                }

                AddQuery(this.CleanTitle);

                if (this.Segments.Count >= 2)
                {
                    AddQuery(this.Segments[this.Segments.Count - 1]);
                    AddQuery(this.Segments[0]);
                }

                var baseBeforeColon = ExtractBaseTitleBeforeSubtitle(this.CleanTitle);
                if (!string.IsNullOrWhiteSpace(baseBeforeColon)
                    && !string.Equals(baseBeforeColon, this.CleanTitle, StringComparison.OrdinalIgnoreCase))
                {
                    AddQuery(baseBeforeColon);
                }

                return queries;
            }
        }

        internal sealed class MovieSearchCandidate
        {
            public string SceneId { get; set; } = string.Empty;

            public string RawPath { get; set; } = string.Empty;

            public string CanonicalMovieId { get; set; } = string.Empty;

            public string Title { get; set; } = string.Empty;

            public HashSet<string> AlternateTitles { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            public HashSet<string> AlternatePaths { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            public string PosterUrl { get; set; } = string.Empty;

            public DateTime? PremiereDate { get; set; }

            public int? ProductionYear { get; set; }

            public int? TitleYear { get; set; }

            public string Studio { get; set; } = string.Empty;

            public List<string> Performers { get; } = new List<string>();

            public int FormatPriority { get; set; }

            public int SiteRank { get; set; }

            public bool IsDirectMatch { get; set; }

            public double Score { get; set; }

            public string BuildOverviewSummary()
            {
                var parts = new List<string>();
                if (!string.IsNullOrWhiteSpace(this.Studio))
                {
                    parts.Add($"Studio: {this.Studio}");
                }

                if (this.Performers.Count > 0)
                {
                    var topPerformers = string.Join(", ", this.Performers.Take(6));
                    if (this.Performers.Count > 6)
                    {
                        topPerformers += ", ...";
                    }

                    parts.Add($"Cast: {topPerformers}");
                }

                return string.Join(" | ", parts);
            }
        }
    }
}

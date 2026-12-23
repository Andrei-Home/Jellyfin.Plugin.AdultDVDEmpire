using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AdultDVDEmpire.Helpers;
using AdultDVDEmpire.Helpers.Utils;
using AdultDVDEmpire.Sites;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Providers;
using MediaBrowser.Model.Tasks;

namespace AdultDVDEmpire.ScheduledTasks
{
    internal static class MovieIdentificationService
    {
        private const double MinimumScoreGap = 12d;

        private static readonly int[] SiteNumber = { 45, 0 };

        public static async Task RunAsync(
            ILibraryManager libraryManager,
            IProviderManager providerManager,
            IDirectoryService directoryService,
            bool applyMatches,
            IProgress<double> progress,
            CancellationToken cancellationToken)
        {
            var items = libraryManager.GetItemList(new InternalItemsQuery())
                .OfType<Movie>()
                .Where(item => !item.ProviderIds.ContainsKey(Plugin.Instance.Name))
                .ToList();

            var examined = 0;
            var proposed = 0;
            var applied = 0;
            var noMatch = 0;
            var ambiguous = 0;
            var failures = 0;
            var scraper = new NetworkAdultEmpire();

            for (var index = 0; index < items.Count; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var item = items[index];
                progress?.Report(items.Count == 0 ? 100 : (double)index / items.Count * 100);
                examined++;

                try
                {
                    var movieInfo = new MovieInfo
                    {
                        Name = item.Name,
                        Year = item.ProductionYear,
                        PremiereDate = item.PremiereDate,
                        Path = item.Path,
                    };
                    var query = MovieSearchMatcher.ParseQuery(
                        movieInfo,
                        Plugin.Instance.Name,
                        Plugin.Instance.Configuration.DefaultSiteName);
                    var matches = await scraper.SearchWithQueryScored(SiteNumber, query, cancellationToken).ConfigureAwait(false);

                    if (matches.Count == 0)
                    {
                        noMatch++;
                        await DelayBeforeNextItem(index, items.Count, cancellationToken).ConfigureAwait(false);
                        continue;
                    }

                    if (!IsSafeAutomaticMatch(matches))
                    {
                        ambiguous++;
                        Logger.Info($"Identification review needed for '{item.Name}': top match score {matches[0].Score:0.0}, confidence {matches[0].Confidence}; {matches.Count} candidate(s).");
                        await DelayBeforeNextItem(index, items.Count, cancellationToken).ConfigureAwait(false);
                        continue;
                    }

                    proposed++;
                    var externalId = matches[0].Result.ProviderIds[Plugin.Instance.Name];
                    var qualifiedId = $"{SiteNumber[0]}#{SiteNumber[1]}#{externalId}";
                    if (!applyMatches)
                    {
                        Logger.Info($"Identification dry run: '{item.Name}' -> {matches[0].Result.Name} ({matches[0].Confidence}).");
                        await DelayBeforeNextItem(index, items.Count, cancellationToken).ConfigureAwait(false);
                        continue;
                    }

                    item.ProviderIds.Update(Plugin.Instance.Name, qualifiedId);
#if __EMBY__
                    libraryManager.UpdateItem(item, item, ItemUpdateType.MetadataEdit, null);
#else
                    await libraryManager.UpdateItemAsync(item, item, ItemUpdateType.MetadataEdit, cancellationToken).ConfigureAwait(false);
#endif
                    applied++;
                    await providerManager.RefreshFullItem(item, new MetadataRefreshOptions(directoryService), cancellationToken).ConfigureAwait(false);
                    Logger.Info($"Identified '{item.Name}' as '{matches[0].Result.Name}' ({matches[0].Confidence}).");
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception exception)
                {
                    failures++;
                    Logger.Warning($"Identification failed for '{item.Name}': {exception.Message}");
                }

                await DelayBeforeNextItem(index, items.Count, cancellationToken).ConfigureAwait(false);
            }

            progress?.Report(100);
            Logger.Info($"Library identification {(applyMatches ? "apply" : "dry run")} completed: {examined} examined, {proposed} proposed, {applied} applied, {noMatch} no match, {ambiguous} review needed, {failures} failed.");
        }

        internal static bool IsSafeAutomaticMatch(IReadOnlyList<ScoredSearchResult> matches)
        {
            if (matches == null || matches.Count == 0)
            {
                return false;
            }

            var best = matches[0];
            if (best.Confidence != MovieSearchMatcher.MatchConfidence.Exact
                && (best.Confidence != MovieSearchMatcher.MatchConfidence.High || !best.HasExactTitleMatch))
            {
                return false;
            }

            return matches.Count == 1 || best.Score - matches[1].Score >= MinimumScoreGap;
        }

        private static Task DelayBeforeNextItem(int index, int itemCount, CancellationToken cancellationToken)
        {
            return index + 1 < itemCount
                ? Task.Delay(TimeSpan.FromMilliseconds(400), cancellationToken)
                : Task.CompletedTask;
        }
    }
}

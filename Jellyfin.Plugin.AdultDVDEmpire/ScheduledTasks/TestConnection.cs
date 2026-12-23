using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using AdultDVDEmpire.Helpers;
using AdultDVDEmpire.Helpers.Utils;
using MediaBrowser.Model.Tasks;

namespace AdultDVDEmpire.ScheduledTasks
{
    public class TestConnection : IScheduledTask
    {
        public string Key => Plugin.Instance.Name + "TestConnection";

        public string Name => "Test Adult Empire Connection";

        public string Description => "Test the configured connection to Adult Empire";

        public string Category => Plugin.Instance.Name;

#if __EMBY__
        public async Task Execute(CancellationToken cancellationToken, IProgress<double> progress)
#else
        public async Task ExecuteAsync(IProgress<double> progress, CancellationToken cancellationToken)
#endif
        {
            progress?.Report(0);
            var url = Helper.BaseURL + "/";
            var response = await HTTP.Request(url, cancellationToken).ConfigureAwait(false);
            if (!response.IsOK)
            {
                var failure = response.Failure ?? "no HTTP response";
                Logger.Warning($"Adult Empire connection test failed: {failure} after {response.DurationMilliseconds} ms.");
                throw new InvalidOperationException($"Adult Empire connection test failed: {failure}.");
            }

            Logger.Info($"Adult Empire connection test succeeded with HTTP {response.StatusCode} in {response.DurationMilliseconds} ms.");
            progress?.Report(100);
        }

        public IEnumerable<TaskTriggerInfo> GetDefaultTriggers()
        {
            return Array.Empty<TaskTriggerInfo>();
        }
    }
}

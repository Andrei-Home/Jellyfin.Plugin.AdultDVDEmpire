using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Providers;
using MediaBrowser.Model.Tasks;

namespace AdultDVDEmpire.ScheduledTasks
{
    public class IdentifyMissingMovies : IScheduledTask
    {
        private readonly ILibraryManager libraryManager;

        private readonly IProviderManager providerManager;

        private readonly IDirectoryService directoryService;

        public IdentifyMissingMovies(ILibraryManager libraryManager, IProviderManager providerManager, IDirectoryService directoryService)
        {
            this.libraryManager = libraryManager;
            this.providerManager = providerManager;
            this.directoryService = directoryService;
        }

        public string Key => Plugin.Instance.Name + "IdentifyMissingMovies";

        public string Name => "Identify Missing Adult Empire Movies (Dry Run)";

        public string Description => "Preview high-confidence matches for movies without an AdultDVDEmpire ID; this task makes no library changes";

        public string Category => Plugin.Instance.Name;

#if __EMBY__
        public async Task Execute(CancellationToken cancellationToken, IProgress<double> progress)
#else
        public async Task ExecuteAsync(IProgress<double> progress, CancellationToken cancellationToken)
#endif
        {
            await MovieIdentificationService.RunAsync(this.libraryManager, this.providerManager, this.directoryService, false, progress, cancellationToken).ConfigureAwait(false);
        }

        public IEnumerable<TaskTriggerInfo> GetDefaultTriggers()
        {
            return Array.Empty<TaskTriggerInfo>();
        }
    }
}

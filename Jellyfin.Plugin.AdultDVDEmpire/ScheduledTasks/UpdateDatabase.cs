using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using AdultDVDEmpire.Helpers.Utils;
using MediaBrowser.Model.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace AdultDVDEmpire.ScheduledTasks
{
    public class UpdateDatabase : IScheduledTask
    {
        public string Key => Plugin.Instance.Name + "UpdateDatabase";

        public string Name => "Update Database";

        public string Description => "Update database with sites / genres / actors";

        public string Category => Plugin.Instance.Name;

#if __EMBY__
        public async Task Execute(CancellationToken cancellationToken, IProgress<double> progress)
#else
        public async Task ExecuteAsync(IProgress<double> progress, CancellationToken cancellationToken)
#endif
        {
            await Task.Yield();
            progress?.Report(0);

            Database.LoadAll();

            progress?.Report(100);
        }

        public IEnumerable<TaskTriggerInfo> GetDefaultTriggers()
        {
#if __EMBY__
            yield return new TaskTriggerInfo { Type = TaskTriggerInfo.TriggerStartup };

            yield return new TaskTriggerInfo { Type = TaskTriggerInfo.TriggerInterval, IntervalTicks = TimeSpan.FromHours(24).Ticks };
#else
            yield return new TaskTriggerInfo { Type = TaskTriggerInfoType.DailyTrigger, TimeOfDayTicks = TimeSpan.FromHours(12).Ticks };
#endif
        }
    }
}

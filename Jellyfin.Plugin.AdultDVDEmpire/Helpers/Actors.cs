using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using AdultDVDEmpire.Configuration;
using AdultDVDEmpire.Helpers.Utils;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.Providers;

#if __EMBY__
#else
using Jellyfin.Data.Enums;
#endif

namespace AdultDVDEmpire.Helpers
{
    internal static class Actors
    {
        public static List<PersonInfo> Cleanup(MetadataResult<Movie> scene)
        {
            var newPeoples = new List<PersonInfo>();

            if (scene == null || Plugin.Instance.Configuration.DisableActors)
            {
                if (scene != null && Plugin.Instance.Configuration.DisableActors)
                {
                    Logger.Warning($"Actor cleanup skipped for '{scene.Item?.Name}' because actors are disabled in the plugin configuration.");
                }

                return newPeoples;
            }

            foreach (var people in scene.People)
            {
                var newPeople = new PersonInfo
                {
                    Name = people.Name,
                    Type = people.Type,
                    ImageUrl = people.ImageUrl,
                };

                newPeople.Name = WebUtility.HtmlDecode(newPeople.Name);
                newPeople.Name = CultureInfo.InvariantCulture.TextInfo.ToTitleCase(newPeople.Name);
                newPeople.Name = newPeople.Name.Split('(').First();
                newPeople.Name = newPeople.Name.Replace("™", string.Empty, StringComparison.OrdinalIgnoreCase);
                newPeople.Name = newPeople.Name.Trim();

#if __EMBY__
#else
                if (string.IsNullOrEmpty(newPeople.Type.ToString()))
                {
                    newPeople.Type = PersonKind.Actor;
                }
#endif
                if (!newPeoples.Any(o => o.Name == newPeople.Name))
                {
                    newPeoples.Add(newPeople);
                }
            }

            switch (Plugin.Instance.Configuration.PreferedActorNameSource)
            {
                case PreferedActorNameSource.LocalDatabase:
                    newPeoples = CleanupFromDatabase(newPeoples, scene.Item);
                    break;
            }

            return newPeoples;
        }

        public static List<PersonInfo> Cleanup(IReadOnlyList<PersonInfo> peoples, BaseItem item)
        {
            return Cleanup(new MetadataResult<Movie>
            {
                People = peoples?.ToList(),
                Item = new Movie
                {
                    Studios = item.Studios,
                },
            });
        }

        public static List<PersonInfo> CleanupFromDatabase(IReadOnlyList<PersonInfo> peoples, BaseItem item)
        {
            var newPeoples = new List<PersonInfo>();

            foreach (var people in peoples)
            {
                var newPeople = new PersonInfo
                {
                    Name = people.Name,
                    Type = people.Type,
                    ImageUrl = people.ImageUrl,
                };

                var newName = ReplaceFromDatabase(newPeople.Name, item.Studios);
                if (newName == newPeople.Name)
                {
                    switch (Plugin.Instance.Configuration.JAVActorNamingStyle)
                    {
                        case JAVActorNamingStyle.JapaneseStyle:
                            string japaneseName = string.Join(" ", newName.Split().Reverse()),
                                newJapaneseName = ReplaceFromDatabase(japaneseName, item.Studios);

                            newJapaneseName = string.Join(" ", newJapaneseName.Split().Reverse());

                            if (newJapaneseName != japaneseName)
                            {
                                newName = newJapaneseName;
                            }

                            break;
                    }
                }

                newPeople.Name = newName;

                if (!newPeoples.Any(o => o.Name == newPeople.Name))
                {
                    newPeoples.Add(newPeople);
                }
            }

            return newPeoples;
        }

        private static string ReplaceFromDatabase(string actorName, string[] studios)
        {
            if (string.IsNullOrEmpty(actorName) || studios == null)
            {
                return actorName;
            }

            if (Database.Actors.ActorsStudioIndexes == null)
            {
                Database.LoadAll();
            }

            var siteIndex = -1;
            if (Database.Actors.ActorsStudioIndexes != null)
            {
                foreach (var studio in studios)
                {
                    if (string.IsNullOrEmpty(studio))
                    {
                        continue;
                    }

                    var studioName = studio.Split('!').First().Trim();

                    foreach (var studioIndex in Database.Actors.ActorsStudioIndexes)
                    {
                        if (studioIndex.Value != null && studioIndex.Value.Contains(studioName))
                        {
                            siteIndex = studioIndex.Key;
                            break;
                        }
                    }

                    if (siteIndex > -1)
                    {
                        break;
                    }
                }
            }

            var newActorName = string.Empty;
            if (siteIndex > -1 && Database.Actors.ActorsReplaceStudios != null && Database.Actors.ActorsReplaceStudios.TryGetValue(siteIndex, out var replaceDict) && replaceDict != null)
            {
                newActorName = replaceDict.FirstOrDefault(o => o.Value != null && o.Value.Contains(actorName, StringComparer.OrdinalIgnoreCase)).Key;
                if (!string.IsNullOrEmpty(newActorName))
                {
                    actorName = newActorName;
                }
            }

            if (Database.Actors.ActorsReplace != null)
            {
                newActorName = Database.Actors.ActorsReplace.FirstOrDefault(o => o.Key != null && (o.Key.Equals(actorName, StringComparison.OrdinalIgnoreCase) || (o.Value != null && o.Value.Contains(actorName, StringComparer.OrdinalIgnoreCase)))).Key;
                if (!string.IsNullOrEmpty(newActorName))
                {
                    actorName = newActorName;
                }
            }

            return actorName;
        }
    }
}

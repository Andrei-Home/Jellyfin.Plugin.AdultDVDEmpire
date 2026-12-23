using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Newtonsoft.Json;

namespace AdultDVDEmpire.Helpers.Utils
{
    internal static class Database
    {
        public static SiteListStructure SiteList { get; set; } = new SiteListStructure
        {
            Sites = new Dictionary<int, Dictionary<int, string[]>>(),
            SiteIDList = new Dictionary<int, string>(),
        };

        public static ActorsStructure Actors { get; set; }

        public static GenresStructure Genres { get; set; }

        public static void LoadAll()
        {
            if (SiteList.Abbrieviations == null)
            {
                var filePath = ResolveDatabaseFilePath("SiteList.json");
                if (!string.IsNullOrEmpty(filePath))
                {
                    try
                    {
                        var abbreviationData = JsonConvert.DeserializeObject<AbbreviationsStructure>(
                            File.ReadAllText(filePath, new UTF8Encoding(false)));
                        var loadedSiteList = SiteList;
                        loadedSiteList.Abbrieviations = abbreviationData.Abbrieviations;
                        SiteList = loadedSiteList;
                    }
                    catch (Exception ex)
                    {
                        Logger.Error($"Failed to load database file 'SiteList.json' from '{filePath}': {ex.Message}");
                    }
                }
            }

            if (Actors.ActorsReplace == null)
            {
                Load("Actors.json");
            }

            if (Genres.GenresReplace == null)
            {
                Load("Genres.json");
            }
        }

        private static string ResolveDatabaseFilePath(string fileName)
        {
            var assemblyDir = Path.GetDirectoryName(typeof(Plugin).Assembly.Location);
            if (!string.IsNullOrEmpty(assemblyDir))
            {
                var assemblyDataPath = Path.Combine(assemblyDir, "data", fileName);
                if (File.Exists(assemblyDataPath))
                {
                    return assemblyDataPath;
                }

                var assemblyFilePath = Path.Combine(assemblyDir, fileName);
                if (File.Exists(assemblyFilePath))
                {
                    return assemblyFilePath;
                }
            }

            var appBasePath = Path.Combine(AppContext.BaseDirectory, "data", fileName);
            if (File.Exists(appBasePath))
            {
                return appBasePath;
            }

            var workingDataPath = Path.Combine("data", fileName);
            if (File.Exists(workingDataPath))
            {
                return workingDataPath;
            }

            if (File.Exists(fileName))
            {
                return fileName;
            }

            return null;
        }

        private static void Load(string fileName)
        {
            var encoding = new UTF8Encoding(false);
            var serializer = new JsonSerializerSettings()
            {
                TypeNameHandling = TypeNameHandling.None,
            };

            var filePath = ResolveDatabaseFilePath(fileName);

            if (File.Exists(filePath))
            {
                try
                {
                    var data = File.ReadAllText(filePath, encoding);
                    switch (fileName)
                    {
                        case "SiteList.json":
                            var abbreviationData = JsonConvert.DeserializeObject<AbbreviationsStructure>(data, serializer);
                            var loadedSiteList = SiteList;
                            loadedSiteList.Abbrieviations = abbreviationData.Abbrieviations;
                            SiteList = loadedSiteList;
                            Logger.Info($"Loaded {loadedSiteList.Abbrieviations?.Count ?? 0} site abbreviations from '{fileName}'.");
                            break;

                        case "Actors.json":
                            Actors = JsonConvert.DeserializeObject<ActorsStructure>(data, serializer);
                            break;

                        case "Genres.json":
                            Genres = JsonConvert.DeserializeObject<GenresStructure>(data, serializer);
                            break;

                        default:
                            break;
                    }
                }
                catch (Exception ex)
                {
                    Logger.Error($"Failed to load database file '{fileName}' from '{filePath}': {ex.Message}");
                }
            }
        }

        public struct SiteListStructure
        {
            public Dictionary<int, Dictionary<int, string[]>> Sites { get; set; }

            public Dictionary<int, string> SiteIDList { get; set; }

            public Dictionary<string, string> Abbrieviations { get; set; }
        }

        public struct ActorsStructure
        {
            public Dictionary<string, string[]> ActorsReplace { get; set; }

            public Dictionary<int, string[]> ActorsStudioIndexes { get; set; }

            public Dictionary<int, Dictionary<string, string[]>> ActorsReplaceStudios { get; set; }
        }

        public struct AbbreviationsStructure
        {
            public Dictionary<string, string> Abbrieviations { get; set; }
        }

        public struct GenresStructure
        {
            public Dictionary<string, string[]> GenresReplace { get; set; }

            public Dictionary<string, string[]> GenresPartialReplace { get; set; }

            public Dictionary<string, string[]> GenresSplit { get; set; }

            public List<string> GenresSkip { get; set; }

            public List<string> GenresPartialSkip { get; set; }
        }
    }
}

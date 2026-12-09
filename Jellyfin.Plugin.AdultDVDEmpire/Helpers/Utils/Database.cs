using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;

namespace AdultDVDEmpire.Helpers.Utils
{
    internal static class Database
    {
        public static SiteListStructure SiteList { get; set; } = new SiteListStructure
        {
            Sites = new Dictionary<int, Dictionary<int, string[]>>(),
            SiteIDList = new Dictionary<int, string>(),
            Abbrieviations = new Dictionary<string, string>(),
        };

        public static ActorsStructure Actors { get; set; }

        public static GenresStructure Genres { get; set; }

        private static string DatabasePath => Path.Combine(Plugin.Instance?.DataFolderPath ?? string.Empty, "data");

        public static async Task<bool> Download(string url, string fileName, CancellationToken cancellationToken)
        {
            if (!Directory.Exists(DatabasePath))
            {
                Logger.Info($"Creating database directory \"{DatabasePath}\"");
                Directory.CreateDirectory(DatabasePath);
            }

            var encoding = new UTF8Encoding(false);
            var http = await HTTP.Request(url, cancellationToken).ConfigureAwait(false);
            if (http.IsOK)
            {
                Logger.Info($"Database file \"{fileName}\" downloaded successfully");
                File.WriteAllText(Path.Combine(DatabasePath, fileName), http.Content, encoding);

                return true;
            }

            return false;
        }

        public static void LoadAll()
        {
            if (Actors.ActorsReplace == null)
            {
                Load("Actors.json");
            }

            if (Genres.GenresReplace == null)
            {
                Load("Genres.json");
            }
        }

        public static bool IsExist(string fileName)
        {
            var assemblyDir = Path.GetDirectoryName(typeof(Plugin).Assembly.Location);
            if (!string.IsNullOrEmpty(assemblyDir))
            {
                if (File.Exists(Path.Combine(assemblyDir, "data", fileName)) || File.Exists(Path.Combine(assemblyDir, fileName)))
                {
                    return true;
                }
            }

            return File.Exists(Path.Combine("data", fileName)) || File.Exists(fileName);
        }

        private static void Load(string fileName)
        {
            if (fileName == "SiteList.json")
            {
                return;
            }

            var encoding = new UTF8Encoding(false);
            var serializer = new JsonSerializerSettings()
            {
                TypeNameHandling = TypeNameHandling.None,
            };

            string filePath = null;
            var assemblyDir = Path.GetDirectoryName(typeof(Plugin).Assembly.Location);
            if (!string.IsNullOrEmpty(assemblyDir))
            {
                var altPath = Path.Combine(assemblyDir, "data", fileName);
                if (File.Exists(altPath))
                {
                    filePath = altPath;
                }
                else
                {
                    altPath = Path.Combine(assemblyDir, fileName);
                    if (File.Exists(altPath))
                    {
                        filePath = altPath;
                    }
                }
            }

            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
            {
                if (File.Exists(Path.Combine("data", fileName)))
                {
                    filePath = Path.Combine("data", fileName);
                }
                else if (File.Exists(fileName))
                {
                    filePath = fileName;
                }
            }

            if (File.Exists(filePath))
            {
                try
                {
                    var data = File.ReadAllText(filePath, encoding);
                    switch (fileName)
                    {
                        case "SiteList.json":
                            SiteList = JsonConvert.DeserializeObject<SiteListStructure>(data, serializer);
                            Logger.Info($"Loaded {SiteList.Sites?.Count ?? 0} site groups from '{fileName}'.");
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

using System;
using System.IO;
using System.Text.Json;
using Xunit;

namespace AdultDVDEmpire.Tests
{
    public class ManifestTargetAbiTests
    {
        [Fact]
        public void EveryTargetAbiCanBeParsedAsAVersion()
        {
            var manifestPath = Path.Combine(AppContext.BaseDirectory, "manifest.json");
            using var manifest = JsonDocument.Parse(File.ReadAllText(manifestPath));

            foreach (var package in manifest.RootElement.EnumerateArray())
            {
                foreach (var version in package.GetProperty("versions").EnumerateArray())
                {
                    var targetAbi = version.GetProperty("targetAbi").GetString();
                    Assert.True(Version.TryParse(targetAbi, out _), $"Invalid targetAbi '{targetAbi}'.");
                }
            }
        }
    }
}

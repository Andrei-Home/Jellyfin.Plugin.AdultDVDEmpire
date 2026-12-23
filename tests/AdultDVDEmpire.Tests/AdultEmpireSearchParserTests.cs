using System;
using System.IO;
using AdultDVDEmpire.Helpers.Utils;
using AdultDVDEmpire.Sites;
using Xunit;

namespace AdultDVDEmpire.Tests
{
    public class AdultEmpireSearchParserTests
    {
        private static readonly int[] SiteNumber = { 45, 0 };

        [Theory]
        [InlineData("search-list.html", "Stellar Night (2024)", "/scene/stellar-night-123")]
        [InlineData("search-grid.html", "Summer Evening", "/scene/summer-evening-456")]
        public void ParsesSupportedSearchLayouts(string fixtureName, string expectedTitle, string expectedPath)
        {
            var fixturePath = Path.Combine(AppContext.BaseDirectory, "Fixtures", fixtureName);
            var html = File.ReadAllText(fixturePath);
            var document = HTML.ElementFromString(html);

            var candidates = NetworkAdultEmpire.ParseSearchCandidates(document, SiteNumber, 0);

            var candidate = Assert.Single(candidates);
            Assert.Equal(expectedTitle, candidate.Title);
            Assert.Equal(expectedPath, candidate.RawPath);
        }

        [Fact]
        public void ListParserExtractsMetadataAndSkipsDirectorAsPerformer()
        {
            var fixturePath = Path.Combine(AppContext.BaseDirectory, "Fixtures", "search-list.html");
            var document = HTML.ElementFromString(File.ReadAllText(fixturePath));

            var candidate = Assert.Single(NetworkAdultEmpire.ParseSearchCandidates(document, SiteNumber, 0));

            Assert.Equal("Sample Studio", candidate.Studio);
            Assert.Equal(new DateTime(2024, 1, 31), candidate.PremiereDate);
            Assert.Contains("Jane Doe", candidate.Performers);
            Assert.DoesNotContain("Director Name", candidate.Performers);
            Assert.Equal("https://images.example/poster-large.jpg", candidate.PosterUrl);
        }
    }
}

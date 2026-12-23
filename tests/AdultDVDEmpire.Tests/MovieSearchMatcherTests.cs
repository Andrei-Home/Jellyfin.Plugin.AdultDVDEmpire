using System;
using System.Collections.Generic;
using AdultDVDEmpire.Helpers.Utils;
using MediaBrowser.Controller.Providers;
using Xunit;

namespace AdultDVDEmpire.Tests
{
    public class MovieSearchMatcherTests
    {
        [Fact]
        public void ParseQueryExtractsSiteDateAndSceneTitle()
        {
            var query = MovieSearchMatcher.ParseQuery(
                new MovieInfo { Name = "Adult Empire - 2024-01-31 - Stellar Night" },
                "AdultDVDEmpire",
                "AdultDVDEmpire");

            Assert.Equal("Stellar Night", query.CleanTitle);
            Assert.Equal(new DateTime(2024, 1, 31), query.SearchDate);
            Assert.Equal(2024, query.SearchYear);
        }

        [Fact]
        public void ParseQueryExtractsSceneIdFromSegmentedFilename()
        {
            var query = MovieSearchMatcher.ParseQuery(
                new MovieInfo { Name = "Adult Empire - 123456 - Stellar Night" },
                "AdultDVDEmpire",
                "AdultDVDEmpire");

            Assert.Equal("123456", query.ExplicitSceneId);
            Assert.Equal("Stellar Night", query.CleanTitle);
        }

        [Fact]
        public void ParseQueryExpandsBundledSiteAbbreviation()
        {
            Database.LoadAll();

            Assert.NotNull(Database.SiteList.Abbrieviations);
            Assert.Contains(Database.SiteList.Abbrieviations, abbreviation =>
                abbreviation.Key == "^rkp" && abbreviation.Value == "RKPrime");

            var query = MovieSearchMatcher.ParseQuery(
                new MovieInfo { Name = "rkp Stellar Night" },
                "AdultDVDEmpire",
                "AdultDVDEmpire");

            Assert.Equal("RKPrime Stellar Night", query.CleanTitle);
        }

        [Fact]
        public void RankCandidatesPlacesExactTitleAboveUnrelatedCandidate()
        {
            var query = MovieSearchMatcher.ParseQuery(
                new MovieInfo { Name = "Stellar Night" },
                "AdultDVDEmpire",
                "AdultDVDEmpire");
            var exact = new MovieSearchMatcher.MovieSearchCandidate
            {
                SceneId = "stellar",
                RawPath = "/scene/stellar-night",
                Title = "Stellar Night",
                SiteRank = 1,
            };
            var unrelated = new MovieSearchMatcher.MovieSearchCandidate
            {
                SceneId = "unrelated",
                RawPath = "/scene/unrelated",
                Title = "A Different Scene",
                SiteRank = 0,
            };

            var ranked = MovieSearchMatcher.RankCandidates(new List<MovieSearchMatcher.MovieSearchCandidate> { unrelated, exact }, query);

            Assert.Collection(
                ranked,
                first => Assert.Equal("stellar", first.SceneId),
                second => Assert.Equal("unrelated", second.SceneId));
        }

        [Theory]
        [InlineData(1000d, "Exact")]
        [InlineData(115d, "High")]
        [InlineData(80d, "Medium")]
        [InlineData(79.9d, "Low")]
        public void ConfidenceBandsFollowScoreThresholds(double score, string expected)
        {
            Assert.Equal(expected, MovieSearchMatcher.GetConfidence(score).ToString());
        }

        [Fact]
        public void MatchSummaryExplainsExactTitleAndDateSignals()
        {
            var query = MovieSearchMatcher.ParseQuery(
                new MovieInfo { Name = "Adult Empire - 2024-01-31 - Stellar Night" },
                "AdultDVDEmpire",
                "AdultDVDEmpire");
            var candidate = new MovieSearchMatcher.MovieSearchCandidate
            {
                RawPath = "/scene/stellar-night",
                Title = "Stellar Night",
                PremiereDate = new DateTime(2024, 1, 31),
                Score = 150d,
            };

            var summary = MovieSearchMatcher.BuildMatchSummary(candidate, query, 1, ambiguousTopMatch: false);

            Assert.Contains("High", summary);
            Assert.Contains("exact title", summary);
            Assert.Contains("release date", summary);
        }
    }
}

using System.Collections.Generic;
using AdultDVDEmpire.Helpers.Utils;
using AdultDVDEmpire.ScheduledTasks;
using AdultDVDEmpire.Sites;
using MediaBrowser.Model.Providers;
using Xunit;

namespace AdultDVDEmpire.Tests
{
    public class MovieIdentificationServiceTests
    {
        [Fact]
        public void SafeMatchRequiresHighConfidenceAndClearLead()
        {
            var matches = new List<ScoredSearchResult>
            {
                new ScoredSearchResult(new RemoteSearchResult(), 130d, MovieSearchMatcher.MatchConfidence.High, hasExactTitleMatch: true),
                new ScoredSearchResult(new RemoteSearchResult(), 117d, MovieSearchMatcher.MatchConfidence.High),
            };

            Assert.True(MovieIdentificationService.IsSafeAutomaticMatch(matches));
        }

        [Fact]
        public void CloseHighConfidenceAlternativesRequireReview()
        {
            var matches = new List<ScoredSearchResult>
            {
                new ScoredSearchResult(new RemoteSearchResult(), 130d, MovieSearchMatcher.MatchConfidence.High),
                new ScoredSearchResult(new RemoteSearchResult(), 119d, MovieSearchMatcher.MatchConfidence.High),
            };

            Assert.False(MovieIdentificationService.IsSafeAutomaticMatch(matches));
        }

        [Fact]
        public void MediumConfidenceMatchRequiresReview()
        {
            var matches = new List<ScoredSearchResult>
            {
                new ScoredSearchResult(new RemoteSearchResult(), 90d, MovieSearchMatcher.MatchConfidence.Medium),
            };

            Assert.False(MovieIdentificationService.IsSafeAutomaticMatch(matches));
        }

        [Fact]
        public void HighConfidenceFuzzyTitleMatchRequiresReview()
        {
            var matches = new List<ScoredSearchResult>
            {
                new ScoredSearchResult(new RemoteSearchResult(), 130d, MovieSearchMatcher.MatchConfidence.High),
            };

            Assert.False(MovieIdentificationService.IsSafeAutomaticMatch(matches));
        }
    }
}

using AdultDVDEmpire.Helpers.Utils;
using MediaBrowser.Model.Providers;

namespace AdultDVDEmpire.Sites
{
    internal sealed class ScoredSearchResult
    {
        public ScoredSearchResult(RemoteSearchResult result, double score, MovieSearchMatcher.MatchConfidence confidence, bool hasExactTitleMatch = false)
        {
            this.Result = result;
            this.Score = score;
            this.Confidence = confidence;
            this.HasExactTitleMatch = hasExactTitleMatch;
        }

        public RemoteSearchResult Result { get; }

        public double Score { get; }

        public MovieSearchMatcher.MatchConfidence Confidence { get; }

        public bool HasExactTitleMatch { get; }
    }
}

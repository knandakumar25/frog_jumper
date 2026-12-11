#nullable enable

/// <summary>
/// Client-side plausibility bounds for campaign leaderboard scores. Without an authoritative game
/// server, this cannot stop a modified binary, but it rejects obvious save-file edits and impossible
/// values before submitting to EOS or displaying leaderboard entries.
/// </summary>
public static class ScoreGuard
{
    public const long MaxCampaignScore = 50_000_000L;

    public static bool IsPlausibleCampaignScore(long score) => score > 0 && score <= MaxCampaignScore;
}

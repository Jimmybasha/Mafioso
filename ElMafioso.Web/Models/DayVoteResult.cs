namespace Undercover.Web.Models;

public class DayVoteResult
{
    public string? EliminatedNickname { get; set; }

    public string? EliminatedRole { get; set; }

    public int RemainingMafia { get; set; }

    public string Message { get; set; } = string.Empty;

    public string? Winner { get; set; }

    public int NextRoundNumber { get; set; }

    public string Phase { get; set; } = string.Empty;

    public bool IsSkipWinner { get; set; }

    public bool IsTie { get; set; }
}
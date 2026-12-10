
namespace Undercover.Web.Models;

public class GameRoom
{
    public string RoomCode { get; set; } = string.Empty;

    public List<Player> Players { get; set; } = new();

    public string HostPlayerId { get; set; } = string.Empty;

    // Room configuration
    public int MaxPlayers { get; set; } = 8;

    // Role configuration
    public int MafiaCount { get; set; } = 1;

    public int DetectiveCount { get; set; } = 0;

    public int DoctorCount { get; set; } = 0;

    public int LawyerCount { get; set; } = 0;

    public bool IsGameStarted { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;


    public GamePhase CurrentPhase { get; set; } = GamePhase.Lobby;

    public int DayNumber { get; set; } = 0;
    public NightTurn CurrentNightTurn { get; set; } = NightTurn.Mafia;
    public string? Winner { get; set; }
    // Actions submitted during the current game.
    public List<NightAction> NightActions { get; set; } = new();

    // =========================================
    // DAY VOTE RESULT POPUP
    // =========================================

    public bool IsDayVoteResultPending { get; set; } = false;

    public HashSet<string> DayVoteResultAcknowledgements { get; set; } = new();

    public DayVoteResult? PendingDayVoteResult { get; set; }

    // =========================================
    // NIGHT RESULT POPUP
    // =========================================

    public bool IsNightResultPending { get; set; } = false;

    public HashSet<string> NightResultAcknowledgements { get; set; } = new();

    public object? PendingNightResult { get; set; }

    public HashSet<string> DetectiveResultAcknowledgements { get; set; } = new();
}

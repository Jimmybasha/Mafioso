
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
}

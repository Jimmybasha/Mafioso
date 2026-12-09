
namespace Undercover.Web.ViewModels;

public class LobbyViewModel
{
    public string RoomCode { get; set; } = string.Empty;

    public string PlayerId { get; set; } = string.Empty;
    public int PlayerCount { get; set; }

    public int MaximumPlayers { get; set; } = 12;

    public bool IsHost { get; set; }

    public List<LobbyPlayerViewModel> Players { get; set; } = new();
}

public class LobbyPlayerViewModel
{
    public string Nickname { get; set; } = string.Empty;

    public bool IsHost { get; set; }

    public bool IsConnected { get; set; } 
}

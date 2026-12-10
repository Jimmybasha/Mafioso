
using Undercover.Web.Models;

namespace Undercover.Web.ViewModels;

public class GameViewModel
{
    public string RoomCode { get; set; } = string.Empty;

    public string Nickname { get; set; } = string.Empty;

    public GameRole Role { get; set; }
    public string PlayerId { get; set; } = string.Empty;
    public bool IsHost { get; set; }

    public bool IsAlive { get; set; }
}

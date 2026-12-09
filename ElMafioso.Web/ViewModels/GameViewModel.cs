
using Undercover.Web.Models;

namespace Undercover.Web.ViewModels;

public class GameViewModel
{
    public string RoomCode { get; set; } = string.Empty;

    public string Nickname { get; set; } = string.Empty;

    public GameRole Role { get; set; }
}

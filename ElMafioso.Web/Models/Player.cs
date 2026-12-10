namespace Undercover.Web.Models;

public class Player
{
    public string Id { get; set; } = Guid.NewGuid().ToString();

    public string Nickname { get; set; } = string.Empty;

    public bool IsAlive { get; set; } = true;

    public bool isConnected { get; set; } = false;

    public bool IsHost { get; set; }

    public HashSet<string> ConnectionIds { get; set; } = new();

    public bool HasConfirmedRole { get; set; } = false;

    // Assigned when the host starts the game.
    public GameRole? Role { get; set; }


}
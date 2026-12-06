
namespace Undercover.Web.Models;

public class Player
{
    public string Id { get; set; } = Guid.NewGuid().ToString();

    public string Nickname { get; set; } = string.Empty;

    public bool IsAlive { get; set; } = true;

    public bool IsHost { get; set; }
}

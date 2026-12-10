
namespace Undercover.Web.Models;

public class NightAction
{
    // The player who submitted the action.
    public string ActorPlayerId { get; set; } = string.Empty;

    // The player selected as the target.
    public string TargetPlayerId { get; set; } = string.Empty;

    // The type of action submitted.
    public NightActionType ActionType { get; set; }

    // The night this action belongs to.
    public int DayNumber { get; set; }

    // Has the player locked in their selection?
    public bool IsConfirmed { get; set; } = false;

        public bool IsSkipped { get; set; } = false;

}

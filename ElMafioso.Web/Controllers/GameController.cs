
using Microsoft.AspNetCore.Mvc;
using Undercover.Web.Services;
using Undercover.Web.ViewModels;

namespace Undercover.Web.Controllers;

public class GameController : Controller
{
    private readonly RoomService _roomService;

    public GameController(RoomService roomService)
    {
        _roomService = roomService;
    }

    [HttpGet]
    public IActionResult Index(string code, string playerId)
    {
        // 1. Find the room.
        var room = _roomService.GetRoom(code);

        if (room == null)
        {
            return NotFound("Room not found.");
        }

        // 2. Make sure the game has started.
        if (!room.IsGameStarted)
        {
            return BadRequest("The game has not started yet.");
        }

        // 3. Find the player requesting this page.
        var player = room.Players
            .FirstOrDefault(p => p.Id == playerId);

        if (player == null)
        {
            return Unauthorized("Player not found.");
        }

        // 4. Make sure the player has been assigned a role.
        if (player.Role == null)
        {
            return BadRequest("Your role has not been assigned.");
        }

        // 5. Create a ViewModel containing only this player's data.
        var viewModel = new GameViewModel
        {
            RoomCode = room.RoomCode,
            Nickname = player.Nickname,
            Role = player.Role.Value,
            PlayerId = player.Id,
            IsHost = player.IsHost,
            IsAlive = player.IsAlive
        };

        return View(viewModel);
    }
}

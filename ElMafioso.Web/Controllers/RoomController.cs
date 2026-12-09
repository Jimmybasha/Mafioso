
using Microsoft.AspNetCore.Mvc;
using Undercover.Web.Services;
using Undercover.Web.ViewModels;

namespace Undercover.Web.Controllers;

using Microsoft.AspNetCore.SignalR;
using Undercover.Web.Hubs;

public class RoomController : Controller
{
    private readonly RoomService _roomService;
    private readonly IHubContext<GameHub> _hubContext;

    public RoomController(RoomService roomService, IHubContext<GameHub> hubContext)
    {
        _roomService = roomService;
        _hubContext = hubContext;
    }


    [HttpPost]
    public IActionResult Create(
        string nickname,
        int maxPlayers,
        int mafiaCount,
        int detectiveCount,
        int doctorCount,
        int lawyerCount)
    {
        // Validate nickname
        if (string.IsNullOrWhiteSpace(nickname))
        {
            return BadRequest("Nickname is required.");
        }

        if (nickname.Trim().Length > 20)
        {
            return BadRequest("Nickname cannot exceed 20 characters.");
        }

        // Validate room capacity
        if (maxPlayers < 4)
        {
            return BadRequest("Room capacity must be more than 4 players");
        }

        // Validate role counts
        if (mafiaCount < 1)
        {
            return BadRequest("At least one Mafia is required.");
        }

        if (detectiveCount < 0 || doctorCount < 0)
        {
            return BadRequest("Role counts cannot be negative.");
        }

        if (lawyerCount < 0 || lawyerCount > mafiaCount)
        {
            return BadRequest("There can only be zero or Lawyers equal to the Mafia count.");
        }

        // Calculate total configured roles
        int totalRoles =
            mafiaCount +
            detectiveCount +
            doctorCount +
            lawyerCount;

        if (totalRoles > maxPlayers)
        {
            return BadRequest("Configured roles cannot exceed room capacity.");
        }

        // We need at least one Civilian
        if (totalRoles >= maxPlayers)
        {
            return BadRequest("At least one Civilian is required.");
        }

        // Create room
        var room = _roomService.CreateRoom(
            nickname.Trim(),
            maxPlayers,
            mafiaCount,
            detectiveCount,
            doctorCount,
            lawyerCount
        );

        return Ok(new
        {
            Message = "Room created successfully!",
            RoomCode = room.RoomCode,
            HostNickname = nickname.Trim(),
            PlayerId = room.HostPlayerId,
            MaxPlayers = room.MaxPlayers,
            MafiaCount = room.MafiaCount,
            DetectiveCount = room.DetectiveCount,
            DoctorCount = room.DoctorCount,
            LawyerCount = room.LawyerCount,
            LobbyUrl = Url.Action("Lobby", "Room", new { code = room.RoomCode })
        });
    }

    [HttpPost]

    public async Task<IActionResult> Join(string nickname, string roomCode)
    {
        // 1. Validate nickname.
        if (string.IsNullOrWhiteSpace(nickname))
        {
            return BadRequest("Nickname is required.");
        }

        if (nickname.Trim().Length > 20)
        {
            return BadRequest("Nickname cannot exceed 20 characters.");
        }

        // 2. Validate room code.
        if (string.IsNullOrWhiteSpace(roomCode))
        {
            return BadRequest("Room code is required.");
        }

        try
        {
            // 3. Add the player to the room.
            var player = _roomService.JoinRoom(
                roomCode,
                nickname
            );

            // 4. Retrieve the updated room.
            var room = _roomService.GetRoom(roomCode);

            if (room == null)
            {
                return NotFound("Room not found.");
            }

            // 5. Prepare the updated player list.
            var players = room.Players.Select(player => new
            {
                nickname = player.Nickname,
                isHost = player.IsHost,
                isConnected = player.isConnected
            }).ToList();

            // 6. Notify everyone currently connected to this room.
            await _hubContext.Clients
                .Group(room.RoomCode)
                .SendAsync("PlayersUpdated", players);

            // 7. Redirect the new player to the Lobby.
            return RedirectToAction("Lobby", new
            {
                code = room.RoomCode,
                playerId = player.Id
            });
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(ex.Message);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    [HttpGet]
    public IActionResult Lobby(string code, string playerId)
    {
        var room = _roomService.GetRoom(code);

        if (room == null)
        {
            return NotFound("Room not found.");
        }

        // Find the player who is accessing this Lobby.
        var currentPlayer = room.Players
            .FirstOrDefault(p => p.Id == playerId);

        if (currentPlayer == null)
        {
            return Unauthorized("Player not found in this room.");
        }

        // Convert our GameRoom model into a LobbyViewModel.
        var viewModel = new LobbyViewModel
        {
            RoomCode = room.RoomCode,
            PlayerCount = room.Players.Count,
            MaximumPlayers = room.MaxPlayers,
            PlayerId = currentPlayer.Id,
            IsHost = currentPlayer.IsHost,

            Players = room.Players.Select(player =>
                new LobbyPlayerViewModel
                {
                    Nickname = player.Nickname,
                    IsHost = player.IsHost,
                    IsConnected = player.isConnected
                }).ToList()
        };

        return View(viewModel);
    }


    [HttpGet]
    public IActionResult Details(string code)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return BadRequest("Room code is required.");
        }

        var room = _roomService.GetRoom(code);

        if (room == null)
        {
            return NotFound("Room not found.");
        }

        return Ok(new
        {
            RoomCode = room.RoomCode,
            PlayerCount = room.Players.Count,
            IsGameStarted = room.IsGameStarted,

            Players = room.Players.Select(player => new
            {
                player.Nickname,
                player.IsHost,
                player.IsAlive
            })
        });
    }






}

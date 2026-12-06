
using Microsoft.AspNetCore.SignalR;
using Undercover.Web.Services;

namespace Undercover.Web.Hubs;

public class GameHub : Hub
{
    private readonly RoomService _roomService;

    public GameHub(RoomService roomService)
    {
        _roomService = roomService;
    }

    public async Task JoinRoom(string roomCode, string playerId)
    {
        // Find the requested room.
        var room = _roomService.GetRoom(roomCode);

        if (room == null)
        {
            throw new HubException("Room not found.");
        }

        // Verify that this player actually belongs to this room.
        var playerExists = room.Players.Any(
            player => player.Id == playerId
        );

        if (!playerExists)
        {
            throw new HubException(
                "You are not a member of this room."
            );
        }

        // Add this connection to the room's SignalR group.
        await Groups.AddToGroupAsync(
            Context.ConnectionId,
            room.RoomCode
        );
    }
}

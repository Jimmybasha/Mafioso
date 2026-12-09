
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
        Console.WriteLine($"SignalR received room code: '{roomCode}'");
        Console.WriteLine($"SignalR received player ID: '{playerId}'");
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
        // Mark the player as connected.
        var player = room.Players.First(
            p => p.Id == playerId
        );

        player.ConnectionIds.Add(Context.ConnectionId);
        player.isConnected = true;
        // Remember which player and room belong to this connection.
        Context.Items["PlayerId"] = playerId;
        Context.Items["RoomCode"] = room.RoomCode;
        // Add this connection to the room's SignalR group.
        await Groups.AddToGroupAsync(
            Context.ConnectionId,
            room.RoomCode
        );
        // Prepare the updated player list.
        var players = room.Players.Select(player => new
        {
            nickname = player.Nickname,
            isHost = player.IsHost,
            isConnected = player.isConnected
        }).ToList();

        // Notify everyone in the room.
        await Clients.Group(room.RoomCode)
            .SendAsync("PlayersUpdated", players);
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        var playerId = Context.Items["PlayerId"]?.ToString();
        var roomCode = Context.Items["RoomCode"]?.ToString();

        if (playerId != null && roomCode != null)
        {
            var room = _roomService.GetRoom(roomCode);

            if (room != null)
            {
                var player = room.Players.FirstOrDefault(
                    p => p.Id == playerId
                );

                if (player != null)
                {
                    player.ConnectionIds.Remove(Context.ConnectionId);

                    player.isConnected = player.ConnectionIds.Count > 0;
                    var players = room.Players.Select(player => new
                    {
                        nickname = player.Nickname,
                        isHost = player.IsHost,
                        isConnected = player.isConnected
                    }).ToList();

                    await Clients.Group(room.RoomCode)
                        .SendAsync("PlayersUpdated", players);
                }
            }
        }

        // Let SignalR complete its normal disconnect handling.
        await base.OnDisconnectedAsync(exception);
    }


public async Task StartGame()
{
    // Get the room and player identity from this connection.
    var roomCode = Context.Items["RoomCode"]?.ToString();
    var playerId = Context.Items["PlayerId"]?.ToString();

    if (string.IsNullOrEmpty(roomCode) ||
        string.IsNullOrEmpty(playerId))
    {
        throw new HubException("You must join a room first.");
    }

    try
    {
        // Let RoomService validate and start the game.
        _roomService.StartGame(roomCode, playerId);

        // Notify everyone in the room.
        await Clients.Group(roomCode)
            .SendAsync("GameStarted");
    }
    catch (Exception ex) when (
        ex is KeyNotFoundException ||
        ex is UnauthorizedAccessException ||
        ex is InvalidOperationException)
    {
        throw new HubException(ex.Message);
    }
}

}

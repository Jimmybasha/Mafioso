
using Undercover.Web.Models;

namespace Undercover.Web.Services;

public class RoomService
{
    private readonly Dictionary<string, GameRoom> _rooms = new();


    public GameRoom CreateRoom(
    string hostNickname,
    int maxPlayers,
    int mafiaCount,
    int detectiveCount,
    int doctorCount,
    int lawyerCount)
{
    var host = new Player
    {
        Nickname = hostNickname,
        IsHost = true
    };

    var room = new GameRoom
    {
        RoomCode = GenerateRoomCode(),
        HostPlayerId = host.Id,

        // Room capacity
        MaxPlayers = maxPlayers,

        // Host's role configuration
        MafiaCount = mafiaCount,
        DetectiveCount = detectiveCount,
        DoctorCount = doctorCount,
        LawyerCount = lawyerCount
    };

    room.Players.Add(host);

    _rooms.Add(room.RoomCode, room);

    return room;
}


    private string GenerateRoomCode()
    {
        const string characters = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

        string code;

        do
        {
            code = new string(
                Enumerable.Range(0, 6)
                    .Select(_ => characters[Random.Shared.Next(characters.Length)])
                    .ToArray()
            );
        }
        while (_rooms.ContainsKey(code));

        return code;
    }


    public GameRoom? GetRoom(string roomCode)
{
    var code = roomCode.Trim().ToUpperInvariant();

    if (_rooms.TryGetValue(code, out var room))
    {
        return room;
    }

    return null;
}


public Player JoinRoom(string roomCode, string nickname)
{
    // 1. Find the requested room.
    var room = GetRoom(roomCode);

    if (room == null)
    {
        throw new KeyNotFoundException("Room not found.");
    }

    // 2. Check whether the game has already started.
    if (room.IsGameStarted)
    {
        throw new InvalidOperationException(
            "This game has already started."
        );
    }

    // 3. Check whether the room is full.
    if (room.Players.Count >= room.MaxPlayers)
    {
        throw new InvalidOperationException(
            "This room is full."
        );
    }

    // 4. Create a new player.
    var player = new Player
    {
        Nickname = nickname.Trim(),
        IsHost = false
    };

    // 5. Add the player to the room.
    room.Players.Add(player);

    // 6. Return the newly created player.
    return player;
}





}

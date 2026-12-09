
using System.Runtime.InteropServices;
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



    public void StartGame(string roomCode, string playerId)
    {
        // 1. Find the room.
        var room = GetRoom(roomCode);

        if (room == null)
        {
            throw new KeyNotFoundException("Room not found.");
        }

        // 2. Verify that the requester is the host.
        if (room.HostPlayerId != playerId)
        {
            throw new UnauthorizedAccessException(
                "Only the host can start the game."
            );
        }

        // 3. Prevent starting an already running game.
        if (room.IsGameStarted)
        {
            throw new InvalidOperationException(
                "The game has already started."
            );
        }

        // 4. Check the minimum player count.
        if (room.Players.Count < 4)
        {
            throw new InvalidOperationException(
                "At least 4 players are required to start."
            );
        }

        // 5. Calculate the number of configured roles.
        int configuredRoles =
            room.MafiaCount +
            room.DetectiveCount +
            room.DoctorCount +
            room.LawyerCount;

        // 6. Ensure we have enough players for those roles
        //    and at least one Citizen.
        if (configuredRoles >= room.Players.Count)
        {
            throw new InvalidOperationException(
                "There must be at least one Citizen."
            );
        }

        // 7. Build the role list.
        var roles = new List<GameRole>();

        roles.AddRange(
            Enumerable.Repeat(GameRole.Mafia, room.MafiaCount)
        );

        roles.AddRange(
            Enumerable.Repeat(GameRole.Detective, room.DetectiveCount)
        );

        roles.AddRange(
            Enumerable.Repeat(GameRole.Doctor, room.DoctorCount)
        );

        roles.AddRange(
            Enumerable.Repeat(GameRole.Lawyer, room.LawyerCount)
        );

        // 8. Fill the remaining positions with Citizens.
        int citizenCount = room.Players.Count - roles.Count;

        roles.AddRange(
            Enumerable.Repeat(GameRole.Citizen, citizenCount)
        );

        // 9. Randomize the roles.
        roles = roles.OrderBy(_ => Random.Shared.Next()).ToList();
        // 10. Assign one role to each player.
        for (int i = 0; i < room.Players.Count; i++)
        {
            room.Players[i].Role = roles[i];
        }

        // 11. Mark the game as started.
        room.IsGameStarted = true;
    }



}

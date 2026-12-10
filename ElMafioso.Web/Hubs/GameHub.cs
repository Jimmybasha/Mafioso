
using Microsoft.AspNetCore.SignalR;
using Undercover.Web.Models;
using Undercover.Web.Services;

namespace Undercover.Web.Hubs;

public class GameHub : Hub
{
    private readonly RoomService _roomService;

    public GameHub(RoomService roomService)
    {
        _roomService = roomService;
    }

    // =========================================
    // CONNECTION HELPERS
    // =========================================

    private string GetRoomCode()
    {
        return Context.Items["RoomCode"]?.ToString()
            ?? throw new HubException("You must join a room first.");
    }

    private string GetPlayerId()
    {
        return Context.Items["PlayerId"]?.ToString()
            ?? throw new HubException("You must join a room first.");
    }

    private static bool IsGameException(Exception ex)
    {
        return ex is KeyNotFoundException
            or UnauthorizedAccessException
            or InvalidOperationException;
    }

    // =========================================
    // JOIN ROOM / RECONNECT
    // =========================================

    public async Task JoinRoom(string roomCode, string playerId)
    {
        var room = _roomService.GetRoom(roomCode);

        if (room == null)
            throw new HubException("Room not found.");

        var player = room.Players.FirstOrDefault(p => p.Id == playerId);

        if (player == null)
            throw new HubException("You are not a member of this room.");

        player.ConnectionIds.Add(Context.ConnectionId);
        player.isConnected = true;

        Context.Items["PlayerId"] = playerId;
        Context.Items["RoomCode"] = room.RoomCode;

        await Groups.AddToGroupAsync(Context.ConnectionId, room.RoomCode);

        if (player.Role == GameRole.Mafia)
        {
            await Groups.AddToGroupAsync(
                Context.ConnectionId,
                $"{room.RoomCode}_mafia");
        }

        // Restore the phase and round number.
        if (room.CurrentPhase != GamePhase.Lobby &&
            room.CurrentPhase != GamePhase.RoleReveal)
        {
            await Clients.Caller.SendAsync(
                "GamePhaseChanged",
                room.CurrentPhase.ToString(),
                room.DayNumber);
        }

        // Restore the active night role.
        if (room.CurrentPhase == GamePhase.Night)
        {
            if (room.CurrentNightTurn == NightTurn.Dawn)
            {
                await Clients.Caller.SendAsync(
                    "NightTurnStarted",
                    "Dawn");
            }
            else
            {
                GameRole? activeRole = room.CurrentNightTurn switch
                {
                    NightTurn.Mafia => GameRole.Mafia,
                    NightTurn.Lawyer => GameRole.Lawyer,
                    NightTurn.Doctor => GameRole.Doctor,
                    NightTurn.Detective => GameRole.Detective,
                    _ => null
                };

                if (player.IsAlive && player.Role == activeRole)
                {
                    await Clients.Caller.SendAsync(
                        "NightTurnStarted",
                        room.CurrentNightTurn.ToString());
                }
            }

            if (player.IsAlive && player.Role == GameRole.Mafia)
                await SendMafiaBoardToCaller(room.RoomCode);
        }

        // Restore daytime voting status.
        if (room.CurrentPhase == GamePhase.Day)
        {
            await Clients.Caller.SendAsync(
                "GamePhaseChanged",
                room.CurrentPhase.ToString(),
                room.DayNumber);

            await Clients.Caller.SendAsync(
                "DayVoteStatusUpdated",
                _roomService.GetDayVotingStatus(room.RoomCode));
        }

        // Restore a pending day-vote result for reconnecting players.
        if (room.IsDayVoteResultPending &&
            room.PendingDayVoteResult != null)
        {
            await Clients.Caller.SendAsync(
                "DayVoteResolved",
                room.PendingDayVoteResult);
        }

        // Restore a pending night result for reconnecting players.
        if (room.IsNightResultPending &&
            room.PendingNightResult != null)
        {
            await Clients.Caller.SendAsync(
                "DawnResolved",
                room.PendingNightResult);
        }
        // Restore the winner if the game has finished.
        if (room.CurrentPhase == GamePhase.Finished)
        {
            await Clients.Caller.SendAsync(
                "GameFinished",
                room.Winner);
        }

        await BroadcastPlayers(room);
    }

    private async Task BroadcastPlayers(GameRoom room)
    {
        var players = room.Players.Select(p => new
        {
            nickname = p.Nickname,
            isHost = p.IsHost,
            isConnected = p.isConnected,
            isAlive = p.IsAlive,
            id = p.Id,
        }).ToList();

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
                var player = room.Players.FirstOrDefault(p => p.Id == playerId);

                if (player != null)
                {
                    player.ConnectionIds.Remove(Context.ConnectionId);
                    player.isConnected = player.ConnectionIds.Count > 0;

                    await BroadcastPlayers(room);
                }
            }
        }

        await base.OnDisconnectedAsync(exception);
    }

    // =========================================
    // START GAME
    // =========================================

    public async Task StartGame()
    {
        try
        {
            var roomCode = GetRoomCode();

            _roomService.StartGame(roomCode, GetPlayerId());

            var room = _roomService.GetRoom(roomCode)!;

            foreach (var mafia in room.Players.Where(
                p => p.Role == GameRole.Mafia))
            {
                foreach (var connectionId in mafia.ConnectionIds)
                {
                    await Groups.AddToGroupAsync(
                        connectionId,
                        $"{roomCode}_mafia");
                }
            }

            await Clients.Group(roomCode).SendAsync("GameStarted");
        }
        catch (Exception ex) when (IsGameException(ex))
        {
            throw new HubException(ex.Message);
        }
    }




    // =========================================
    // REMATCH
    // =========================================

    public async Task Rematch()
    {
        try
        {
            var roomCode = GetRoomCode();
            var playerId = GetPlayerId();

            var room = _roomService.GetRoom(roomCode)
                ?? throw new KeyNotFoundException("Room not found.");

            // Remove previous Mafia group memberships.
            // They will be added again when the next game starts.
            foreach (var mafia in room.Players.Where(
                p => p.Role == GameRole.Mafia))
            {
                foreach (var connectionId in mafia.ConnectionIds)
                {
                    await Groups.RemoveFromGroupAsync(
                        connectionId,
                        $"{roomCode}_mafia");
                }
            }

            _roomService.ResetForRematch(roomCode, playerId);

            // Tell everyone to return to the same room's lobby.
            await BroadcastPlayers(room);

            await Clients.Group(roomCode).SendAsync(
                "GameResetToLobby",
                room.RoomCode);
        }
        catch (Exception ex) when (IsGameException(ex))
        {
            throw new HubException(ex.Message);
        }
    }

    // =========================================
    // ROLE REVEAL
    // =========================================

    public async Task ConfirmRoleReady()
    {
        try
        {
            var roomCode = GetRoomCode();
            var playerId = GetPlayerId();

            _roomService.ConfirmRoleReady(roomCode, playerId);

            var room = _roomService.GetRoom(roomCode)!;

            int readyPlayers = room.Players.Count(p => p.HasConfirmedRole);
            int totalPlayers = room.Players.Count;

            await Clients.Group(roomCode).SendAsync(
                "RoleRevealStatusUpdated",
                readyPlayers,
                totalPlayers);

            if (_roomService.AreAllPlayersReady(roomCode))
            {
                _roomService.StartFirstNight(roomCode);

                await Clients.Group(roomCode).SendAsync(
                    "GamePhaseChanged",
                    room.CurrentPhase.ToString(),
                    room.DayNumber);

                await NotifyNightTurn(room);
                await BroadcastMafiaBoard(roomCode);
            }
        }
        catch (Exception ex) when (IsGameException(ex))
        {
            throw new HubException(ex.Message);
        }
    }

    // =========================================
    // NIGHT TURN PROGRESSION
    // =========================================

    private async Task NotifyNightTurn(GameRoom room)
    {
        await Clients.Group(room.RoomCode).SendAsync(
            "NightTurnChanged",
            room.CurrentNightTurn.ToString());

        if (room.CurrentNightTurn == NightTurn.Dawn)
        {
            await ResolveDawn(room);
            return;
        }

        GameRole requiredRole = room.CurrentNightTurn switch
        {
            NightTurn.Mafia => GameRole.Mafia,
            NightTurn.Lawyer => GameRole.Lawyer,
            NightTurn.Doctor => GameRole.Doctor,
            NightTurn.Detective => GameRole.Detective,
            _ => throw new InvalidOperationException("Invalid night turn.")
        };

        foreach (var player in room.Players.Where(
            p => p.IsAlive && p.Role == requiredRole))
        {
            foreach (var connectionId in player.ConnectionIds)
            {
                await Clients.Client(connectionId).SendAsync(
                    "NightTurnStarted",
                    room.CurrentNightTurn.ToString());
            }
        }

        Console.WriteLine($"[NIGHT] Active turn: {room.CurrentNightTurn}");
    }

    // =========================================
    // DAWN RESOLUTION
    // =========================================
    private async Task ResolveDawn(GameRoom room)
    {
        var result = _roomService.ResolveDawn(room.RoomCode);

        await Clients.Group(room.RoomCode).SendAsync(
            "DawnResolved",
            result);

        await BroadcastPlayers(room);

        // Do not advance to Day here.
        // Everyone must acknowledge the night result first.
    }


    public async Task AcknowledgeNightResult()
    {
        try
        {
            var roomCode = GetRoomCode();

            bool everyoneAcknowledged =
                _roomService.AcknowledgeNightResult(
                    roomCode,
                    GetPlayerId());

            var room = _roomService.GetRoom(roomCode)!;

            int connectedPlayers = room.Players.Count(p =>
                p.ConnectionIds.Count > 0);

            int acknowledgedPlayers = everyoneAcknowledged
                ? connectedPlayers
                : room.Players.Count(p =>
                    p.ConnectionIds.Count > 0 &&
                    room.NightResultAcknowledgements.Contains(p.Id));

            await Clients.Group(roomCode).SendAsync(
                "NightResultAcknowledgementStatusUpdated",
                acknowledgedPlayers,
                connectedPlayers);

            if (!everyoneAcknowledged)
                return;

            // IMPORTANT: Tell every browser to change phase first.
            await Clients.Group(roomCode).SendAsync(
                "GamePhaseChanged",
                room.CurrentPhase.ToString(),
                room.DayNumber);

            await BroadcastPlayers(room);

            if (room.CurrentPhase == GamePhase.Finished)
            {
                await Clients.Group(roomCode).SendAsync(
                    "GameFinished",
                    room.Winner);

                return;
            }

            await Clients.Group(roomCode).SendAsync(
                "DayVoteStatusUpdated",
                _roomService.GetDayVotingStatus(roomCode));
        }
        catch (Exception ex) when (IsGameException(ex))
        {
            throw new HubException(ex.Message);
        }
    }
    // =========================================
    // MAFIA BOARD
    // =========================================

    private async Task BroadcastMafiaBoard(string roomCode)
    {
        var status = _roomService.GetMafiaVotingStatus(roomCode);

        await Clients.Group($"{roomCode}_mafia")
            .SendAsync("MafiaBoardUpdated", status);
    }

    private async Task SendMafiaBoardToCaller(string roomCode)
    {
        var status = _roomService.GetMafiaVotingStatus(roomCode);

        await Clients.Caller.SendAsync("MafiaBoardUpdated", status);
    }

    // =========================================
    // MAFIA ACTIONS
    // =========================================

    public Task<object> GetMafiaTargets()
    {
        var room = _roomService.GetRoom(GetRoomCode())
            ?? throw new HubException("Room not found.");

        var player = room.Players.FirstOrDefault(p => p.Id == GetPlayerId());

        if (player == null ||
            !player.IsAlive ||
            player.Role != GameRole.Mafia ||
            room.CurrentPhase != GamePhase.Night ||
            room.CurrentNightTurn != NightTurn.Mafia)
        {
            throw new HubException("You cannot access Mafia targets right now.");
        }

        object targets = room.Players
            .Where(p => p.IsAlive && p.Role != GameRole.Mafia)
            .Select(p => new { id = p.Id, nickname = p.Nickname })
            .ToList();

        return Task.FromResult(targets);
    }

    public async Task SelectMafiaTarget(string targetPlayerId)
    {
        try
        {
            var roomCode = GetRoomCode();

            _roomService.SubmitMafiaVote(
                roomCode,
                GetPlayerId(),
                targetPlayerId);

            await BroadcastMafiaBoard(roomCode);
        }
        catch (Exception ex) when (IsGameException(ex))
        {
            throw new HubException(ex.Message);
        }
    }

    public async Task ConfirmMafiaVote()
    {
        try
        {
            var roomCode = GetRoomCode();

            _roomService.ConfirmMafiaVote(
                roomCode,
                GetPlayerId());

            var room = _roomService.GetRoom(roomCode)!;

            await BroadcastMafiaBoard(roomCode);

            if (room.CurrentNightTurn != NightTurn.Mafia)
                await NotifyNightTurn(room);
        }
        catch (Exception ex) when (IsGameException(ex))
        {
            throw new HubException(ex.Message);
        }
    }

    // =========================================
    // LAWYER ACTIONS
    // =========================================

    public Task<object> GetLawyerTargets()
    {
        var room = _roomService.GetRoom(GetRoomCode())
            ?? throw new HubException("Room not found.");

        var player = room.Players.FirstOrDefault(p => p.Id == GetPlayerId());

        if (player == null ||
            !player.IsAlive ||
            player.Role != GameRole.Lawyer ||
            room.CurrentPhase != GamePhase.Night ||
            room.CurrentNightTurn != NightTurn.Lawyer)
        {
            throw new HubException("You cannot access Lawyer targets right now.");
        }

        object targets = room.Players
            .Where(p => p.IsAlive)
            .Select(p => new { id = p.Id, nickname = p.Nickname })
            .ToList();

        return Task.FromResult(targets);
    }

    public void SelectLawyerTarget(string targetPlayerId)
    {
        try
        {
            _roomService.SubmitLawyerGuess(
                GetRoomCode(),
                GetPlayerId(),
                targetPlayerId);
        }
        catch (Exception ex) when (IsGameException(ex))
        {
            throw new HubException(ex.Message);
        }
    }

    public async Task ConfirmLawyerGuess()
    {
        try
        {
            var roomCode = GetRoomCode();

            _roomService.ConfirmLawyerGuess(
                roomCode,
                GetPlayerId());

            await NotifyNightTurn(_roomService.GetRoom(roomCode)!);
        }
        catch (Exception ex) when (IsGameException(ex))
        {
            throw new HubException(ex.Message);
        }
    }

    // =========================================
    // DOCTOR ACTIONS
    // =========================================

    public Task<object> GetDoctorTargets()
    {
        var room = _roomService.GetRoom(GetRoomCode())
            ?? throw new HubException("Room not found.");

        var player = room.Players.FirstOrDefault(p => p.Id == GetPlayerId());

        if (player == null ||
            !player.IsAlive ||
            player.Role != GameRole.Doctor ||
            room.CurrentPhase != GamePhase.Night ||
            room.CurrentNightTurn != NightTurn.Doctor)
        {
            throw new HubException("You cannot access Doctor targets right now.");
        }

        object targets = room.Players
            .Where(p => p.IsAlive)
            .Select(p => new { id = p.Id, nickname = p.Nickname })
            .ToList();

        return Task.FromResult(targets);
    }

    public void SelectDoctorTarget(string targetPlayerId)
    {
        try
        {
            _roomService.SubmitDoctorProtection(
                GetRoomCode(),
                GetPlayerId(),
                targetPlayerId);
        }
        catch (Exception ex) when (IsGameException(ex))
        {
            throw new HubException(ex.Message);
        }
    }

    public async Task ConfirmDoctorProtection()
    {
        try
        {
            var roomCode = GetRoomCode();

            _roomService.ConfirmDoctorProtection(
                roomCode,
                GetPlayerId());

            await NotifyNightTurn(_roomService.GetRoom(roomCode)!);
        }
        catch (Exception ex) when (IsGameException(ex))
        {
            throw new HubException(ex.Message);
        }
    }

    // =========================================
    // DETECTIVE ACTIONS
    // =========================================

    public Task<object> GetDetectiveTargets()
    {
        var room = _roomService.GetRoom(GetRoomCode())
            ?? throw new HubException("Room not found.");

        var player = room.Players.FirstOrDefault(p => p.Id == GetPlayerId());

        if (player == null ||
            !player.IsAlive ||
            player.Role != GameRole.Detective ||
            room.CurrentPhase != GamePhase.Night ||
            room.CurrentNightTurn != NightTurn.Detective)
        {
            throw new HubException("You cannot access Detective targets right now.");
        }

        object targets = room.Players
            .Where(p => p.IsAlive && p.Id != player.Id)
            .Select(p => new { id = p.Id, nickname = p.Nickname })
            .ToList();

        return Task.FromResult(targets);
    }

    public void SelectDetectiveTarget(string targetPlayerId)
    {
        try
        {
            _roomService.SubmitDetectiveInvestigation(
                GetRoomCode(),
                GetPlayerId(),
                targetPlayerId);
        }
        catch (Exception ex) when (IsGameException(ex))
        {
            throw new HubException(ex.Message);
        }
    }

    public async Task ConfirmDetectiveInvestigation()
    {
        try
        {
            var roomCode = GetRoomCode();

            bool isMafia = _roomService.ConfirmDetectiveInvestigation(
                roomCode,
                GetPlayerId());

            // Only the Detective receives this result.
            await Clients.Caller.SendAsync(
                "DetectiveInvestigationResult",
                isMafia ? "MAFIA" : "INNOCENT");

            await NotifyNightTurn(_roomService.GetRoom(roomCode)!);
        }
        catch (Exception ex) when (IsGameException(ex))
        {
            throw new HubException(ex.Message);
        }
    }


    public async Task AcknowledgeDetectiveInvestigation()
    {
        try
        {
            var roomCode = GetRoomCode();

            bool everyoneAcknowledged =
                _roomService.AcknowledgeDetectiveInvestigation(
                    roomCode,
                    GetPlayerId());

            // Wait until every living Detective has reviewed their result.
            if (!everyoneAcknowledged)
                return;

            var room = _roomService.GetRoom(roomCode)!;

            // Now the game can proceed to the next night turn.
            await NotifyNightTurn(room);
        }
        catch (Exception ex) when (IsGameException(ex))
        {
            throw new HubException(ex.Message);
        }
    }

    // =========================================
    // DAYTIME VOTING
    // =========================================


    public Task<object> GetDayVoteTargets()
    {
        try
        {
            var roomCode = GetRoomCode();
            var playerId = GetPlayerId();

            var room = _roomService.GetRoom(roomCode)
                ?? throw new KeyNotFoundException("Room not found.");

            var player = room.Players.FirstOrDefault(
                p => p.Id == playerId);

            if (player == null)
                throw new UnauthorizedAccessException(
                    "You are not a member of this room.");

            // Eliminated players can watch voting,
            // but they cannot receive voting targets.
            if (!player.IsAlive)
            {
                return Task.FromResult<object>(new
                {
                    isAlive = false,
                    targets = Array.Empty<object>()
                });
            }

            var targets = _roomService.GetDayVoteTargets(
                roomCode,
                playerId);

            return Task.FromResult<object>(new
            {
                isAlive = true,
                targets
            });
        }
        catch (Exception ex) when (IsGameException(ex))
        {
            throw new HubException(ex.Message);
        }
    }


    public async Task SelectDayVote(string targetPlayerId)
    {
        try
        {
            var roomCode = GetRoomCode();

            _roomService.SubmitDayVote(
                roomCode,
                GetPlayerId(),
                targetPlayerId);

            await BroadcastDayVoteStatus(roomCode);
        }
        catch (Exception ex) when (IsGameException(ex))
        {
            throw new HubException(ex.Message);
        }
    }

    public async Task SkipDayVote()
    {
        try
        {
            var roomCode = GetRoomCode();

            _roomService.SubmitDaySkip(
                roomCode,
                GetPlayerId());

            await BroadcastDayVoteStatus(roomCode);
        }
        catch (Exception ex) when (IsGameException(ex))
        {
            throw new HubException(ex.Message);
        }
    }
    public async Task ConfirmDayVote()
    {
        try
        {
            var roomCode = GetRoomCode();

            bool everyoneConfirmed = _roomService.ConfirmDayVote(
                roomCode,
                GetPlayerId());

            await BroadcastDayVoteStatus(roomCode);

            if (!everyoneConfirmed)
                return;

            var result = _roomService.ResolveDayVote(roomCode);
            var room = _roomService.GetRoom(roomCode)!;

            // Show the result to every player.
            // The game remains paused until everyone acknowledges it.
            await Clients.Group(roomCode).SendAsync(
                "DayVoteResolved",
                result);

            await BroadcastPlayers(room);
        }
        catch (Exception ex) when (IsGameException(ex))
        {
            throw new HubException(ex.Message);
        }
    }
    public async Task AcknowledgeDayVoteResult()
    {
        try
        {
            var roomCode = GetRoomCode();

            bool everyoneAcknowledged =
                _roomService.AcknowledgeDayVoteResult(
                    roomCode,
                    GetPlayerId());

            if (!everyoneAcknowledged)
                return;

            var room = _roomService.GetRoom(roomCode)!;

            await BroadcastPlayers(room);

            if (room.CurrentPhase == GamePhase.Finished)
            {
                await Clients.Group(roomCode).SendAsync(
                    "GameFinished",
                    room.Winner);

                return;
            }

            // Everyone has acknowledged the result.
            // Now the next night can begin.
            await Clients.Group(roomCode).SendAsync(
                "GamePhaseChanged",
                room.CurrentPhase.ToString(),
                room.DayNumber);

            await NotifyNightTurn(room);
            await BroadcastMafiaBoard(roomCode);
        }
        catch (Exception ex) when (IsGameException(ex))
        {
            throw new HubException(ex.Message);
        }
    }
    private async Task BroadcastDayVoteStatus(string roomCode)
    {
        await Clients.Group(roomCode).SendAsync(
            "DayVoteStatusUpdated",
            _roomService.GetDayVotingStatus(roomCode));
    }

    public async Task<bool> ConfirmLawyerGuessWithResult()
    {
        string roomCode = GetRoomCode();
        string playerId = GetPlayerId();

        bool isCorrect = _roomService.GetLawyerGuessOutcome(
            roomCode,
            playerId);

        await ConfirmLawyerGuess();

        return isCorrect;
    }
}


using Undercover.Web.Models;

namespace Undercover.Web.Services;

public class RoomService
{
    private readonly Dictionary<string, GameRoom> _rooms = new();

    // =========================================
    // ROOM CREATION
    // =========================================

    public GameRoom CreateRoom(
        string hostNickname,
        int maxPlayers,
        int mafiaCount,
        int detectiveCount,
        int doctorCount,
        int lawyerCount)
    {
        if (string.IsNullOrWhiteSpace(hostNickname))
            throw new InvalidOperationException("Enter a nickname.");

        if (maxPlayers < 4)
            throw new InvalidOperationException("A room must allow at least 4 players.");

        if (mafiaCount < 1 || detectiveCount < 0 ||
            doctorCount < 0 || lawyerCount < 0)
            throw new InvalidOperationException("Invalid role configuration.");

        var host = new Player
        {
            Nickname = hostNickname.Trim(),
            IsHost = true
        };

        var room = new GameRoom
        {
            RoomCode = GenerateRoomCode(),
            HostPlayerId = host.Id,
            MaxPlayers = maxPlayers,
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
        if (string.IsNullOrWhiteSpace(roomCode))
            return null;

        return _rooms.TryGetValue(
            roomCode.Trim().ToUpperInvariant(),
            out var room)
                ? room
                : null;
    }

    // =========================================
    // JOIN ROOM
    // =========================================

    public Player JoinRoom(string roomCode, string nickname)
    {
        var room = GetRoom(roomCode);

        if (room == null)
            throw new KeyNotFoundException("Room not found.");

        if (room.IsGameStarted)
            throw new InvalidOperationException("This game has already started.");

        if (room.Players.Count >= room.MaxPlayers)
            throw new InvalidOperationException("This room is full.");

        if (string.IsNullOrWhiteSpace(nickname))
            throw new InvalidOperationException("Enter a nickname.");

        if (room.Players.Any(p =>
            p.Nickname.Equals(nickname.Trim(), StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("That nickname is already taken.");

        var player = new Player
        {
            Nickname = nickname.Trim()
        };

        room.Players.Add(player);

        return player;
    }

    // =========================================
    // START GAME
    // =========================================

    public void StartGame(string roomCode, string playerId)
    {
        var room = GetRoom(roomCode);

        if (room == null)
            throw new KeyNotFoundException("Room not found.");

        if (room.HostPlayerId != playerId)
            throw new UnauthorizedAccessException("Only the host can start the game.");

        if (room.IsGameStarted)
            throw new InvalidOperationException("The game has already started.");

        if (room.Players.Count < 4)
            throw new InvalidOperationException("At least 4 players are required.");

        int configuredRoles =
            room.MafiaCount +
            room.DetectiveCount +
            room.DoctorCount +
            room.LawyerCount;

        if (configuredRoles >= room.Players.Count)
            throw new InvalidOperationException("There must be at least one Citizen.");

        var roles = new List<GameRole>();

        roles.AddRange(Enumerable.Repeat(GameRole.Mafia, room.MafiaCount));
        roles.AddRange(Enumerable.Repeat(GameRole.Detective, room.DetectiveCount));
        roles.AddRange(Enumerable.Repeat(GameRole.Doctor, room.DoctorCount));
        roles.AddRange(Enumerable.Repeat(GameRole.Lawyer, room.LawyerCount));

        int citizenCount = room.Players.Count - roles.Count;

        roles.AddRange(Enumerable.Repeat(GameRole.Citizen, citizenCount));

        roles = roles.OrderBy(_ => Random.Shared.Next()).ToList();

        for (int i = 0; i < room.Players.Count; i++)
        {
            var player = room.Players[i];

            player.Role = roles[i];
            player.IsAlive = true;
            player.HasConfirmedRole = false;
        }

        room.IsGameStarted = true;
        room.CurrentPhase = GamePhase.RoleReveal;
        room.DayNumber = 0;
        room.CurrentNightTurn = NightTurn.Mafia;
        room.Winner = null;
        room.NightActions.Clear();
    }

    // =========================================
    // ROLE REVEAL
    // =========================================

    public void ConfirmRoleReady(string roomCode, string playerId)
    {
        var room = GetRoom(roomCode);

        if (room == null)
            throw new KeyNotFoundException("Room not found.");

        if (room.CurrentPhase != GamePhase.RoleReveal)
            throw new InvalidOperationException("Role reveal is not active.");

        var player = GetPlayer(room, playerId);

        if (player.HasConfirmedRole)
            return;

        player.HasConfirmedRole = true;
    }

    public bool AreAllPlayersReady(string roomCode)
    {
        var room = GetRoom(roomCode)
            ?? throw new KeyNotFoundException("Room not found.");

        return room.Players.All(p => p.HasConfirmedRole);
    }

    public void StartFirstNight(string roomCode)
    {
        var room = GetRoom(roomCode)
            ?? throw new KeyNotFoundException("Room not found.");

        if (room.CurrentPhase != GamePhase.RoleReveal)
            throw new InvalidOperationException("The game is not in role reveal.");

        if (!room.Players.All(p => p.HasConfirmedRole))
            throw new InvalidOperationException("Not everyone is ready.");

        room.DayNumber = 1;
        room.CurrentPhase = GamePhase.Night;
        room.CurrentNightTurn = NightTurn.Mafia;
    }

    // =========================================
    // COMMON HELPERS
    // =========================================

    private Player GetPlayer(GameRoom room, string playerId)
    {
        return room.Players.FirstOrDefault(p => p.Id == playerId)
            ?? throw new KeyNotFoundException("Player not found.");
    }

    private Player GetLivingRolePlayer(
        GameRoom room,
        string playerId,
        GameRole role)
    {
        var player = GetPlayer(room, playerId);

        if (!player.IsAlive || player.Role != role)
            throw new UnauthorizedAccessException(
                $"Only living {role} players can perform this action.");

        return player;
    }

    private void EnsureNightTurn(GameRoom room, NightTurn turn)
    {
        if (room.CurrentPhase != GamePhase.Night ||
            room.CurrentNightTurn != turn)
        {
            throw new InvalidOperationException(
                $"It is not the {turn} turn.");
        }
    }

    private NightAction? FindAction(
        GameRoom room,
        string actorId,
        NightActionType type)
    {
        return room.NightActions.FirstOrDefault(a =>
            a.ActorPlayerId == actorId &&
            a.ActionType == type &&
            a.DayNumber == room.DayNumber);
    }

    private void SubmitNightAction(
        GameRoom room,
        string actorId,
        string targetId,
        NightActionType type)
    {
        var target = GetPlayer(room, targetId);

        if (!target.IsAlive)
            throw new InvalidOperationException("You cannot select a dead player.");

        var existing = FindAction(room, actorId, type);

        if (existing != null && existing.IsConfirmed)
            throw new InvalidOperationException("Your action is already confirmed.");

        if (existing != null)
        {
            existing.TargetPlayerId = targetId;
            return;
        }

        room.NightActions.Add(new NightAction
        {
            ActorPlayerId = actorId,
            TargetPlayerId = targetId,
            ActionType = type,
            DayNumber = room.DayNumber
        });
    }

    private NightAction ConfirmNightAction(
        GameRoom room,
        string actorId,
        NightActionType type)
    {
        var action = FindAction(room, actorId, type);

        if (action == null)
            throw new InvalidOperationException("Select a player first.");

        if (action.IsConfirmed)
            throw new InvalidOperationException("Your action is already confirmed.");

        action.IsConfirmed = true;

        return action;
    }

    // =========================================
    // MAFIA VOTING
    // =========================================

    public void SubmitMafiaVote(
        string roomCode,
        string mafiaPlayerId,
        string targetPlayerId)
    {
        var room = GetRoom(roomCode)
            ?? throw new KeyNotFoundException("Room not found.");

        EnsureNightTurn(room, NightTurn.Mafia);

        var mafia = GetLivingRolePlayer(
            room, mafiaPlayerId, GameRole.Mafia);

        var target = GetPlayer(room, targetPlayerId);

        if (!target.IsAlive)
            throw new InvalidOperationException("Target is dead.");

        if (target.Role == GameRole.Mafia)
            throw new InvalidOperationException("You cannot target a Mafia teammate.");

        SubmitNightAction(
            room,
            mafia.Id,
            target.Id,
            NightActionType.MafiaVote);
    }

    public void ConfirmMafiaVote(string roomCode, string mafiaPlayerId)
    {
        var room = GetRoom(roomCode)
            ?? throw new KeyNotFoundException("Room not found.");

        EnsureNightTurn(room, NightTurn.Mafia);

        GetLivingRolePlayer(room, mafiaPlayerId, GameRole.Mafia);

        ConfirmNightAction(
            room,
            mafiaPlayerId,
            NightActionType.MafiaVote);

        int totalMafia = room.Players.Count(p =>
            p.IsAlive && p.Role == GameRole.Mafia);

        int confirmedMafia = room.NightActions.Count(a =>
            a.ActionType == NightActionType.MafiaVote &&
            a.DayNumber == room.DayNumber &&
            a.IsConfirmed &&
            room.Players.Any(p =>
                p.Id == a.ActorPlayerId &&
                p.IsAlive &&
                p.Role == GameRole.Mafia));

        Console.WriteLine($"[MAFIA] {confirmedMafia}/{totalMafia} confirmed.");

        if (confirmedMafia == totalMafia)
            AdvanceNightTurn(room);
    }

    public object GetMafiaVotingStatus(string roomCode)
    {
        var room = GetRoom(roomCode)
            ?? throw new KeyNotFoundException("Room not found.");

        return room.Players
            .Where(p => p.IsAlive && p.Role == GameRole.Mafia)
            .Select(p =>
            {
                var action = FindAction(
                    room, p.Id, NightActionType.MafiaVote);

                var target = action == null
                    ? null
                    : room.Players.FirstOrDefault(
                        x => x.Id == action.TargetPlayerId);

                return new
                {
                    nickname = p.Nickname,
                    targetNickname = target?.Nickname ?? "NOT SELECTED",
                    hasSelected = action != null,
                    isConfirmed = action?.IsConfirmed ?? false
                };
            })
            .ToList();
    }

    // =========================================
    // LAWYER
    // =========================================

    public void SubmitLawyerGuess(
        string roomCode,
        string lawyerPlayerId,
        string targetPlayerId)
    {
        var room = GetRoom(roomCode)
            ?? throw new KeyNotFoundException("Room not found.");

        EnsureNightTurn(room, NightTurn.Lawyer);

        GetLivingRolePlayer(room, lawyerPlayerId, GameRole.Lawyer);

        SubmitNightAction(
            room,
            lawyerPlayerId,
            targetPlayerId,
            NightActionType.LawyerAction);
    }

    public void ConfirmLawyerGuess(
        string roomCode,
        string lawyerPlayerId)
    {
        var room = GetRoom(roomCode)
            ?? throw new KeyNotFoundException("Room not found.");

        EnsureNightTurn(room, NightTurn.Lawyer);

        GetLivingRolePlayer(room, lawyerPlayerId, GameRole.Lawyer);

        ConfirmNightAction(
            room,
            lawyerPlayerId,
            NightActionType.LawyerAction);

        AdvanceNightTurn(room);
    }

    // =========================================
    // DOCTOR
    // =========================================

    public void SubmitDoctorProtection(
        string roomCode,
        string doctorPlayerId,
        string targetPlayerId)
    {
        var room = GetRoom(roomCode)
            ?? throw new KeyNotFoundException("Room not found.");

        EnsureNightTurn(room, NightTurn.Doctor);

        GetLivingRolePlayer(room, doctorPlayerId, GameRole.Doctor);

        // The Doctor may protect themselves or Mafia.
        SubmitNightAction(
            room,
            doctorPlayerId,
            targetPlayerId,
            NightActionType.DoctorProtection);
    }

    public void ConfirmDoctorProtection(
        string roomCode,
        string doctorPlayerId)
    {
        var room = GetRoom(roomCode)
            ?? throw new KeyNotFoundException("Room not found.");

        EnsureNightTurn(room, NightTurn.Doctor);

        GetLivingRolePlayer(room, doctorPlayerId, GameRole.Doctor);

        ConfirmNightAction(
            room,
            doctorPlayerId,
            NightActionType.DoctorProtection);

        AdvanceNightTurn(room);
    }

    // =========================================
    // DETECTIVE
    // =========================================

    public void SubmitDetectiveInvestigation(
        string roomCode,
        string detectivePlayerId,
        string targetPlayerId)
    {
        var room = GetRoom(roomCode)
            ?? throw new KeyNotFoundException("Room not found.");

        EnsureNightTurn(room, NightTurn.Detective);

        GetLivingRolePlayer(
            room, detectivePlayerId, GameRole.Detective);

        if (detectivePlayerId == targetPlayerId)
            throw new InvalidOperationException("You cannot investigate yourself.");

        SubmitNightAction(
            room,
            detectivePlayerId,
            targetPlayerId,
            NightActionType.DetectiveInvestigation);
    }

    public bool ConfirmDetectiveInvestigation(
        string roomCode,
        string detectivePlayerId)
    {
        var room = GetRoom(roomCode)
            ?? throw new KeyNotFoundException("Room not found.");

        EnsureNightTurn(room, NightTurn.Detective);

        GetLivingRolePlayer(
            room, detectivePlayerId, GameRole.Detective);

        var action = ConfirmNightAction(
            room,
            detectivePlayerId,
            NightActionType.DetectiveInvestigation);

        var target = GetPlayer(room, action.TargetPlayerId);

        if (!target.IsAlive)
            throw new InvalidOperationException("The selected player is no longer alive.");

        bool lawyerGuessedDetective = room.NightActions.Any(a =>
            a.ActionType == NightActionType.LawyerAction &&
            a.DayNumber == room.DayNumber &&
            a.IsConfirmed &&
            a.TargetPlayerId == detectivePlayerId &&
            room.Players.Any(p =>
                p.Id == a.ActorPlayerId &&
                p.IsAlive &&
                p.Role == GameRole.Lawyer));

        bool resultIsMafia =
            target.Role == GameRole.Mafia &&
            !lawyerGuessedDetective;



        return resultIsMafia;
    }

    // =========================================
    // NIGHT TURN PROGRESSION
    // =========================================
    public bool AcknowledgeDetectiveInvestigation(
        string roomCode,
        string detectivePlayerId)
    {
        var room = GetRoom(roomCode)
            ?? throw new KeyNotFoundException("Room not found.");

        EnsureNightTurn(room, NightTurn.Detective);

        GetLivingRolePlayer(
            room,
            detectivePlayerId,
            GameRole.Detective);

        var action = FindAction(
            room,
            detectivePlayerId,
            NightActionType.DetectiveInvestigation);

        if (action == null || !action.IsConfirmed)
        {
            throw new InvalidOperationException(
                "You must complete your investigation first.");
        }

        room.DetectiveResultAcknowledgements.Add(detectivePlayerId);

        var livingDetectives = room.Players
            .Where(p => p.IsAlive && p.Role == GameRole.Detective)
            .ToList();

        bool everyoneAcknowledged = livingDetectives.All(detective =>
            room.DetectiveResultAcknowledgements.Contains(detective.Id));

        if (!everyoneAcknowledged)
            return false;

        room.DetectiveResultAcknowledgements.Clear();

        AdvanceNightTurn(room);

        return true;
    }
    private void AdvanceNightTurn(GameRoom room)
    {
        var turns = new[]
        {
            NightTurn.Lawyer,
            NightTurn.Doctor,
            NightTurn.Detective
        };

        int currentIndex = Array.IndexOf(
            turns, room.CurrentNightTurn);

        for (int i = currentIndex + 1; i < turns.Length; i++)
        {
            var nextTurn = turns[i];

            GameRole requiredRole = nextTurn switch
            {
                NightTurn.Lawyer => GameRole.Lawyer,
                NightTurn.Doctor => GameRole.Doctor,
                NightTurn.Detective => GameRole.Detective,
                _ => throw new InvalidOperationException("Invalid night turn.")
            };

            bool roleAlive = room.Players.Any(p =>
                p.IsAlive && p.Role == requiredRole);

            if (roleAlive)
            {
                room.CurrentNightTurn = nextTurn;
                return;
            }
        }

        room.CurrentNightTurn = NightTurn.Dawn;
    }

    // =========================================
    // DAWN RESOLUTION
    // =========================================

    // =========================================
    // DAWN RESOLUTION
    // =========================================

    public object ResolveDawn(string roomCode)
    {
        var room = GetRoom(roomCode)
            ?? throw new KeyNotFoundException("Room not found.");

        // If Dawn was already resolved, return the existing result.
        if (room.IsNightResultPending &&
            room.PendingNightResult != null)
        {
            return room.PendingNightResult;
        }

        if (room.CurrentPhase != GamePhase.Night ||
            room.CurrentNightTurn != NightTurn.Dawn)
        {
            throw new InvalidOperationException("It is not time for Dawn.");
        }

        var mafiaVotes = room.NightActions
            .Where(a =>
                a.ActionType == NightActionType.MafiaVote &&
                a.DayNumber == room.DayNumber &&
                a.IsConfirmed &&
                room.Players.Any(p =>
                    p.Id == a.ActorPlayerId &&
                    p.IsAlive &&
                    p.Role == GameRole.Mafia))
            .ToList();

        string? eliminatedPlayerId = null;

        if (mafiaVotes.Count > 0)
        {
            var voteCounts = mafiaVotes
                .GroupBy(a => a.TargetPlayerId)
                .Select(g => new
                {
                    TargetId = g.Key,
                    Votes = g.Count()
                })
                .ToList();

            int highestVotes = voteCounts.Max(v => v.Votes);

            var leaders = voteCounts
                .Where(v => v.Votes == highestVotes)
                .ToList();

            // A tie means nobody is selected.
            if (leaders.Count == 1)
                eliminatedPlayerId = leaders[0].TargetId;
        }

        bool protectedByDoctor = false;
        Player? eliminatedPlayer = null;

        if (eliminatedPlayerId != null)
        {
            var protection = room.NightActions.FirstOrDefault(a =>
                a.ActionType == NightActionType.DoctorProtection &&
                a.DayNumber == room.DayNumber &&
                a.IsConfirmed &&
                a.TargetPlayerId == eliminatedPlayerId &&
                room.Players.Any(p =>
                    p.Id == a.ActorPlayerId &&
                    p.IsAlive &&
                    p.Role == GameRole.Doctor));

            protectedByDoctor = protection != null;

            if (!protectedByDoctor)
            {
                eliminatedPlayer = room.Players.FirstOrDefault(p =>
                    p.Id == eliminatedPlayerId && p.IsAlive);

                if (eliminatedPlayer != null)
                    eliminatedPlayer.IsAlive = false;
            }
        }

        string message;

        if (eliminatedPlayer != null)
            message = $"{eliminatedPlayer.Nickname} was eliminated during the night.";
        else
            message = "Nobody was eliminated during the night.";

        string? winner = CheckWinner(room);

        // Store the winner, but do not finish the game yet.
        // Everyone must acknowledge the night result first.
        room.Winner = winner;

        var result = new
        {
            roundNumber = room.DayNumber,
            eliminatedNickname = eliminatedPlayer?.Nickname,
            message,
            winner,
            phase = "NightResult"
        };

        // Pause the game until everyone acknowledges.
        room.IsNightResultPending = true;
        room.NightResultAcknowledgements.Clear();
        room.PendingNightResult = result;

        Console.WriteLine($"[DAWN] {message}");
        Console.WriteLine("[DAWN] Waiting for player acknowledgements.");

        return result;
    }


    // =========================================
    // NIGHT RESULT ACKNOWLEDGEMENT
    // =========================================
    public bool AcknowledgeNightResult(
        string roomCode,
        string playerId)
    {
        var room = GetRoom(roomCode)
            ?? throw new KeyNotFoundException("Room not found.");

        if (!room.IsNightResultPending ||
            room.PendingNightResult == null)
        {
            throw new InvalidOperationException(
                "There is no pending night result.");
        }

        GetPlayer(room, playerId);

        room.NightResultAcknowledgements.Add(playerId);

        // Only currently connected players must acknowledge.
        var connectedPlayerIds = room.Players
            .Where(p => p.ConnectionIds.Count > 0)
            .Select(p => p.Id)
            .ToList();

        bool everyoneAcknowledged = connectedPlayerIds.All(id =>
            room.NightResultAcknowledgements.Contains(id));

        if (!everyoneAcknowledged)
            return false;

        // Everyone acknowledged. Continue to the next phase.
        room.IsNightResultPending = false;

        room.CurrentPhase = room.Winner != null
            ? GamePhase.Finished
            : GamePhase.Day;

        room.PendingNightResult = null;

        Console.WriteLine(
            $"[DAWN] All connected players acknowledged. Next phase: {room.CurrentPhase}");

        return true;
    }
    // =========================================
    // DAYTIME VOTING
    // =========================================

    public object GetDayVoteTargets(string roomCode, string playerId)
    {
        var room = GetRoom(roomCode)
            ?? throw new KeyNotFoundException("Room not found.");

        if (room.CurrentPhase != GamePhase.Day)
            throw new InvalidOperationException("Daytime voting is not active.");

        var player = GetPlayer(room, playerId);

        if (!player.IsAlive)
            throw new UnauthorizedAccessException(
                "Dead players cannot vote.");

        return room.Players
            .Where(p => p.IsAlive && p.Id != playerId)
            .Select(p => new
            {
                id = p.Id,
                nickname = p.Nickname
            })
            .ToList();
    }

    public void SubmitDayVote(
        string roomCode,
        string voterPlayerId,
        string targetPlayerId)
    {
        var room = GetRoom(roomCode)
            ?? throw new KeyNotFoundException("Room not found.");

        if (room.CurrentPhase != GamePhase.Day ||
            room.IsDayVoteResultPending)
        {
            throw new InvalidOperationException("Daytime voting is not active.");
        }

        var voter = GetPlayer(room, voterPlayerId);

        if (!voter.IsAlive)
            throw new UnauthorizedAccessException("Dead players cannot vote.");

        if (voterPlayerId == targetPlayerId)
            throw new InvalidOperationException("You cannot vote for yourself.");

        var target = GetPlayer(room, targetPlayerId);

        if (!target.IsAlive)
            throw new InvalidOperationException("You cannot vote for a dead player.");

        var existing = FindAction(
            room, voterPlayerId, NightActionType.DayVote);

        if (existing != null && existing.IsConfirmed)
            throw new InvalidOperationException("Your vote is already confirmed.");

        if (existing != null)
        {
            existing.TargetPlayerId = targetPlayerId;
            existing.IsSkipped = false;
            return;
        }

        room.NightActions.Add(new NightAction
        {
            ActorPlayerId = voterPlayerId,
            TargetPlayerId = targetPlayerId,
            ActionType = NightActionType.DayVote,
            DayNumber = room.DayNumber,
            IsSkipped = false
        });
    }

    public void SubmitDaySkip(string roomCode, string voterPlayerId)
    {
        var room = GetRoom(roomCode)
            ?? throw new KeyNotFoundException("Room not found.");

        if (room.CurrentPhase != GamePhase.Day ||
            room.IsDayVoteResultPending)
        {
            throw new InvalidOperationException("Daytime voting is not active.");
        }

        var voter = GetPlayer(room, voterPlayerId);

        if (!voter.IsAlive)
            throw new UnauthorizedAccessException("Dead players cannot vote.");

        var existing = FindAction(
            room, voterPlayerId, NightActionType.DayVote);

        if (existing != null && existing.IsConfirmed)
            throw new InvalidOperationException("Your vote is already confirmed.");

        if (existing != null)
        {
            existing.TargetPlayerId = string.Empty;
            existing.IsSkipped = true;
            return;
        }

        room.NightActions.Add(new NightAction
        {
            ActorPlayerId = voterPlayerId,
            TargetPlayerId = string.Empty,
            ActionType = NightActionType.DayVote,
            DayNumber = room.DayNumber,
            IsSkipped = true
        });
    }

    public bool ConfirmDayVote(string roomCode, string voterPlayerId)
    {
        var room = GetRoom(roomCode)
            ?? throw new KeyNotFoundException("Room not found.");

        if (room.CurrentPhase != GamePhase.Day ||
            room.IsDayVoteResultPending)
        {
            throw new InvalidOperationException("Daytime voting is not active.");
        }

        var voter = GetPlayer(room, voterPlayerId);

        if (!voter.IsAlive)
            throw new UnauthorizedAccessException("Dead players cannot vote.");

        ConfirmNightAction(
            room,
            voterPlayerId,
            NightActionType.DayVote);

        int livingPlayers = room.Players.Count(p => p.IsAlive);

        int confirmedVotes = room.NightActions.Count(a =>
            a.ActionType == NightActionType.DayVote &&
            a.DayNumber == room.DayNumber &&
            a.IsConfirmed &&
            room.Players.Any(p =>
                p.Id == a.ActorPlayerId && p.IsAlive));

        return confirmedVotes == livingPlayers;
    }

    public object GetDayVotingStatus(string roomCode)
    {
        var room = GetRoom(roomCode)
            ?? throw new KeyNotFoundException("Room not found.");

        var livingPlayers = room.Players
            .Where(p => p.IsAlive)
            .ToList();

        var votes = livingPlayers.Select(p =>
        {
            var action = FindAction(
                room, p.Id, NightActionType.DayVote);

            return new
            {
                id = p.Id,
                nickname = p.Nickname,
                hasVoted = action != null,
                isConfirmed = action?.IsConfirmed ?? false
            };
        }).ToList();

        var publicVotes = room.NightActions
            .Where(a =>
                a.ActionType == NightActionType.DayVote &&
                a.DayNumber == room.DayNumber &&
                a.IsConfirmed &&
                room.Players.Any(p =>
                    p.Id == a.ActorPlayerId && p.IsAlive))
            .GroupBy(a => a.IsSkipped ? "__SKIP__" : a.TargetPlayerId)
            .Select(group =>
            {
                bool isSkip = group.Key == "__SKIP__";

                var target = isSkip
                    ? null
                    : room.Players.FirstOrDefault(
                        p => p.Id == group.Key);

                return new
                {
                    targetId = isSkip ? null : group.Key,
                    targetNickname = isSkip
                        ? "SKIP"
                        : target?.Nickname ?? "Unknown",
                    isSkip,
                    count = group.Count(),
                    voters = group
                        .Select(a => room.Players.FirstOrDefault(
                            p => p.Id == a.ActorPlayerId)?.Nickname)
                        .Where(name => name != null)
                        .ToList()
                };
            })
            .ToList();

        return new
        {
            confirmed = votes.Count(v => v.isConfirmed),
            total = livingPlayers.Count,
            votes,
            publicVotes
        };
    }

    public DayVoteResult ResolveDayVote(string roomCode)
    {
        var room = GetRoom(roomCode)
            ?? throw new KeyNotFoundException("Room not found.");

        if (room.CurrentPhase != GamePhase.Day ||
            room.IsDayVoteResultPending)
        {
            throw new InvalidOperationException("Daytime voting is not active.");
        }

        int livingPlayers = room.Players.Count(p => p.IsAlive);

        var confirmedVotes = room.NightActions
            .Where(a =>
                a.ActionType == NightActionType.DayVote &&
                a.DayNumber == room.DayNumber &&
                a.IsConfirmed &&
                room.Players.Any(p =>
                    p.Id == a.ActorPlayerId && p.IsAlive))
            .ToList();

        if (confirmedVotes.Count != livingPlayers)
            throw new InvalidOperationException("Not everyone has voted.");

        var voteCounts = confirmedVotes
            .GroupBy(a => a.IsSkipped ? "__SKIP__" : a.TargetPlayerId)
            .Select(group => new
            {
                TargetId = group.Key,
                Count = group.Count(),
                IsSkip = group.Key == "__SKIP__"
            })
            .ToList();

        Player? eliminated = null;
        bool skipWinner = false;
        bool isTie = false;

        if (voteCounts.Count > 0)
        {
            int highest = voteCounts.Max(v => v.Count);

            var leaders = voteCounts
                .Where(v => v.Count == highest)
                .ToList();

            if (leaders.Count > 1)
            {
                isTie = true;
            }
            else if (leaders[0].IsSkip)
            {
                skipWinner = true;
            }
            else
            {
                eliminated = room.Players.FirstOrDefault(p =>
                    p.Id == leaders[0].TargetId && p.IsAlive);
            }
        }

        if (eliminated != null)
            eliminated.IsAlive = false;

        string? winner = CheckWinner(room);

        int remainingMafia = room.Players.Count(p =>
            p.IsAlive && p.Role == GameRole.Mafia);

        string message;

        if (eliminated != null)
        {
            message = $"{eliminated.Nickname} received the highest votes.";
        }
        else if (skipWinner)
        {
            message = "SKIP received the highest votes. Nobody was eliminated.";
        }
        else if (isTie)
        {
            message = "The vote ended in a tie. Nobody was eliminated.";
        }
        else
        {
            message = "Nobody was eliminated.";
        }

        var result = new DayVoteResult
        {
            EliminatedNickname = eliminated?.Nickname,
            EliminatedRole = eliminated?.Role?.ToString(),
            RemainingMafia = remainingMafia,
            Message = message,
            Winner = winner,
            NextRoundNumber = winner == null
                ? room.DayNumber + 1
                : room.DayNumber,
            Phase = "DayVoteResult",
            IsSkipWinner = skipWinner,
            IsTie = isTie
        };

        // Pause the game here. The next night starts only after
        // everyone currently connected acknowledges the result.
        room.IsDayVoteResultPending = true;
        room.DayVoteResultAcknowledgements.Clear();
        room.PendingDayVoteResult = result;

        Console.WriteLine($"[DAY VOTE] {message}");

        return result;
    }

    public bool AcknowledgeDayVoteResult(
        string roomCode,
        string playerId)
    {
        var room = GetRoom(roomCode)
            ?? throw new KeyNotFoundException("Room not found.");

        if (!room.IsDayVoteResultPending ||
            room.PendingDayVoteResult == null)
        {
            throw new InvalidOperationException(
                "There is no pending voting result.");
        }

        GetPlayer(room, playerId);

        room.DayVoteResultAcknowledgements.Add(playerId);

        // Only players who are currently connected must acknowledge.
        // A disconnected player will receive the pending result on reconnect.
        var connectedPlayerIds = room.Players
            .Where(p => p.ConnectionIds.Count > 0)
            .Select(p => p.Id)
            .ToList();

        bool everyoneAcknowledged = connectedPlayerIds.All(id =>
            room.DayVoteResultAcknowledgements.Contains(id));

        if (!everyoneAcknowledged)
            return false;

        var result = room.PendingDayVoteResult;

        room.IsDayVoteResultPending = false;

        if (result.Winner != null)
        {
            room.Winner = result.Winner;
            room.CurrentPhase = GamePhase.Finished;
            result.Phase = GamePhase.Finished.ToString();
        }
        else
        {
            room.DayNumber++;
            room.CurrentPhase = GamePhase.Night;
            room.CurrentNightTurn = NightTurn.Mafia;

            result.NextRoundNumber = room.DayNumber;
            result.Phase = GamePhase.Night.ToString();
        }

        room.PendingDayVoteResult = null;
        room.DayVoteResultAcknowledgements.Clear();

        return true;
    }


    public string GetDetectiveInvestigationOutcome(
        string roomCode,
        string detectivePlayerId)
    {
        var room = GetRoom(roomCode);

        var detective = room.Players.FirstOrDefault(
            p => p.Id == detectivePlayerId);

        if (detective == null || detective.Role != GameRole.Detective)
            throw new InvalidOperationException("Only the Detective can investigate.");

        // Find the Detective's selected target for this night.
        var investigation = room.NightActions.LastOrDefault(a =>
            a.ActorPlayerId == detectivePlayerId &&
            a.ActionType == NightActionType.DetectiveInvestigation &&
            a.DayNumber == room.DayNumber);

        if (investigation == null)
            throw new InvalidOperationException("Select a player before confirming your investigation.");

        var target = room.Players.FirstOrDefault(
            p => p.Id == investigation.TargetPlayerId);

        if (target == null)
            throw new InvalidOperationException("The investigated player could not be found.");

        // Check whether a Lawyer correctly identified the Detective.
        // A successful Lawyer action hides the real investigation result for this night.
        bool lawyerBlockedInvestigation = room.NightActions.Any(action =>
            action.ActionType == NightActionType.LawyerAction &&
            action.DayNumber == room.DayNumber &&
            action.IsConfirmed &&
            room.Players.Any(p =>
                p.Id == action.TargetPlayerId &&
                p.Role == GameRole.Detective));

        if (lawyerBlockedInvestigation)
            return "INNOCENT";

        // Mafia and Lawyer are both Mafia-aligned roles.
        bool targetIsMafia =
            target.Role == GameRole.Mafia ||
            target.Role == GameRole.Lawyer;

        return targetIsMafia ? "MAFIA" : "INNOCENT";
    }


    public bool GetLawyerGuessOutcome(
        string roomCode,
        string lawyerPlayerId)
    {
        var room = GetRoom(roomCode);

        var lawyer = room.Players.FirstOrDefault(
            p => p.Id == lawyerPlayerId);

        if (lawyer == null || lawyer.Role != GameRole.Lawyer)
            throw new InvalidOperationException("Only the Lawyer can make this guess.");

        // Find the Lawyer's selected guess for this night.
        var guess = room.NightActions.LastOrDefault(a =>
            a.ActorPlayerId == lawyerPlayerId &&
            a.ActionType == NightActionType.LawyerAction &&
            a.DayNumber == room.DayNumber);

        if (guess == null)
            throw new InvalidOperationException("Select a player before confirming your guess.");

        var guessedPlayer = room.Players.FirstOrDefault(
            p => p.Id == guess.TargetPlayerId);

        if (guessedPlayer == null)
            throw new InvalidOperationException("The selected player could not be found.");

        return guessedPlayer.Role == GameRole.Detective;
    }

    // =========================================
    // REMATCH
    // =========================================

    public void ResetForRematch(string roomCode, string playerId)
    {
        var room = GetRoom(roomCode)
            ?? throw new KeyNotFoundException("Room not found.");

        if (room.HostPlayerId != playerId)
            throw new UnauthorizedAccessException(
                "Only the host can start a rematch.");

        if (room.CurrentPhase != GamePhase.Finished)
            throw new InvalidOperationException(
                "A rematch can only start after the game has finished.");

        // Reset every player's game-specific state.
        foreach (var player in room.Players)
        {
            player.IsAlive = true;
            player.Role = null;
            player.HasConfirmedRole = false;
        }

        // Remove all actions from the previous game.
        room.NightActions.Clear();

        // Reset the room while preserving its code,
        // players, host, and configured role counts.
        room.IsGameStarted = false;
        room.CurrentPhase = GamePhase.Lobby;
        room.DayNumber = 0;
        room.CurrentNightTurn = NightTurn.Mafia;
        room.IsNightResultPending = false;
        room.NightResultAcknowledgements.Clear();
        room.PendingNightResult = null;

        room.IsDayVoteResultPending = false;
        room.DayVoteResultAcknowledgements.Clear();
        room.PendingDayVoteResult = null;
        room.Winner = null;
    }

    // =========================================
    // WIN CONDITIONS
    // =========================================

    public string? CheckWinner(GameRoom room)
    {
        int livingMafiaSide = room.Players.Count(p =>
            p.IsAlive &&
            (p.Role == GameRole.Mafia));

        int livingCitizensSide = room.Players.Count(p =>
            p.IsAlive &&
            (p.Role == GameRole.Citizen ||
             p.Role == GameRole.Doctor ||
             p.Role == GameRole.Detective));

        // Citizens win when every Mafia-aligned player is eliminated.
        if (livingMafiaSide == 0)
            return "Citizens";

        // Mafia wins when their team equals or outnumbers the citizen team.
        if (livingMafiaSide >= livingCitizensSide)
            return "Mafia";

        return null;
    }

}

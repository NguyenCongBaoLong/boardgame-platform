namespace BoardGame.Engine;

public static class WerewolfEngine
{
    public const int MinPlayers = 5;
    public const int MaxPlayers = 16;

    public static WerewolfRoomState CreateRoom(string roomCode, string hostId, string hostName)
    {
        var state = new WerewolfRoomState
        {
            RoomCode = roomCode.Trim().ToUpperInvariant(),
            Phase = WerewolfPhase.WaitingForPlayers
        };

        state.Players.Add(new WerewolfPlayer
        {
            Id = hostId,
            DisplayName = hostName.Trim(),
            SeatIndex = 0,
            IsHost = true,
            IsConnected = true
        });

        AppendLog(state, $"🐺 {hostName.Trim()} đã tạo phòng Ma Sói ({state.RoomCode}).");
        return state;
    }

    public static WerewolfActionResult AddPlayer(WerewolfRoomState state, string playerId, string displayName)
    {
        if (state.Phase != WerewolfPhase.WaitingForPlayers)
            return WerewolfActionResult.Fail("Ván đấu đã bắt đầu.");
        if (state.Players.Count >= MaxPlayers)
            return WerewolfActionResult.Fail($"Phòng Ma Sói tối đa {MaxPlayers} người.");
        if (state.Players.Any(p => p.Id == playerId))
            return WerewolfActionResult.Ok();

        state.Players.Add(new WerewolfPlayer
        {
            Id = playerId,
            DisplayName = displayName.Trim(),
            SeatIndex = state.Players.Count,
            IsHost = false,
            IsConnected = true
        });
        return WerewolfActionResult.Ok();
    }

    public static WerewolfActionResult AddBot(WerewolfRoomState state, string requesterId)
    {
        var requester = state.Players.FirstOrDefault(p => p.Id == requesterId);
        if (requester is null || !requester.IsHost)
            return WerewolfActionResult.Fail("Chỉ chủ phòng mới có thể thêm máy.");
        if (state.Phase != WerewolfPhase.WaitingForPlayers)
            return WerewolfActionResult.Fail("Chỉ có thể thêm máy trong phòng chờ.");
        if (state.Players.Count >= MaxPlayers)
            return WerewolfActionResult.Fail($"Tối đa {MaxPlayers} người.");

        var botNum = 1;
        while (state.Players.Any(p => p.DisplayName.Equals($"Bot Dân Làng {botNum}", StringComparison.OrdinalIgnoreCase)))
            botNum++;

        state.Players.Add(new WerewolfPlayer
        {
            Id = $"bot-{Guid.NewGuid():N}"[..10],
            DisplayName = $"Bot Dân Làng {botNum}",
            SeatIndex = state.Players.Count,
            IsHost = false,
            IsBot = true,
            IsConnected = true
        });
        return WerewolfActionResult.Ok();
    }

    public static List<WerewolfRole> BuildRecommendedRoles(int playerCount)
    {
        var roles = new List<WerewolfRole>();
        if (playerCount <= 5)
        {
            roles.AddRange([WerewolfRole.Werewolf, WerewolfRole.Seer, WerewolfRole.Bodyguard, WerewolfRole.Villager, WerewolfRole.Villager]);
        }
        else if (playerCount == 6)
        {
            roles.AddRange([WerewolfRole.Werewolf, WerewolfRole.Werewolf, WerewolfRole.Seer, WerewolfRole.Bodyguard, WerewolfRole.Hunter, WerewolfRole.Villager]);
        }
        else if (playerCount == 7)
        {
            roles.AddRange([WerewolfRole.Werewolf, WerewolfRole.Werewolf, WerewolfRole.Seer, WerewolfRole.Bodyguard, WerewolfRole.Witch, WerewolfRole.Hunter, WerewolfRole.Villager]);
        }
        else
        {
            var wolfCount = playerCount >= 12 ? 4 : playerCount >= 9 ? 3 : 2;
            roles.Add(WerewolfRole.AlphaWolf);
            if (wolfCount >= 2) roles.Add(WerewolfRole.Werewolf);
            if (wolfCount >= 3) roles.Add(WerewolfRole.WolfCub);
            if (wolfCount >= 4) roles.Add(WerewolfRole.WolfSeer);

            roles.AddRange([WerewolfRole.Seer, WerewolfRole.Bodyguard, WerewolfRole.Witch, WerewolfRole.Hunter]);
            if (playerCount >= 8) roles.Add(WerewolfRole.Cupid);
            if (playerCount >= 9) roles.Add(WerewolfRole.Elder);
            if (playerCount >= 10) roles.Add(WerewolfRole.Jester);
            if (playerCount >= 11) roles.Add(WerewolfRole.Knight);
            if (playerCount >= 12) roles.Add(WerewolfRole.Mayor);

            while (roles.Count < playerCount) roles.Add(WerewolfRole.Villager);
        }
        return roles.Take(playerCount).ToList();
    }

    public static WerewolfActionResult StartGame(
        WerewolfRoomState state,
        string requesterId,
        IReadOnlyList<WerewolfRole>? customRoles = null,
        Random? rng = null)
    {
        var requester = state.Players.FirstOrDefault(p => p.Id == requesterId);
        if (requester is null || !requester.IsHost)
            return WerewolfActionResult.Fail("Chỉ chủ phòng mới có thể bắt đầu.");
        if (state.Players.Count < MinPlayers || state.Players.Count > MaxPlayers)
            return WerewolfActionResult.Fail($"Ma Sói cần từ {MinPlayers} đến {MaxPlayers} người chơi.");

        var roleDeck = customRoles is not null && customRoles.Count > 0
            ? customRoles.ToList()
            : BuildRecommendedRoles(state.Players.Count);

        if (roleDeck.Count != state.Players.Count)
            return WerewolfActionResult.Fail($"Số lượng vai ({roleDeck.Count}) phải bằng số người chơi ({state.Players.Count}).");

        if (!roleDeck.Any(IsWolfRole))
            return WerewolfActionResult.Fail("Bộ vai trò phải có ít nhất 1 vai thuộc Phe Sói!");

        rng ??= Random.Shared;
        state.ConfiguredRoles = [.. roleDeck];
        Shuffle(roleDeck, rng);

        state.PrivateIntel.Clear();
        for (var i = 0; i < state.Players.Count; i++)
        {
            var p = state.Players[i];
            p.SeatIndex = i;
            p.Role = roleDeck[i];
            p.Faction = GetFaction(roleDeck[i]);
            p.IsAlive = true;
            p.ElderShieldUsed = false;
            p.AlphaCurseUsed = false;
            p.WitchHealUsed = false;
            p.WitchPoisonUsed = false;
            p.LastProtectedPlayerId = null;
            p.LoverPartnerId = null;
            state.PrivateIntel[p.Id] = [];
        }

        state.DayNumber = 1;
        state.CupidLinked = !state.Players.Any(p => p.Role == WerewolfRole.Cupid);
        state.WolfCubDiedLastCycle = false;
        state.WolvesBitesAllowedTonight = 1;
        state.PendingHunterIds.Clear();
        state.LastNightAnnouncement = null;
        state.LastDayAnnouncement = null;
        state.WinningFaction = null;
        state.WinnerPlayerId = null;
        state.WinSummary = null;

        BeginNightPhase(state);
        AppendLog(state, $"🌙 Đêm 1 bắt đầu! ({state.Players.Count} người chơi, {state.Players.Count(p => p.Faction == WerewolfFaction.Werewolf)} Ma Sói). Cả làng đi ngủ...");
        return WerewolfActionResult.Ok();
    }

    public static WerewolfActionResult RestartGame(WerewolfRoomState state, string requesterId, Random? rng = null)
    {
        var requester = state.Players.FirstOrDefault(p => p.Id == requesterId);
        if (requester is null || !requester.IsHost)
            return WerewolfActionResult.Fail("Chỉ chủ phòng mới có thể chơi ván mới.");

        state.Phase = WerewolfPhase.WaitingForPlayers;
        return StartGame(state, requesterId, state.ConfiguredRoles.Count == state.Players.Count ? state.ConfiguredRoles : null, rng);
    }

    public static WerewolfActionResult CupidLink(WerewolfRoomState state, string cupidId, string partnerAId, string partnerBId)
    {
        if (state.Phase != WerewolfPhase.NightActions)
            return WerewolfActionResult.Fail("Hiện không ở pha Ban Đêm.");
        var cupid = state.Players.FirstOrDefault(p => p.Id == cupidId && p.IsAlive && p.Role == WerewolfRole.Cupid);
        if (cupid is null) return WerewolfActionResult.Fail("Bạn không phải Thần Tình Yêu.");
        if (state.CupidLinked) return WerewolfActionResult.Fail("Bạn đã ghép đôi rồi.");
        if (partnerAId == partnerBId) return WerewolfActionResult.Fail("Hãy chọn 2 người khác nhau.");

        var a = state.Players.FirstOrDefault(p => p.Id == partnerAId && p.IsAlive);
        var b = state.Players.FirstOrDefault(p => p.Id == partnerBId && p.IsAlive);
        if (a is null || b is null) return WerewolfActionResult.Fail("Mục tiêu không hợp lệ.");

        a.LoverPartnerId = b.Id;
        b.LoverPartnerId = a.Id;
        state.CupidLinked = true;

        AddPrivateIntel(state, cupid.Id, $"💘 Đêm 1: Bạn đã ghép đôi {a.DisplayName} ❤️ {b.DisplayName}.");
        AddPrivateIntel(state, a.Id, $"💘 Bạn đã được Thần Tình Yêu ghép đôi với {b.DisplayName}! Nếu 1 người chết, người kia cũng chết theo.");
        AddPrivateIntel(state, b.Id, $"💘 Bạn đã được Thần Tình Yêu ghép đôi với {a.DisplayName}! Nếu 1 người chết, người kia cũng chết theo.");

        TryFinishNightActions(state);
        return WerewolfActionResult.Ok();
    }

    public static WerewolfActionResult BodyguardProtect(WerewolfRoomState state, string guardId, string targetId)
    {
        if (state.Phase != WerewolfPhase.NightActions)
            return WerewolfActionResult.Fail("Hiện không ở pha Ban Đêm.");
        var guard = state.Players.FirstOrDefault(p => p.Id == guardId && p.IsAlive && p.Role == WerewolfRole.Bodyguard);
        if (guard is null) return WerewolfActionResult.Fail("Bạn không phải Bảo Vệ.");
        if (state.BodyguardActed) return WerewolfActionResult.Fail("Bạn đã bảo vệ đêm nay rồi.");

        var target = state.Players.FirstOrDefault(p => p.Id == targetId && p.IsAlive);
        if (target is null) return WerewolfActionResult.Fail("Mục tiêu không hợp lệ.");
        if (guard.LastProtectedPlayerId == targetId)
            return WerewolfActionResult.Fail("Không được bảo vệ cùng 1 người 2 đêm liên tiếp!");

        state.ProtectedTonightId = targetId;
        guard.LastProtectedPlayerId = targetId;
        state.BodyguardActed = true;
        AddPrivateIntel(state, guard.Id, $"🛡️ Đêm {state.DayNumber}: Bạn đã bảo vệ {target.DisplayName}.");

        TryFinishNightActions(state);
        return WerewolfActionResult.Ok();
    }

    public static WerewolfActionResult SeerInspect(WerewolfRoomState state, string seerId, string targetId)
    {
        if (state.Phase != WerewolfPhase.NightActions)
            return WerewolfActionResult.Fail("Hiện không ở pha Ban Đêm.");
        var seer = state.Players.FirstOrDefault(p => p.Id == seerId && p.IsAlive && p.Role == WerewolfRole.Seer);
        if (seer is null) return WerewolfActionResult.Fail("Bạn không phải Tiên Tri.");
        if (state.SeerActed) return WerewolfActionResult.Fail("Bạn đã soi đêm nay rồi.");

        var target = state.Players.FirstOrDefault(p => p.Id == targetId && p.IsAlive && p.Id != seerId);
        if (target is null) return WerewolfActionResult.Fail("Mục tiêu không hợp lệ.");

        state.SeerActed = true;
        var factionText = target.Faction == WerewolfFaction.Werewolf ? "🐺 PHE SÓI!" : "🏡 KHÔNG PHẢI SÓI (Phe Dân/Trung lập)";
        AddPrivateIntel(state, seer.Id, $"🔮 Đêm {state.DayNumber}: Soi {target.DisplayName} → {factionText}");

        TryFinishNightActions(state);
        return WerewolfActionResult.Ok();
    }

    public static WerewolfActionResult WolfSeerInspect(WerewolfRoomState state, string wolfSeerId, string targetId)
    {
        if (state.Phase != WerewolfPhase.NightActions)
            return WerewolfActionResult.Fail("Hiện không ở pha Ban Đêm.");
        var ws = state.Players.FirstOrDefault(p => p.Id == wolfSeerId && p.IsAlive && p.Role == WerewolfRole.WolfSeer);
        if (ws is null) return WerewolfActionResult.Fail("Bạn không phải Sói Tiên Tri.");
        if (state.WolfSeerActed) return WerewolfActionResult.Fail("Bạn đã soi đêm nay rồi.");

        var target = state.Players.FirstOrDefault(p => p.Id == targetId && p.IsAlive && p.Id != wolfSeerId);
        if (target is null) return WerewolfActionResult.Fail("Mục tiêu không hợp lệ.");

        state.WolfSeerActed = true;
        AddPrivateIntel(state, ws.Id, $"🔮🐺 Đêm {state.DayNumber}: {target.DisplayName} là vai [{GetRoleVietnameseName(target.Role)}]!");

        TryFinishNightActions(state);
        return WerewolfActionResult.Ok();
    }

    public static WerewolfActionResult WolfVoteBite(
        WerewolfRoomState state,
        string wolfId,
        string targetId,
        bool useAlphaCurse = false,
        string? secondTargetId = null)
    {
        if (state.Phase != WerewolfPhase.NightActions)
            return WerewolfActionResult.Fail("Hiện không ở pha Ban Đêm.");
        var wolf = state.Players.FirstOrDefault(p => p.Id == wolfId && p.IsAlive && p.Faction == WerewolfFaction.Werewolf);
        if (wolf is null) return WerewolfActionResult.Fail("Bạn không thuộc Phe Sói.");

        var target = state.Players.FirstOrDefault(p => p.Id == targetId && p.IsAlive && p.Faction != WerewolfFaction.Werewolf);
        if (target is null) return WerewolfActionResult.Fail("Hãy chọn 1 người ngoài phe Sói để cắn.");

        if (useAlphaCurse)
        {
            if (wolf.Role != WerewolfRole.AlphaWolf || wolf.AlphaCurseUsed)
                return WerewolfActionResult.Fail("Chỉ Sói Nguyền chưa dùng quyền nguyền mới được hóa Sói.");
            state.AlphaWantsCurseTonight = true;
        }
        else if (wolf.Role == WerewolfRole.AlphaWolf)
        {
            state.AlphaWantsCurseTonight = false;
        }

        if (state.WolvesBitesAllowedTonight >= 2 && !string.IsNullOrWhiteSpace(secondTargetId) && secondTargetId != targetId)
        {
            var t2 = state.Players.FirstOrDefault(p => p.Id == secondTargetId && p.IsAlive && p.Faction != WerewolfFaction.Werewolf);
            if (t2 is not null) state.WolfSecondTargetId = t2.Id;
        }

        state.WolfTargetVotes[wolfId] = targetId;
        TryFinishNightActions(state);
        return WerewolfActionResult.Ok();
    }

    public static WerewolfActionResult WitchAct(
        WerewolfRoomState state,
        string witchId,
        string? healTargetId,
        string? poisonTargetId)
    {
        if (state.Phase != WerewolfPhase.NightWitch)
            return WerewolfActionResult.Fail("Hiện không phải lượt Phù Thủy.");
        var witch = state.Players.FirstOrDefault(p => p.Id == witchId && p.IsAlive && p.Role == WerewolfRole.Witch);
        if (witch is null) return WerewolfActionResult.Fail("Bạn không phải Phù Thủy.");

        if (!string.IsNullOrWhiteSpace(healTargetId))
        {
            if (witch.WitchHealUsed) return WerewolfActionResult.Fail("Bạn đã dùng hết Bình Cứu.");
            if (!state.PendingWolfVictimIds.Contains(healTargetId))
                return WerewolfActionResult.Fail("Chỉ có thể cứu người vừa bị Sói cắn đêm nay.");
            witch.WitchHealUsed = true;
            state.WitchSavedId = healTargetId;
            AddPrivateIntel(state, witch.Id, $"🧪 Đêm {state.DayNumber}: Bạn đã cứu {GetName(state, healTargetId)}.");
        }

        if (!string.IsNullOrWhiteSpace(poisonTargetId))
        {
            if (witch.WitchPoisonUsed) return WerewolfActionResult.Fail("Bạn đã dùng hết Bình Độc.");
            var pt = state.Players.FirstOrDefault(p => p.Id == poisonTargetId && p.IsAlive && p.Id != witchId);
            if (pt is null) return WerewolfActionResult.Fail("Mục tiêu đầu độc không hợp lệ.");
            witch.WitchPoisonUsed = true;
            state.WitchPoisonedId = pt.Id;
            AddPrivateIntel(state, witch.Id, $"☠️ Đêm {state.DayNumber}: Bạn đã đầu độc {pt.DisplayName}.");
        }

        state.WitchActed = true;
        ResolveNightAndEnterDawn(state);
        return WerewolfActionResult.Ok();
    }

    public static WerewolfActionResult HunterShoot(WerewolfRoomState state, string hunterId, string targetId)
    {
        if (state.Phase != WerewolfPhase.HunterRevenge)
            return WerewolfActionResult.Fail("Hiện không ở bước Thợ Săn bắn.");
        if (state.PendingHunterIds.Count == 0 || state.PendingHunterIds.Peek() != hunterId)
            return WerewolfActionResult.Fail("Không phải lượt bắn của bạn.");

        var target = state.Players.FirstOrDefault(p => p.Id == targetId && p.IsAlive && p.Id != hunterId);
        if (target is null) return WerewolfActionResult.Fail("Mục tiêu không hợp lệ.");

        state.PendingHunterIds.Dequeue();
        var hunterName = GetName(state, hunterId);
        AppendLog(state, $"🔫 Thợ Săn {hunterName} trước khi ngã xuống đã kéo theo {target.DisplayName}!");
        KillPlayerWithCascade(state, target, killedByWolves: false);

        if (CheckVictory(state)) return WerewolfActionResult.Ok();

        if (state.PendingHunterIds.Count > 0)
            return WerewolfActionResult.Ok();

        if (state.PhaseAfterHunter == WerewolfPhase.NightActions)
        {
            state.DayNumber++;
            BeginNightPhase(state);
        }
        else
        {
            state.Phase = state.PhaseAfterHunter;
        }
        return WerewolfActionResult.Ok();
    }

    public static WerewolfActionResult StartDayVoting(WerewolfRoomState state, string requesterId)
    {
        if (state.Phase != WerewolfPhase.DayDiscussion)
            return WerewolfActionResult.Fail("Hiện không ở pha Thảo luận.");
        var p = state.Players.FirstOrDefault(x => x.Id == requesterId);
        if (p is null || (!p.IsHost && !p.IsAlive))
            return WerewolfActionResult.Fail("Chỉ chủ phòng hoặc người còn sống mới có thể mở bỏ phiếu.");

        state.DayVotes.Clear();
        state.Phase = WerewolfPhase.DayVoting;
        AppendLog(state, $"⚖️ Ngày {state.DayNumber}: Bắt đầu bỏ phiếu treo cổ!");
        return WerewolfActionResult.Ok();
    }

    public static WerewolfActionResult CastDayVote(WerewolfRoomState state, string voterId, string? targetPlayerId)
    {
        if (state.Phase != WerewolfPhase.DayVoting)
            return WerewolfActionResult.Fail("Hiện không ở pha Bỏ phiếu.");
        var voter = state.Players.FirstOrDefault(p => p.Id == voterId && p.IsAlive);
        if (voter is null) return WerewolfActionResult.Fail("Chỉ người còn sống mới được bỏ phiếu.");
        if (state.DayVotes.ContainsKey(voterId)) return WerewolfActionResult.Fail("Bạn đã bỏ phiếu rồi.");

        if (!string.IsNullOrWhiteSpace(targetPlayerId))
        {
            var target = state.Players.FirstOrDefault(p => p.Id == targetPlayerId && p.IsAlive);
            if (target is null) return WerewolfActionResult.Fail("Người bị chọn không hợp lệ.");
            state.DayVotes[voterId] = targetPlayerId;
        }
        else
        {
            state.DayVotes[voterId] = null; // Skip vote
        }

        var aliveVoters = state.Players.Where(p => p.IsAlive).ToList();
        if (state.DayVotes.Count < aliveVoters.Count)
            return WerewolfActionResult.Ok();

        // Tally votes (Mayor counts as 2!)
        var tally = new Dictionary<string, int>();
        var skipVotes = 0;
        foreach (var (vId, tId) in state.DayVotes)
        {
            var weight = state.Players.First(p => p.Id == vId).Role == WerewolfRole.Mayor ? 2 : 1;
            if (string.IsNullOrWhiteSpace(tId))
            {
                skipVotes += weight;
            }
            else
            {
                tally[tId] = tally.GetValueOrDefault(tId) + weight;
            }
        }

        var top = tally.OrderByDescending(kv => kv.Value).ToList();
        if (top.Count == 0 || top[0].Value <= skipVotes || (top.Count > 1 && top[0].Value == top[1].Value))
        {
            state.LastDayAnnouncement = $"⚖️ Ngày {state.DayNumber}: Không ai bị treo cổ (hoà phiếu hoặc đa số bỏ trắng).";
            AppendLog(state, state.LastDayAnnouncement);
            state.DayNumber++;
            BeginNightPhase(state);
            return WerewolfActionResult.Ok();
        }

        var lynched = state.Players.First(p => p.Id == top[0].Key);
        state.LastDayAnnouncement = $"⚖️ Ngày {state.DayNumber}: {lynched.DisplayName} đã bị treo cổ ({top[0].Value} phiếu)!";
        AppendLog(state, state.LastDayAnnouncement);

        // Jester wins immediately when lynched!
        if (lynched.Role == WerewolfRole.Jester)
        {
            lynched.IsAlive = false;
            state.Phase = WerewolfPhase.GameOver;
            state.WinningFaction = WerewolfFaction.Neutral;
            state.WinnerPlayerId = lynched.Id;
            state.WinSummary = $"🤡 CHÁN ĐỜI ({lynched.DisplayName}) bị treo cổ và CHIẾN THẮNG NGAY LẬP TỨC!";
            AppendLog(state, state.WinSummary);
            return WerewolfActionResult.Ok();
        }

        KillPlayerWithCascade(state, lynched, killedByWolves: false);

        if (CheckVictory(state)) return WerewolfActionResult.Ok();

        if (state.PendingHunterIds.Count > 0)
        {
            state.PhaseAfterHunter = WerewolfPhase.NightActions;
            state.Phase = WerewolfPhase.HunterRevenge;
            return WerewolfActionResult.Ok();
        }

        state.DayNumber++;
        BeginNightPhase(state);
        return WerewolfActionResult.Ok();
    }

    public static WerewolfPlayerViewDto ToPlayerView(WerewolfRoomState state, string viewerId)
    {
        var viewer = state.Players.FirstOrDefault(p => p.Id == viewerId);
        var isStarted = state.Phase != WerewolfPhase.WaitingForPlayers;
        var isGameOver = state.Phase == WerewolfPhase.GameOver;
        var viewerIsWolf = isStarted && viewer?.Faction == WerewolfFaction.Werewolf;

        // Compute day vote counts (only visible once DayVoting ends or as live tally)
        var voteCounts = new Dictionary<string, int>();
        if (state.Phase == WerewolfPhase.DayVoting)
        {
            foreach (var (vId, tId) in state.DayVotes)
            {
                if (string.IsNullOrWhiteSpace(tId)) continue;
                var w = state.Players.FirstOrDefault(p => p.Id == vId)?.Role == WerewolfRole.Mayor ? 2 : 1;
                voteCounts[tId] = voteCounts.GetValueOrDefault(tId) + w;
            }
        }

        var playersDto = state.Players.Select(p => new WerewolfPlayerPublicDto(
            p.Id,
            p.DisplayName,
            p.SeatIndex,
            p.IsHost,
            p.IsBot,
            p.IsConnected,
            p.IsAlive,
            viewerIsWolf && p.Faction == WerewolfFaction.Werewolf && p.Id != viewerId,
            viewer?.LoverPartnerId == p.Id,
            state.Phase == WerewolfPhase.DayVoting && state.DayVotes.ContainsKey(p.Id),
            voteCounts.GetValueOrDefault(p.Id),
            (isGameOver || p.Id == viewerId) && isStarted ? p.Role : null,
            (isGameOver || p.Id == viewerId) && isStarted ? p.Faction : null)).ToList();

        var myAlive = viewer?.IsAlive ?? false;
        var needsCupid = state.Phase == WerewolfPhase.NightActions && myAlive && viewer?.Role == WerewolfRole.Cupid && !state.CupidLinked;
        var needsGuard = state.Phase == WerewolfPhase.NightActions && myAlive && viewer?.Role == WerewolfRole.Bodyguard && !state.BodyguardActed;
        var needsWolf = state.Phase == WerewolfPhase.NightActions && myAlive && viewer?.Faction == WerewolfFaction.Werewolf && !state.WolfTargetVotes.ContainsKey(viewerId);
        var needsSeer = state.Phase == WerewolfPhase.NightActions && myAlive && viewer?.Role == WerewolfRole.Seer && !state.SeerActed;
        var needsWolfSeer = state.Phase == WerewolfPhase.NightActions && myAlive && viewer?.Role == WerewolfRole.WolfSeer && !state.WolfSeerActed;
        var needsWitch = state.Phase == WerewolfPhase.NightWitch && myAlive && viewer?.Role == WerewolfRole.Witch && !state.WitchActed;
        var needsHunter = state.Phase == WerewolfPhase.HunterRevenge && state.PendingHunterIds.Count > 0 && state.PendingHunterIds.Peek() == viewerId;

        var loverName = viewer?.LoverPartnerId is not null
            ? state.Players.FirstOrDefault(p => p.Id == viewer.LoverPartnerId)?.DisplayName
            : null;

        return new WerewolfPlayerViewDto(
            state.RoomCode,
            state.Phase,
            viewerId,
            state.DayNumber,
            isStarted ? viewer?.Role : null,
            isStarted ? viewer?.Faction : null,
            myAlive,
            loverName,
            state.PrivateIntel.TryGetValue(viewerId, out var intel) ? intel.TakeLast(15).ToList() : [],
            state.ConfiguredRoles,
            needsCupid,
            needsGuard,
            viewer?.Role == WerewolfRole.Bodyguard ? viewer.LastProtectedPlayerId : null,
            needsWolf,
            viewer?.Role == WerewolfRole.AlphaWolf && !viewer.AlphaCurseUsed,
            viewerIsWolf && state.AlphaWantsCurseTonight,
            state.WolvesBitesAllowedTonight,
            viewerIsWolf ? new Dictionary<string, string>(state.WolfTargetVotes) : [],
            needsSeer,
            needsWolfSeer,
            needsWitch,
            needsWitch && !(viewer?.WitchHealUsed ?? true) && state.PendingWolfVictimIds.Count > 0,
            needsWitch && !(viewer?.WitchPoisonUsed ?? true),
            needsWitch ? state.PendingWolfVictimIds.ToList() : [],
            needsHunter,
            state.Phase == WerewolfPhase.DayVoting && state.DayVotes.ContainsKey(viewerId),
            state.DayVotes.TryGetValue(viewerId, out var myV) ? myV : null,
            state.LastNightAnnouncement,
            state.LastDayAnnouncement,
            playersDto,
            state.WinningFaction,
            state.WinSummary,
            state.ActionLog.TakeLast(40).ToList());
    }

    public static bool StepOneBotAction(WerewolfRoomState state, Random? rng = null)
    {
        rng ??= Random.Shared;
        if (state.Phase is WerewolfPhase.WaitingForPlayers or WerewolfPhase.GameOver)
            return false;

        if (state.Phase == WerewolfPhase.NightActions)
        {
            // Cupid bot
            var cupid = state.Players.FirstOrDefault(p => p.IsBot && p.IsAlive && p.Role == WerewolfRole.Cupid && !state.CupidLinked);
            if (cupid is not null)
            {
                var pool = state.Players.Where(p => p.IsAlive).OrderBy(_ => rng.Next()).Take(2).ToList();
                if (pool.Count == 2) return CupidLink(state, cupid.Id, pool[0].Id, pool[1].Id).IsOk;
            }

            // Bodyguard bot
            var guard = state.Players.FirstOrDefault(p => p.IsBot && p.IsAlive && p.Role == WerewolfRole.Bodyguard && !state.BodyguardActed);
            if (guard is not null)
            {
                var pool = state.Players.Where(p => p.IsAlive && p.Id != guard.LastProtectedPlayerId).ToList();
                if (pool.Count > 0) return BodyguardProtect(state, guard.Id, pool[rng.Next(pool.Count)].Id).IsOk;
            }

            // Seer bot
            var seer = state.Players.FirstOrDefault(p => p.IsBot && p.IsAlive && p.Role == WerewolfRole.Seer && !state.SeerActed);
            if (seer is not null)
            {
                var pool = state.Players.Where(p => p.IsAlive && p.Id != seer.Id).ToList();
                if (pool.Count > 0) return SeerInspect(state, seer.Id, pool[rng.Next(pool.Count)].Id).IsOk;
            }

            // WolfSeer bot
            var ws = state.Players.FirstOrDefault(p => p.IsBot && p.IsAlive && p.Role == WerewolfRole.WolfSeer && !state.WolfSeerActed);
            if (ws is not null)
            {
                var pool = state.Players.Where(p => p.IsAlive && p.Faction != WerewolfFaction.Werewolf).ToList();
                if (pool.Count > 0) return WolfSeerInspect(state, ws.Id, pool[rng.Next(pool.Count)].Id).IsOk;
            }

            // Wolf bot
            var wolf = state.Players.FirstOrDefault(p => p.IsBot && p.IsAlive && p.Faction == WerewolfFaction.Werewolf && !state.WolfTargetVotes.ContainsKey(p.Id));
            if (wolf is not null)
            {
                var targets = state.Players.Where(p => p.IsAlive && p.Faction != WerewolfFaction.Werewolf).ToList();
                if (targets.Count > 0)
                {
                    var t1 = targets[rng.Next(targets.Count)];
                    var t2 = state.WolvesBitesAllowedTonight >= 2 && targets.Count > 1
                        ? targets.First(t => t.Id != t1.Id).Id
                        : null;
                    var useCurse = wolf.Role == WerewolfRole.AlphaWolf && !wolf.AlphaCurseUsed && state.DayNumber >= 2 && rng.NextDouble() < 0.4;
                    return WolfVoteBite(state, wolf.Id, t1.Id, useCurse, t2).IsOk;
                }
            }

            return false;
        }

        if (state.Phase == WerewolfPhase.NightWitch)
        {
            var witch = state.Players.FirstOrDefault(p => p.IsBot && p.IsAlive && p.Role == WerewolfRole.Witch && !state.WitchActed);
            if (witch is null) return false;

            string? heal = !witch.WitchHealUsed && state.PendingWolfVictimIds.Count > 0 && rng.NextDouble() < 0.6
                ? state.PendingWolfVictimIds[0]
                : null;
            var poisonCandidates = state.Players.Where(p => p.IsAlive && p.Id != witch.Id).ToList();
            string? poison = !witch.WitchPoisonUsed && state.DayNumber >= 2 && poisonCandidates.Count > 0 && rng.NextDouble() < 0.35
                ? poisonCandidates[rng.Next(poisonCandidates.Count)].Id
                : null;
            return WitchAct(state, witch.Id, heal, poison).IsOk;
        }

        if (state.Phase == WerewolfPhase.HunterRevenge)
        {
            if (state.PendingHunterIds.Count == 0) return false;
            var hunter = state.Players.FirstOrDefault(p => p.Id == state.PendingHunterIds.Peek() && p.IsBot);
            if (hunter is null) return false;
            var targets = state.Players.Where(p => p.IsAlive && p.Id != hunter.Id).ToList();
            if (targets.Count == 0) return false;
            return HunterShoot(state, hunter.Id, targets[rng.Next(targets.Count)].Id).IsOk;
        }

        if (state.Phase == WerewolfPhase.DayDiscussion)
        {
            // Only auto-start voting if ALL alive players are bots
            if (state.Players.Where(p => p.IsAlive).All(p => p.IsBot))
                return StartDayVoting(state, state.Players[0].Id).IsOk;
            return false;
        }

        if (state.Phase == WerewolfPhase.DayVoting)
        {
            var bot = state.Players.FirstOrDefault(p => p.IsBot && p.IsAlive && !state.DayVotes.ContainsKey(p.Id));
            if (bot is null) return false;

            var targets = state.Players.Where(p => p.IsAlive && p.Id != bot.Id && (bot.Faction != WerewolfFaction.Werewolf || p.Faction != WerewolfFaction.Werewolf)).ToList();
            var pick = targets.Count > 0 && rng.NextDouble() < 0.85 ? targets[rng.Next(targets.Count)].Id : null;
            return CastDayVote(state, bot.Id, pick).IsOk;
        }

        return false;
    }

    private static void BeginNightPhase(WerewolfRoomState state)
    {
        state.Phase = WerewolfPhase.NightActions;
        state.WolvesBitesAllowedTonight = state.WolfCubDiedLastCycle ? 2 : 1;
        state.WolfCubDiedLastCycle = false;

        state.WolfTargetVotes.Clear();
        state.WolfSecondTargetId = null;
        state.AlphaWantsCurseTonight = false;
        state.ProtectedTonightId = null;
        state.BodyguardActed = !state.Players.Any(p => p.IsAlive && p.Role == WerewolfRole.Bodyguard);
        state.SeerActed = !state.Players.Any(p => p.IsAlive && p.Role == WerewolfRole.Seer);
        state.WolfSeerActed = !state.Players.Any(p => p.IsAlive && p.Role == WerewolfRole.WolfSeer);
        state.PendingWolfVictimIds.Clear();
        state.WitchActed = false;
        state.WitchSavedId = null;
        state.WitchPoisonedId = null;
    }

    private static void TryFinishNightActions(WerewolfRoomState state)
    {
        if (!state.CupidLinked) return;
        if (!state.BodyguardActed || !state.SeerActed || !state.WolfSeerActed) return;

        var aliveWolves = state.Players.Where(p => p.IsAlive && p.Faction == WerewolfFaction.Werewolf).ToList();
        if (aliveWolves.Any(w => !state.WolfTargetVotes.ContainsKey(w.Id))) return;

        // Determine primary wolf target by plurality
        var primaryTargetId = state.WolfTargetVotes.Values
            .GroupBy(id => id)
            .OrderByDescending(g => g.Count())
            .FirstOrDefault()?.Key;

        var candidates = new List<string>();
        if (!string.IsNullOrWhiteSpace(primaryTargetId)) candidates.Add(primaryTargetId);
        if (state.WolvesBitesAllowedTonight >= 2 && !string.IsNullOrWhiteSpace(state.WolfSecondTargetId) && state.WolfSecondTargetId != primaryTargetId)
            candidates.Add(state.WolfSecondTargetId);

        // Apply Bodyguard protection & Elder 1st-bite shield
        state.PendingWolfVictimIds.Clear();
        foreach (var cid in candidates)
        {
            if (cid == state.ProtectedTonightId) continue;
            var victim = state.Players.FirstOrDefault(p => p.Id == cid && p.IsAlive);
            if (victim is null) continue;
            if (victim.Role == WerewolfRole.Elder && !victim.ElderShieldUsed)
            {
                victim.ElderShieldUsed = true;
                AddPrivateIntel(state, victim.Id, $"👴 Đêm {state.DayNumber}: Bạn bị Sói cắn nhưng đã sống sót nhờ 2 mạng của Già Làng!");
                continue;
            }
            state.PendingWolfVictimIds.Add(cid);
        }

        // Check if alive Witch can act
        var witch = state.Players.FirstOrDefault(p => p.IsAlive && p.Role == WerewolfRole.Witch);
        if (witch is not null && (!witch.WitchHealUsed || !witch.WitchPoisonUsed))
        {
            state.Phase = WerewolfPhase.NightWitch;
            return;
        }

        ResolveNightAndEnterDawn(state);
    }

    private static void ResolveNightAndEnterDawn(WerewolfRoomState state)
    {
        var diedNames = new List<string>();

        // Apply AlphaWolf curse on first victim if requested and not saved by Witch
        if (state.AlphaWantsCurseTonight && state.PendingWolfVictimIds.Count > 0)
        {
            var cursedId = state.PendingWolfVictimIds[0];
            var alpha = state.Players.FirstOrDefault(p => p.IsAlive && p.Role == WerewolfRole.AlphaWolf && !p.AlphaCurseUsed);
            var victim = state.Players.FirstOrDefault(p => p.Id == cursedId && p.IsAlive);
            if (alpha is not null && victim is not null && cursedId != state.WitchSavedId)
            {
                alpha.AlphaCurseUsed = true;
                victim.Role = WerewolfRole.Werewolf;
                victim.Faction = WerewolfFaction.Werewolf;
                state.PendingWolfVictimIds.RemoveAt(0);
                AddPrivateIntel(state, victim.Id, $"🩸 Đêm {state.DayNumber}: Bạn đã bị Sói Nguyền cắn và HÓA THÀNH MA SÓI! Hãy cùng bầy Sói chiến thắng!");
                foreach (var w in state.Players.Where(p => p.Faction == WerewolfFaction.Werewolf && p.Id != victim.Id))
                    AddPrivateIntel(state, w.Id, $"🩸 {victim.DisplayName} đã bị hóa thành Ma Sói đồng đội!");
            }
        }

        // Kill remaining wolf victims (excluding WitchSavedId)
        foreach (var vid in state.PendingWolfVictimIds.Where(id => id != state.WitchSavedId).ToList())
        {
            var victim = state.Players.FirstOrDefault(p => p.Id == vid && p.IsAlive);
            if (victim is not null)
            {
                diedNames.Add(victim.DisplayName);
                KillPlayerWithCascade(state, victim, killedByWolves: true);
            }
        }

        // Kill Witch's poisoned target
        if (!string.IsNullOrWhiteSpace(state.WitchPoisonedId))
        {
            var poisoned = state.Players.FirstOrDefault(p => p.Id == state.WitchPoisonedId && p.IsAlive);
            if (poisoned is not null)
            {
                diedNames.Add(poisoned.DisplayName);
                KillPlayerWithCascade(state, poisoned, killedByWolves: false);
            }
        }

        state.LastNightAnnouncement = diedNames.Count == 0
            ? $"🌅 Sáng Ngày {state.DayNumber}: Đêm qua là một đêm bình yên, không ai chết!"
            : $"🌅 Sáng Ngày {state.DayNumber}: Đêm qua {string.Join(", ", diedNames.Distinct())} đã thiệt mạng!";
        AppendLog(state, state.LastNightAnnouncement);

        if (CheckVictory(state)) return;

        if (state.PendingHunterIds.Count > 0)
        {
            state.PhaseAfterHunter = WerewolfPhase.DayDiscussion;
            state.Phase = WerewolfPhase.HunterRevenge;
            return;
        }

        state.Phase = WerewolfPhase.DayDiscussion;
    }

    private static void KillPlayerWithCascade(WerewolfRoomState state, WerewolfPlayer victim, bool killedByWolves)
    {
        if (!victim.IsAlive) return;
        victim.IsAlive = false;

        if (victim.Role == WerewolfRole.WolfCub)
        {
            state.WolfCubDiedLastCycle = true;
            AppendLog(state, $"🐾 Sói Con ({victim.DisplayName}) đã chết — đêm sau bầy Sói sẽ được cắn 2 người!");
        }

        if (victim.Role == WerewolfRole.Hunter)
        {
            state.PendingHunterIds.Enqueue(victim.Id);
        }

        if (killedByWolves && victim.Role == WerewolfRole.Knight)
        {
            var wolfVictim = state.Players.FirstOrDefault(p => p.IsAlive && p.Faction == WerewolfFaction.Werewolf);
            if (wolfVictim is not null)
            {
                AppendLog(state, $"⚔️ Hiệp Sĩ ({victim.DisplayName}) trước lúc chết đã đâm trúng độc {wolfVictim.DisplayName}!");
                KillPlayerWithCascade(state, wolfVictim, killedByWolves: false);
            }
        }

        // Lover heartbreak cascade!
        if (!string.IsNullOrWhiteSpace(victim.LoverPartnerId))
        {
            var partner = state.Players.FirstOrDefault(p => p.Id == victim.LoverPartnerId && p.IsAlive);
            if (partner is not null)
            {
                AppendLog(state, $"💔 {partner.DisplayName} đau buồn chết theo người yêu ({victim.DisplayName})!");
                KillPlayerWithCascade(state, partner, killedByWolves: false);
            }
        }
    }

    private static bool CheckVictory(WerewolfRoomState state)
    {
        var aliveWolves = state.Players.Count(p => p.IsAlive && p.Faction == WerewolfFaction.Werewolf);
        var aliveNonWolves = state.Players.Count(p => p.IsAlive && p.Faction != WerewolfFaction.Werewolf);

        if (aliveWolves == 0)
        {
            state.Phase = WerewolfPhase.GameOver;
            state.WinningFaction = WerewolfFaction.Villager;
            state.WinSummary = "🏆 PHE DÂN LÀNG CHIẾN THẮNG! Toàn bộ Ma Sói đã bị tiêu diệt!";
            AppendLog(state, state.WinSummary);
            return true;
        }

        if (aliveWolves >= aliveNonWolves)
        {
            state.Phase = WerewolfPhase.GameOver;
            state.WinningFaction = WerewolfFaction.Werewolf;
            state.WinSummary = $"🐺 PHE MA SÓI CHIẾN THẮNG! ({aliveWolves} Sói vs {aliveNonWolves} Dân còn sống).";
            AppendLog(state, state.WinSummary);
            return true;
        }

        return false;
    }

    public static bool IsWolfRole(WerewolfRole role) => role is
        WerewolfRole.Werewolf or WerewolfRole.AlphaWolf or WerewolfRole.WolfCub or WerewolfRole.WolfSeer;

    public static WerewolfFaction GetFaction(WerewolfRole role) => role switch
    {
        WerewolfRole.Werewolf or WerewolfRole.AlphaWolf or WerewolfRole.WolfCub or WerewolfRole.WolfSeer => WerewolfFaction.Werewolf,
        WerewolfRole.Jester => WerewolfFaction.Neutral,
        _ => WerewolfFaction.Villager
    };

    public static string GetRoleVietnameseName(WerewolfRole role) => role switch
    {
        WerewolfRole.Werewolf => "Ma Sói",
        WerewolfRole.AlphaWolf => "Sói Nguyền",
        WerewolfRole.WolfCub => "Sói Con",
        WerewolfRole.WolfSeer => "Sói Tiên Tri",
        WerewolfRole.Villager => "Dân Làng",
        WerewolfRole.Seer => "Tiên Tri",
        WerewolfRole.Bodyguard => "Bảo Vệ",
        WerewolfRole.Witch => "Phù Thủy",
        WerewolfRole.Hunter => "Thợ Săn",
        WerewolfRole.Elder => "Già Làng",
        WerewolfRole.Knight => "Hiệp Sĩ",
        WerewolfRole.Cupid => "Thần Tình Yêu",
        WerewolfRole.Mayor => "Thị Trưởng",
        WerewolfRole.Jester => "Chán Đời",
        _ => role.ToString()
    };

    private static string GetName(WerewolfRoomState state, string playerId) =>
        state.Players.FirstOrDefault(p => p.Id == playerId)?.DisplayName ?? playerId;

    private static void AddPrivateIntel(WerewolfRoomState state, string playerId, string msg)
    {
        if (!state.PrivateIntel.TryGetValue(playerId, out var list))
        {
            list = [];
            state.PrivateIntel[playerId] = list;
        }
        list.Add(msg);
    }

    private static void Shuffle<T>(IList<T> list, Random rng)
    {
        for (var i = list.Count - 1; i > 0; i--)
        {
            var j = rng.Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    private static void AppendLog(WerewolfRoomState state, string msg)
    {
        state.ActionLog.Add(msg);
        if (state.ActionLog.Count > 120)
            state.ActionLog.RemoveRange(0, state.ActionLog.Count - 120);
    }
}

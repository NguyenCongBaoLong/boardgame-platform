using BoardGame.Engine.Models;

namespace BoardGame.Engine.Ninja;

public sealed class NinjaEngine
{
    public const int MinPlayers = 4;
    public const int MaxPlayers = 11;
    public const int TargetHonorToWin = 10;
    public const int MaxEventLogEntries = 50;

    private readonly IRandomProvider _random;
    private readonly Func<DateTimeOffset> _utcNow;

    public NinjaEngine(
        IRandomProvider? random = null,
        Func<DateTimeOffset>? utcNow = null)
    {
        _random = random ?? new SystemRandomProvider();
        _utcNow = utcNow ?? (() => DateTimeOffset.UtcNow);
    }

    public NinjaGameState CreateRoom(
        string roomCode,
        string hostPlayerId,
        string hostDisplayName,
        string reconnectToken)
    {
        var name = NormalizeName(hostDisplayName);
        var state = new NinjaGameState
        {
            RoomCode = roomCode.Trim().ToUpperInvariant(),
            StateVersion = 1,
            Phase = NinjaPhase.WaitingForPlayers,
            Players =
            [
                new NinjaPlayerState
                {
                    PlayerId = hostPlayerId,
                    DisplayName = name,
                    ReconnectToken = reconnectToken,
                    IsHost = true,
                    IsConnected = true
                }
            ]
        };

        AppendEvent(state, "ROOM_CREATED", $"{name} đã tạo phòng Night of the Ninja {state.RoomCode}.", hostPlayerId);
        return state;
    }

    public EngineResult JoinRoom(
        NinjaGameState state,
        string playerId,
        string displayName,
        string reconnectToken)
    {
        if (state.Phase != NinjaPhase.WaitingForPlayers)
        {
            return EngineResult.Fail("Phòng đã bắt đầu, không thể vào thêm.");
        }

        if (state.Players.Count >= MaxPlayers)
        {
            return EngineResult.Fail($"Phòng tối đa {MaxPlayers} người chơi.");
        }

        var name = NormalizeName(displayName);
        if (string.IsNullOrWhiteSpace(name)) return EngineResult.Fail("Tên không được để trống.");
        if (state.Players.Any(p => p.PlayerId == playerId)) return EngineResult.Fail("Người chơi đã ở trong phòng.");

        state.Players.Add(new NinjaPlayerState
        {
            PlayerId = playerId,
            DisplayName = name,
            ReconnectToken = reconnectToken,
            IsHost = false,
            IsConnected = true
        });

        AppendEvent(state, "PLAYER_JOINED", $"{name} đã bước vào bóng tối.", playerId);
        BumpVersion(state);
        return EngineResult.Ok();
    }

    public EngineResult AddBot(NinjaGameState state, string requesterPlayerId)
    {
        if (state.Phase != NinjaPhase.WaitingForPlayers)
        {
            return EngineResult.Fail("Chỉ có thể thêm máy ở phòng chờ.");
        }

        var host = state.Players.FirstOrDefault(p => p.PlayerId == requesterPlayerId);
        if (host is null || !host.IsHost) return EngineResult.Fail("Chỉ chủ phòng mới có quyền thêm máy.");
        if (state.Players.Count >= MaxPlayers) return EngineResult.Fail($"Đã đủ tối đa {MaxPlayers} người chơi.");

        var num = 1;
        while (state.Players.Any(p => p.DisplayName == $"Ninja Máy {num}")) num++;

        var botId = $"nbot-{Guid.NewGuid():N}"[..10];
        var botName = $"Ninja Máy {num}";
        state.Players.Add(new NinjaPlayerState
        {
            PlayerId = botId,
            DisplayName = botName,
            ReconnectToken = string.Empty,
            IsHost = false,
            IsBot = true,
            IsConnected = true
        });

        AppendEvent(state, "BOT_ADDED", $"🤖 {botName} đã gia nhập phòng.", botId);
        BumpVersion(state);
        return EngineResult.Ok();
    }

    public EngineResult RemoveBot(NinjaGameState state, string requesterPlayerId, string botPlayerId)
    {
        if (state.Phase != NinjaPhase.WaitingForPlayers) return EngineResult.Fail("Chỉ xóa máy ở phòng chờ.");
        var host = state.Players.FirstOrDefault(p => p.PlayerId == requesterPlayerId);
        if (host is null || !host.IsHost) return EngineResult.Fail("Chỉ chủ phòng mới có quyền xóa máy.");

        var bot = state.Players.FirstOrDefault(p => p.PlayerId == botPlayerId && p.IsBot);
        if (bot is null) return EngineResult.Fail("Không tìm thấy máy này.");

        state.Players.Remove(bot);
        AppendEvent(state, "BOT_REMOVED", $"Đã xóa {bot.DisplayName} khỏi phòng.", requesterPlayerId);
        BumpVersion(state);
        return EngineResult.Ok();
    }

    public EngineResult SetConnectionStatus(NinjaGameState state, string playerId, bool isConnected)
    {
        var p = state.Players.FirstOrDefault(x => x.PlayerId == playerId);
        if (p is null) return EngineResult.Fail("Không tìm thấy người chơi.");
        if (p.IsConnected == isConnected) return EngineResult.Ok();
        p.IsConnected = isConnected;
        BumpVersion(state);
        return EngineResult.Ok();
    }

    public EngineResult StartGame(NinjaGameState state, string requesterPlayerId)
    {
        if (state.Phase != NinjaPhase.WaitingForPlayers)
        {
            return EngineResult.Fail("Ván đấu đang diễn ra.");
        }

        var host = state.Players.FirstOrDefault(p => p.PlayerId == requesterPlayerId);
        if (host is null || !host.IsHost) return EngineResult.Fail("Chỉ chủ phòng mới có quyền bắt đầu.");
        if (state.Players.Count < MinPlayers || state.Players.Count > MaxPlayers)
        {
            return EngineResult.Fail($"Night of the Ninja cần từ {MinPlayers} đến {MaxPlayers} người chơi.");
        }

        state.RoundNumber = 0;
        state.WinnerPlayerIds.Clear();
        foreach (var p in state.Players) p.HonorPoints = 0;

        BeginNewRound(state);
        BumpVersion(state);
        return EngineResult.Ok();
    }

    public EngineResult StartNextRound(NinjaGameState state, string requesterPlayerId)
    {
        if (state.Phase != NinjaPhase.RoundReveal)
        {
            return EngineResult.Fail("Chưa kết thúc vòng hiện tại.");
        }

        var host = state.Players.FirstOrDefault(p => p.PlayerId == requesterPlayerId);
        if (host is null || !host.IsHost) return EngineResult.Fail("Chỉ chủ phòng mới có quyền sang vòng mới.");

        BeginNewRound(state);
        BumpVersion(state);
        return EngineResult.Ok();
    }

    public EngineResult SubmitDraftPick(NinjaGameState state, string playerId, string cardId)
    {
        if (state.Phase is not (NinjaPhase.DraftStep1 or NinjaPhase.DraftStep2))
        {
            return EngineResult.Fail("Hiện không phải giai đoạn chọn bài Draft.");
        }

        var player = state.Players.FirstOrDefault(p => p.PlayerId == playerId);
        if (player is null) return EngineResult.Fail("Không tìm thấy người chơi.");
        if (player.HasSubmittedDraft) return EngineResult.Fail("Bạn đã chọn bài cho bước Draft này rồi.");

        var chosen = player.DraftPack.FirstOrDefault(c => c.Id == cardId);
        if (chosen is null) return EngineResult.Fail("Lá bài không nằm trong gói Draft của bạn.");

        player.DraftPack.Remove(chosen);
        player.Hand.Add(chosen);
        player.HasSubmittedDraft = true;

        if (state.Players.All(p => p.HasSubmittedDraft))
        {
            if (state.Phase == NinjaPhase.DraftStep1)
            {
                // Pass remaining 2 cards clockwise to next player
                var packs = state.Players.Select(p => p.DraftPack.ToList()).ToList();
                for (var i = 0; i < state.Players.Count; i++)
                {
                    var fromIdx = (i - 1 + state.Players.Count) % state.Players.Count;
                    state.Players[i].DraftPack = packs[fromIdx];
                    state.Players[i].HasSubmittedDraft = false;
                }

                state.Phase = NinjaPhase.DraftStep2;
                AppendEvent(state, "DRAFT_PASSED", "Mọi người đã chọn lá đầu tiên — chuyền 2 lá còn lại sang bên cạnh!");
            }
            else
            {
                // Discard last remaining card from each pack and enter Night Phase
                foreach (var p in state.Players)
                {
                    state.DiscardPile.AddRange(p.DraftPack);
                    p.DraftPack.Clear();
                    p.HasSubmittedDraft = false;
                    p.HasActedThisNightStep = false;
                }

                state.Phase = NinjaPhase.NightPhase;
                state.CurrentNightStep = NinjaNightStep.Spy;
                AppendEvent(state, "NIGHT_BEGINS", $"🌙 Đêm vòng {state.RoundNumber} bắt đầu!");
                AdvanceToNextActiveNightActor(state);
            }
        }

        BumpVersion(state);
        return EngineResult.Ok();
    }

    public EngineResult PlayNightCard(
        NinjaGameState state,
        string playerId,
        string cardId,
        string? targetPlayerId = null,
        string? secondTargetPlayerId = null)
    {
        if (state.Phase != NinjaPhase.NightPhase)
        {
            return EngineResult.Fail("Hiện không phải Pha Đêm.");
        }

        if (state.ActiveNightPlayerId != playerId)
        {
            return EngineResult.Fail("Chưa tới lượt hành động của bạn trong pha này.");
        }

        var actor = state.Players.First(p => p.PlayerId == playerId);
        var card = actor.Hand.FirstOrDefault(c => c.Id == cardId);
        if (card is null) return EngineResult.Fail("Lá bài không có trên tay bạn.");

        if (NinjaCatalog.GetNightStep(card.Type) != state.CurrentNightStep)
        {
            return EngineResult.Fail($"Lá {NinjaCatalog.GetCardName(card.Type)} không thuộc pha {state.CurrentNightStep}.");
        }

        switch (card.Type)
        {
            case NinjaCardType.Spy:
            {
                var target = ValidateOtherAlivePlayer(state, playerId, targetPlayerId, out var err);
                if (target is null) return EngineResult.Fail(err!);

                actor.Hand.Remove(card);
                state.DiscardPile.Add(card);
                actor.HasActedThisNightStep = true;

                RecordIntel(actor, new NinjaIntelEntry(target.PlayerId, target.HouseCard.House, target.HouseCard.Rank));
                AppendEvent(state, "SPY_PLAYED", $"🕵️ {actor.DisplayName} dùng Spy xem bí mật Gia tộc của {target.DisplayName}.", playerId);
                AdvanceToNextActiveNightActor(state);
                break;
            }

            case NinjaCardType.Mystic:
            {
                var target = ValidateOtherAlivePlayer(state, playerId, targetPlayerId, out var err);
                if (target is null) return EngineResult.Fail(err!);

                actor.Hand.Remove(card);
                state.DiscardPile.Add(card);
                actor.HasActedThisNightStep = true;

                var peekCard = target.Hand.FirstOrDefault();
                var seenTitle = peekCard is not null ? NinjaCatalog.GetCardName(peekCard.Type) : "Hết bài";
                RecordIntel(actor, new NinjaIntelEntry(target.PlayerId, target.HouseCard.House, target.HouseCard.Rank, seenTitle));

                AppendEvent(state, "MYSTIC_PLAYED", $"🔮 {actor.DisplayName} dùng Mystic soi Gia tộc & bài của {target.DisplayName}.", playerId);
                AdvanceToNextActiveNightActor(state);
                break;
            }

            case NinjaCardType.TricksterSwap:
            {
                var t1 = state.Players.FirstOrDefault(p => p.PlayerId == targetPlayerId && p.IsAlive);
                var t2 = state.Players.FirstOrDefault(p => p.PlayerId == secondTargetPlayerId && p.IsAlive);
                if (t1 is null || t2 is null || t1.PlayerId == t2.PlayerId)
                {
                    return EngineResult.Fail("Shapeshifter cần chọn 2 người chơi còn sống khác nhau để tráo Gia tộc.");
                }

                actor.Hand.Remove(card);
                state.DiscardPile.Add(card);
                actor.HasActedThisNightStep = true;

                (t1.HouseCard, t2.HouseCard) = (t2.HouseCard, t1.HouseCard);
                t1.IsHousePubliclyRevealed = false;
                t2.IsHousePubliclyRevealed = false;

                AppendEvent(state, "TRICKSTER_SWAP", $"🎭 {actor.DisplayName} dùng Shapeshifter tráo bí mật thẻ Gia tộc giữa {t1.DisplayName} và {t2.DisplayName}!", playerId);
                AdvanceToNextActiveNightActor(state);
                break;
            }

            case NinjaCardType.TricksterReveal:
            {
                var target = ValidateOtherAlivePlayer(state, playerId, targetPlayerId, out var err);
                if (target is null) return EngineResult.Fail(err!);

                actor.Hand.Remove(card);
                state.DiscardPile.Add(card);
                actor.HasActedThisNightStep = true;
                target.IsHousePubliclyRevealed = true;

                AppendEvent(
                    state,
                    "TRICKSTER_REVEAL",
                    $"🎭 {actor.DisplayName} dùng Troublemaker ép {target.DisplayName} lộ Gia tộc: {NinjaCatalog.GetHouseName(target.HouseCard.House)} (Rank {target.HouseCard.Rank})!",
                    playerId);
                AdvanceToNextActiveNightActor(state);
                break;
            }

            case NinjaCardType.BlindAssassin:
            {
                var target = ValidateOtherAlivePlayer(state, playerId, targetPlayerId, out var err);
                if (target is null) return EngineResult.Fail(err!);

                actor.Hand.Remove(card);
                state.DiscardPile.Add(card);
                actor.HasActedThisNightStep = true;

                ResolveAssassination(state, actor, target, "Blind Assassin");
                AdvanceToNextActiveNightActor(state);
                break;
            }

            case NinjaCardType.Shinobi:
            {
                var target = ValidateOtherAlivePlayer(state, playerId, targetPlayerId, out var err);
                if (target is null) return EngineResult.Fail(err!);

                actor.Hand.Remove(card);
                state.DiscardPile.Add(card);
                actor.HasActedThisNightStep = true;

                RecordIntel(actor, new NinjaIntelEntry(target.PlayerId, target.HouseCard.House, target.HouseCard.Rank));
                state.ShinobiPending = new ShinobiPendingState
                {
                    ActorPlayerId = actor.PlayerId,
                    TargetPlayerId = target.PlayerId,
                    TargetHouse = target.HouseCard
                };
                state.Phase = NinjaPhase.ShinobiDecision;

                AppendEvent(state, "SHINOBI_PEEKED", $"🥷 {actor.DisplayName} dùng Shinobi áp sát {target.DisplayName} — đang quyết định giết hay tha...", playerId);
                break;
            }

            default:
                return EngineResult.Fail("Lá bài này không thể đánh chủ động.");
        }

        BumpVersion(state);
        return EngineResult.Ok();
    }

    public EngineResult PassNightStep(NinjaGameState state, string playerId)
    {
        if (state.Phase != NinjaPhase.NightPhase || state.ActiveNightPlayerId != playerId)
        {
            return EngineResult.Fail("Chưa tới lượt của bạn.");
        }

        var actor = state.Players.First(p => p.PlayerId == playerId);
        actor.HasActedThisNightStep = true;
        AppendEvent(state, "NIGHT_PASSED", $"{actor.DisplayName} chọn ẩn mình (không đánh bài pha {state.CurrentNightStep}).", playerId);
        AdvanceToNextActiveNightActor(state);
        BumpVersion(state);
        return EngineResult.Ok();
    }

    public EngineResult ResolveShinobiDecision(NinjaGameState state, string playerId, bool killTarget)
    {
        if (state.Phase != NinjaPhase.ShinobiDecision || state.ShinobiPending is null)
        {
            return EngineResult.Fail("Không có quyết định Shinobi nào đang chờ.");
        }

        if (state.ShinobiPending.ActorPlayerId != playerId)
        {
            return EngineResult.Fail("Bạn không phải người đánh Shinobi.");
        }

        var actor = state.Players.First(p => p.PlayerId == playerId);
        var target = state.Players.First(p => p.PlayerId == state.ShinobiPending.TargetPlayerId);
        state.ShinobiPending = null;
        state.Phase = NinjaPhase.NightPhase;

        if (killTarget)
        {
            ResolveAssassination(state, actor, target, "Shinobi");
        }
        else
        {
            AppendEvent(state, "SHINOBI_SPARED", $"🥷 {actor.DisplayName} quyết định tha mạng cho {target.DisplayName}.", playerId);
        }

        AdvanceToNextActiveNightActor(state);
        BumpVersion(state);
        return EngineResult.Ok();
    }

    public EngineResult RestartGame(NinjaGameState state, string requesterPlayerId)
    {
        if (state.Phase != NinjaPhase.GameOver) return EngineResult.Fail("Ván đấu chưa kết thúc.");
        var host = state.Players.FirstOrDefault(p => p.PlayerId == requesterPlayerId);
        if (host is null || !host.IsHost) return EngineResult.Fail("Chỉ chủ phòng mới có quyền tạo ván mới.");

        state.Phase = NinjaPhase.WaitingForPlayers;
        state.RoundNumber = 0;
        state.ActiveNightPlayerId = null;
        state.ShinobiPending = null;
        state.LastRoundSummary = null;
        state.WinnerPlayerIds.Clear();
        foreach (var p in state.Players)
        {
            p.HonorPoints = 0;
            p.IsAlive = true;
            p.Hand.Clear();
            p.DraftPack.Clear();
            p.KnownIntel.Clear();
            p.IsHousePubliclyRevealed = false;
        }

        AppendEvent(state, "GAME_RESET", $"{host.DisplayName} đã đưa phòng Night of the Ninja về sảnh chờ.", requesterPlayerId);
        BumpVersion(state);
        return EngineResult.Ok();
    }

    private void BeginNewRound(NinjaGameState state)
    {
        state.RoundNumber++;
        state.DiscardPile.Clear();
        state.Deck.Clear();
        state.ShinobiPending = null;
        state.ActiveNightPlayerId = null;
        state.LastRoundSummary = null;

        // 1. Build & deal House Cards (equal Lotus & Crane ranks 1..k, plus Ronin if odd player count)
        var houses = BuildHouseCards(state.Players.Count);
        ShuffleList(houses);

        // 2. Build & deal 3 Ninja cards per player for Draft
        state.Deck.AddRange(BuildNinjaDeck(state, state.Players.Count));
        ShuffleList(state.Deck);

        for (var i = 0; i < state.Players.Count; i++)
        {
            var p = state.Players[i];
            p.IsAlive = true;
            p.HouseCard = houses[i];
            p.IsHousePubliclyRevealed = false;
            p.Hand.Clear();
            p.DraftPack.Clear();
            p.KnownIntel.Clear();
            p.HasSubmittedDraft = false;
            p.HasActedThisNightStep = false;

            for (var c = 0; c < 3 && state.Deck.Count > 0; c++)
            {
                p.DraftPack.Add(state.Deck[0]);
                state.Deck.RemoveAt(0);
            }
        }

        state.Phase = NinjaPhase.DraftStep1;
        AppendEvent(state, "ROUND_STARTED", $"🏮 Vòng {state.RoundNumber} bắt đầu! Mọi người chọn giữ 1 trong 3 lá bài Ninja.");
    }

    private void ResolveAssassination(
        NinjaGameState state,
        NinjaPlayerState attacker,
        NinjaPlayerState target,
        string sourceLabel)
    {
        // Check Mirror Monk counter-kill!
        var mirror = target.Hand.FirstOrDefault(c => c.Type == NinjaCardType.MirrorMonk);
        if (mirror is not null)
        {
            target.Hand.Remove(mirror);
            state.DiscardPile.Add(mirror);
            attacker.IsAlive = false;
            AppendEvent(
                state,
                "MIRROR_MONK_TRIGGERED",
                $"🛡️ {target.DisplayName} lật Mirror Monk phản đòn {sourceLabel}! {attacker.DisplayName} bị tiêu diệt ngược!",
                target.PlayerId);
            return;
        }

        target.IsAlive = false;
        AppendEvent(
            state,
            "PLAYER_KILLED",
            $"🗡️ {attacker.DisplayName} dùng {sourceLabel} ám sát {target.DisplayName}! (Gia tộc vẫn được giữ bí mật)",
            attacker.PlayerId);

        // Check Martyr honor token!
        var martyr = target.Hand.FirstOrDefault(c => c.Type == NinjaCardType.Martyr);
        if (martyr is not null)
        {
            target.Hand.Remove(martyr);
            state.DiscardPile.Add(martyr);
            var pts = DrawHonorTokenValue();
            target.HonorPoints += pts;
            AppendEvent(
                state,
                "MARTYR_TRIGGERED",
                $"🩸 {target.DisplayName} lật Martyr! Nhận ngay Token Danh dự +{pts} điểm khi hy sinh!",
                target.PlayerId);
        }
    }

    private void AdvanceToNextActiveNightActor(NinjaGameState state)
    {
        while ((int)state.CurrentNightStep <= (int)NinjaNightStep.Shinobi)
        {
            var nextActor = state.Players
                .Where(p =>
                    p.IsAlive &&
                    !p.HasActedThisNightStep &&
                    p.Hand.Any(c => NinjaCatalog.GetNightStep(c.Type) == state.CurrentNightStep))
                .OrderBy(p => p.Hand
                    .Where(c => NinjaCatalog.GetNightStep(c.Type) == state.CurrentNightStep)
                    .Min(c => c.Priority > 0 ? c.Priority : int.MaxValue))
                .FirstOrDefault();

            if (nextActor is not null)
            {
                state.ActiveNightPlayerId = nextActor.PlayerId;
                return;
            }

            if (state.CurrentNightStep == NinjaNightStep.Shinobi)
            {
                ResolveDawnAndScoring(state);
                return;
            }

            state.CurrentNightStep = (NinjaNightStep)((int)state.CurrentNightStep + 1);
            foreach (var p in state.Players) p.HasActedThisNightStep = false;
        }
    }

    private void ResolveDawnAndScoring(NinjaGameState state)
    {
        state.ActiveNightPlayerId = null;

        var aliveLotus = state.Players.Where(p => p.IsAlive && p.HouseCard.House == NinjaHouse.Lotus).ToList();
        var aliveCrane = state.Players.Where(p => p.IsAlive && p.HouseCard.House == NinjaHouse.Crane).ToList();
        var aliveRonins = state.Players.Where(p => p.IsAlive && p.HouseCard.House == NinjaHouse.Ronin).ToList();

        // Check surviving Masterminds!
        var lotusMastermind = aliveLotus.Any(p => p.Hand.Any(c => c.Type == NinjaCardType.Mastermind));
        var craneMastermind = aliveCrane.Any(p => p.Hand.Any(c => c.Type == NinjaCardType.Mastermind));

        NinjaHouse? winningHouse = null;
        string reason;

        if (lotusMastermind && !craneMastermind)
        {
            winningHouse = NinjaHouse.Lotus;
            reason = "Gia tộc Sen thắng nhờ Mastermind sống sót!";
        }
        else if (craneMastermind && !lotusMastermind)
        {
            winningHouse = NinjaHouse.Crane;
            reason = "Gia tộc Hạc thắng nhờ Mastermind sống sót!";
        }
        else
        {
            var bestLotus = aliveLotus.Count > 0 ? aliveLotus.Min(p => p.HouseCard.Rank) : 99;
            var bestCrane = aliveCrane.Count > 0 ? aliveCrane.Min(p => p.HouseCard.Rank) : 99;

            if (bestLotus < bestCrane)
            {
                winningHouse = NinjaHouse.Lotus;
                reason = $"Gia tộc Sen thắng với người sống sót Rank {bestLotus}!";
            }
            else if (bestCrane < bestLotus)
            {
                winningHouse = NinjaHouse.Crane;
                reason = $"Gia tộc Hạc thắng với người sống sót Rank {bestCrane}!";
            }
            else
            {
                reason = "Hai gia tộc hòa nhau (cùng Rank cao nhất)!";
            }
        }

        var awardedNames = new List<string>();
        if (winningHouse is not null)
        {
            foreach (var member in state.Players.Where(p => p.HouseCard.House == winningHouse.Value))
            {
                var pts = DrawHonorTokenValue();
                member.HonorPoints += pts;
                awardedNames.Add($"{member.DisplayName} (+{pts})");
            }
        }

        foreach (var ronin in aliveRonins)
        {
            var pts = DrawHonorTokenValue();
            ronin.HonorPoints += pts;
            awardedNames.Add($"⚔️ Ronin {ronin.DisplayName} (+{pts})");
        }

        state.LastRoundSummary = awardedNames.Count > 0
            ? $"{reason} Thưởng Danh dự: {string.Join(", ", awardedNames)}."
            : reason;

        AppendEvent(state, "DAWN_REVEAL", $"🌅 Bình minh vòng {state.RoundNumber}! {state.LastRoundSummary}");

        // Check overall 10+ Honor victory!
        var maxHonor = state.Players.Max(p => p.HonorPoints);
        if (maxHonor >= TargetHonorToWin)
        {
            state.WinnerPlayerIds = state.Players
                .Where(p => p.HonorPoints == maxHonor)
                .Select(p => p.PlayerId)
                .ToList();
            state.Phase = NinjaPhase.GameOver;

            var winnerNames = string.Join(", ", state.Players
                .Where(p => state.WinnerPlayerIds.Contains(p.PlayerId))
                .Select(p => $"{p.DisplayName} ({p.HonorPoints}đ)"));
            AppendEvent(state, "GAME_OVER", $"🏆 Trò chơi kết thúc! Quán quân Danh dự: {winnerNames}!");
        }
        else
        {
            state.Phase = NinjaPhase.RoundReveal;
        }
    }

    private int DrawHonorTokenValue()
    {
        int[] pool = [2, 2, 3, 3, 3, 4];
        return pool[_random.Next(pool.Length)];
    }

    private static List<HouseCard> BuildHouseCards(int playerCount)
    {
        var pairs = playerCount / 2;
        var list = new List<HouseCard>(playerCount);
        for (var rank = 1; rank <= pairs; rank++)
        {
            list.Add(new HouseCard(NinjaHouse.Lotus, rank));
            list.Add(new HouseCard(NinjaHouse.Crane, rank));
        }

        if (playerCount % 2 == 1)
        {
            list.Add(new HouseCard(NinjaHouse.Ronin, 0));
        }

        return list;
    }

    private static List<NinjaCard> BuildNinjaDeck(NinjaGameState state, int playerCount)
    {
        var deck = new List<NinjaCard>();
        void Add(NinjaCardType type, int count, bool hasPriority = false)
        {
            for (var i = 0; i < count; i++)
            {
                deck.Add(new NinjaCard($"n-{state.NextCardSeq++}", type, hasPriority ? i + 1 : 0));
            }
        }

        // Balanced 33-card deck (supports up to 11 players × 3 draft cards) with authentic priority #1..#N
        Add(NinjaCardType.Spy, 6, hasPriority: true);
        Add(NinjaCardType.Mystic, 5, hasPriority: true);
        Add(NinjaCardType.TricksterSwap, 3, hasPriority: true);
        Add(NinjaCardType.TricksterReveal, 3, hasPriority: true);
        Add(NinjaCardType.BlindAssassin, 6, hasPriority: true);
        Add(NinjaCardType.Shinobi, 5, hasPriority: true);
        Add(NinjaCardType.MirrorMonk, 2);
        Add(NinjaCardType.Martyr, 2);
        Add(NinjaCardType.Mastermind, 2);

        // Ensure enough cards if needed
        var extraPriority = 7;
        while (deck.Count < playerCount * 3)
        {
            deck.Add(new NinjaCard($"n-{state.NextCardSeq++}", NinjaCardType.Spy, extraPriority++));
        }

        return deck;
    }

    private static void RecordIntel(NinjaPlayerState player, NinjaIntelEntry entry)
    {
        player.KnownIntel.RemoveAll(i => i.TargetPlayerId == entry.TargetPlayerId);
        player.KnownIntel.Add(entry);
    }

    private static NinjaPlayerState? ValidateOtherAlivePlayer(
        NinjaGameState state,
        string actorId,
        string? targetId,
        out string? error)
    {
        error = null;
        if (string.IsNullOrWhiteSpace(targetId))
        {
            error = "Vui lòng chọn mục tiêu.";
            return null;
        }
        if (actorId == targetId)
        {
            error = "Không thể tự chọn chính mình.";
            return null;
        }
        var target = state.Players.FirstOrDefault(p => p.PlayerId == targetId && p.IsAlive);
        if (target is null)
        {
            error = "Mục tiêu không tồn tại hoặc đã bị ám sát.";
            return null;
        }
        return target;
    }

    private void ShuffleList<T>(List<T> list)
    {
        for (var i = list.Count - 1; i > 0; i--)
        {
            var j = _random.Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    private void AppendEvent(NinjaGameState state, string type, string message, string? actorPlayerId = null)
    {
        state.EventLog.Add(new GameEvent(state.NextEventSeq++, _utcNow(), type, message, actorPlayerId));
        if (state.EventLog.Count > MaxEventLogEntries)
        {
            state.EventLog.RemoveRange(0, state.EventLog.Count - MaxEventLogEntries);
        }
    }

    private static void BumpVersion(NinjaGameState state) => state.StateVersion++;

    private static string NormalizeName(string name)
    {
        var trimmed = (name ?? string.Empty).Trim();
        return trimmed.Length > 24 ? trimmed[..24] : trimmed;
    }
}

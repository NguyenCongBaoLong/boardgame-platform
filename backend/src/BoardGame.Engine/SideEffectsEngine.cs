namespace BoardGame.Engine;

public static class SideEffectsEngine
{
    public const int MinPlayers = 2;
    public const int MaxPlayers = 8;
    public const int MaxHandSize = 6;
    public const int DrawsPerTurn = 2;
    public const int MaxPlaysPerTurn = 2;

    public static SideEffectsRoomState CreateRoom(string roomCode, string hostId, string hostName)
    {
        var state = new SideEffectsRoomState
        {
            RoomCode = roomCode.Trim().ToUpperInvariant(),
            Phase = SideEffectsPhase.WaitingForPlayers
        };

        state.Players.Add(new SideEffectsPlayer
        {
            Id = hostId,
            DisplayName = hostName.Trim(),
            SeatIndex = 0,
            IsHost = true,
            IsConnected = true
        });

        AppendLog(state, $"💊 {hostName.Trim()} đã tạo phòng Side Effects ({state.RoomCode}).");
        return state;
    }

    public static SideEffectsActionResult AddPlayer(SideEffectsRoomState state, string playerId, string displayName)
    {
        if (state.Phase != SideEffectsPhase.WaitingForPlayers)
            return SideEffectsActionResult.Fail("Ván đấu đã bắt đầu.");
        if (state.Players.Count >= MaxPlayers)
            return SideEffectsActionResult.Fail($"Phòng Side Effects tối đa {MaxPlayers} người chơi.");
        if (state.Players.Any(p => p.Id == playerId))
            return SideEffectsActionResult.Ok();

        state.Players.Add(new SideEffectsPlayer
        {
            Id = playerId,
            DisplayName = displayName.Trim(),
            SeatIndex = state.Players.Count,
            IsHost = false,
            IsConnected = true
        });

        AppendLog(state, $"🧠 {displayName.Trim()} đã tham gia phòng.");
        return SideEffectsActionResult.Ok();
    }

    public static SideEffectsActionResult AddBot(SideEffectsRoomState state, string requesterId)
    {
        var requester = state.Players.FirstOrDefault(p => p.Id == requesterId);
        if (requester is null || !requester.IsHost)
            return SideEffectsActionResult.Fail("Chỉ chủ phòng mới có thể thêm máy.");
        if (state.Phase != SideEffectsPhase.WaitingForPlayers)
            return SideEffectsActionResult.Fail("Chỉ có thể thêm máy trong phòng chờ.");
        if (state.Players.Count >= MaxPlayers)
            return SideEffectsActionResult.Fail($"Phòng đã đủ tối đa {MaxPlayers} người.");

        var botNumber = 1;
        while (state.Players.Any(p => p.DisplayName.Equals($"Bot Bác Sĩ {botNumber}", StringComparison.OrdinalIgnoreCase)))
            botNumber++;

        var botId = $"bot-{Guid.NewGuid():N}"[..12];
        var botName = $"Bot Bác Sĩ {botNumber}";

        state.Players.Add(new SideEffectsPlayer
        {
            Id = botId,
            DisplayName = botName,
            SeatIndex = state.Players.Count,
            IsHost = false,
            IsBot = true,
            IsConnected = true
        });

        AppendLog(state, $"🤖 {botName} đã tham gia phòng.");
        return SideEffectsActionResult.Ok();
    }

    public static SideEffectsActionResult RemoveBot(SideEffectsRoomState state, string requesterId, string botId)
    {
        var requester = state.Players.FirstOrDefault(p => p.Id == requesterId);
        if (requester is null || !requester.IsHost)
            return SideEffectsActionResult.Fail("Chỉ chủ phòng mới có thể xoá máy.");
        if (state.Phase != SideEffectsPhase.WaitingForPlayers)
            return SideEffectsActionResult.Fail("Chỉ có thể xoá máy trong phòng chờ.");

        var bot = state.Players.FirstOrDefault(p => p.Id == botId && p.IsBot);
        if (bot is null)
            return SideEffectsActionResult.Fail("Không tìm thấy máy này.");

        state.Players.Remove(bot);
        for (var i = 0; i < state.Players.Count; i++)
            state.Players[i].SeatIndex = i;

        AppendLog(state, $"🤖 Đã xoá {bot.DisplayName} khỏi phòng.");
        return SideEffectsActionResult.Ok();
    }

    public static SideEffectsActionResult StartGame(SideEffectsRoomState state, string requesterId, Random? rng = null)
    {
        var requester = state.Players.FirstOrDefault(p => p.Id == requesterId);
        if (requester is null || !requester.IsHost)
            return SideEffectsActionResult.Fail("Chỉ chủ phòng mới có thể bắt đầu.");
        if (state.Phase != SideEffectsPhase.WaitingForPlayers)
            return SideEffectsActionResult.Fail("Ván đấu đang diễn ra.");
        if (state.Players.Count < MinPlayers || state.Players.Count > MaxPlayers)
            return SideEffectsActionResult.Fail($"Side Effects cần từ {MinPlayers} đến {MaxPlayers} người chơi.");

        rng ??= Random.Shared;

        var allCards = BuildOfficialDeck();
        var disorders = allCards.Where(c => c.Kind == SideEffectsCardKind.Disorder).ToList();
        var otherCards = allCards.Where(c => c.Kind != SideEffectsCardKind.Disorder).ToList();
        Shuffle(disorders, rng);

        // Official setup: 4 unique disorders for 2-5 players, 3 unique disorders for 6-8 players
        var disordersPerPlayer = state.Players.Count >= 6 ? 3 : 4;

        for (var i = 0; i < state.Players.Count; i++)
        {
            var p = state.Players[i];
            p.SeatIndex = i;
            p.Psyche = [];
            p.Hand = [];

            var chosenTypes = new HashSet<DisorderKind>();
            for (var d = 0; d < disordersPerPlayer; d++)
            {
                var idx = disorders.FindIndex(c => c.DisorderType.HasValue && !chosenTypes.Contains(c.DisorderType.Value));
                if (idx < 0) break;
                var card = disorders[idx];
                disorders.RemoveAt(idx);
                chosenTypes.Add(card.DisorderType!.Value);
                p.Psyche.Add(new PsycheSlot
                {
                    DisorderCardId = card.Id,
                    Disorder = card.DisorderType.Value,
                    AttachedDrug = null
                });
            }
        }

        // Remaining disorders shuffled back into main draw deck
        state.DrawPile = [.. otherCards, .. disorders];
        Shuffle(state.DrawPile, rng);
        state.DiscardPile = [];
        state.PendingTrades = [];

        // Deal 4 starting hand cards to each player
        foreach (var p in state.Players)
        {
            DrawCards(state, p, 4, rng);
        }

        state.CurrentPlayerIndex = 0;
        state.TurnNumber = 1;
        state.PlaysRemaining = MaxPlaysPerTurn;
        state.WinnerPlayerId = null;
        state.WinSummary = null;
        state.Phase = SideEffectsPhase.PlayerTurn;

        // First player draws 2 cards to begin their turn
        var first = state.Players[0];
        DrawCards(state, first, DrawsPerTurn, rng);

        AppendLog(state, $"💊 Ván Side Effects bắt đầu! ({state.Players.Count} người, {disordersPerPlayer} hội chứng/người). Lượt của {first.DisplayName} (đã rút 2 lá).");
        return SideEffectsActionResult.Ok();
    }

    public static SideEffectsActionResult RestartGame(SideEffectsRoomState state, string requesterId, Random? rng = null)
    {
        var requester = state.Players.FirstOrDefault(p => p.Id == requesterId);
        if (requester is null || !requester.IsHost)
            return SideEffectsActionResult.Fail("Chỉ chủ phòng mới có thể chơi ván mới.");

        state.Phase = SideEffectsPhase.WaitingForPlayers;
        return StartGame(state, requesterId, rng);
    }

    public static SideEffectsActionResult PlayCard(
        SideEffectsRoomState state,
        string playerId,
        string cardId,
        string? targetPlayerId = null,
        DisorderKind? targetDisorder = null,
        Random? rng = null)
    {
        if (state.Phase != SideEffectsPhase.PlayerTurn)
            return SideEffectsActionResult.Fail("Hiện không ở giai đoạn đánh bài.");

        var player = state.Players[state.CurrentPlayerIndex];
        if (player.Id != playerId)
            return SideEffectsActionResult.Fail($"Chưa tới lượt bạn (đang là lượt của {player.DisplayName}).");
        if (state.PlaysRemaining <= 0)
            return SideEffectsActionResult.Fail("Bạn đã đánh tối đa 2 lá trong lượt này. Hãy kết thúc lượt!");

        var card = player.Hand.FirstOrDefault(c => c.Id == cardId);
        if (card is null)
            return SideEffectsActionResult.Fail("Không tìm thấy lá bài này trên tay bạn.");

        rng ??= Random.Shared;

        switch (card.Kind)
        {
            case SideEffectsCardKind.Drug:
            {
                var slot = targetDisorder.HasValue
                    ? player.Psyche.FirstOrDefault(s => s.Disorder == targetDisorder.Value && !s.IsTreated)
                    : player.Psyche.FirstOrDefault(s => !s.IsTreated && (card.TreatsAnyDisorder || card.TreatsDisorders.Contains(s.Disorder)));

                if (slot is null)
                    return SideEffectsActionResult.Fail("Bạn không có hội chứng chưa trị nào phù hợp với thuốc này.");
                if (!card.TreatsAnyDisorder && !card.TreatsDisorders.Contains(slot.Disorder))
                    return SideEffectsActionResult.Fail($"Thuốc {card.Name} không trị được {GetDisorderName(slot.Disorder)}.");

                player.Hand.Remove(card);
                slot.AttachedDrug = card;
                AppendLog(state, $"💊 {player.DisplayName} uống {card.Name} để trị {GetDisorderName(slot.Disorder)}! (Cẩn thận tác dụng phụ!)");
                break;
            }

            case SideEffectsCardKind.Therapy:
            {
                var slot = targetDisorder.HasValue
                    ? player.Psyche.FirstOrDefault(s => s.Disorder == targetDisorder.Value)
                    : player.Psyche.FirstOrDefault(s => !s.IsTreated) ?? player.Psyche.FirstOrDefault();

                if (slot is null)
                    return SideEffectsActionResult.Fail("Tâm lý bạn không còn hội chứng nào.");

                player.Hand.Remove(card);
                if (slot.AttachedDrug is not null) state.DiscardPile.Add(slot.AttachedDrug);
                player.Psyche.Remove(slot);
                state.DiscardPile.Add(card);
                AppendLog(state, $"🛋️ {player.DisplayName} dùng Trị Liệu Tâm Lý chữa dứt điểm {GetDisorderName(slot.Disorder)} (không tác dụng phụ)!");
                break;
            }

            case SideEffectsCardKind.Disorder:
            {
                if (!card.DisorderType.HasValue)
                    return SideEffectsActionResult.Fail("Lá hội chứng không hợp lệ.");

                var target = state.Players.FirstOrDefault(p => p.Id == targetPlayerId && p.Id != player.Id);
                if (target is null)
                    return SideEffectsActionResult.Fail("Hãy chọn 1 đối thủ đang bị tác dụng phụ tương ứng.");

                var disorder = card.DisorderType.Value;
                if (!target.ExposedSideEffects.Contains(disorder))
                    return SideEffectsActionResult.Fail($"{target.DisplayName} không có thuốc nào gây tác dụng phụ {GetDisorderName(disorder)}.");
                if (target.Psyche.Any(s => s.Disorder == disorder))
                    return SideEffectsActionResult.Fail($"{target.DisplayName} đã có sẵn {GetDisorderName(disorder)} rồi.");

                player.Hand.Remove(card);
                target.Psyche.Add(new PsycheSlot
                {
                    DisorderCardId = card.Id,
                    Disorder = disorder,
                    AttachedDrug = null
                });
                AppendLog(state, $"☣️ {player.DisplayName} kích hoạt TÁC DỤNG PHỤ: gán {GetDisorderName(disorder)} lên {target.DisplayName}!");
                break;
            }

            case SideEffectsCardKind.Overdose:
            {
                var target = state.Players.FirstOrDefault(p => p.Id == targetPlayerId && p.Id != player.Id);
                if (target is null)
                    return SideEffectsActionResult.Fail("Hãy chọn 1 đối thủ đang dùng thuốc.");

                var treatedSlot = targetDisorder.HasValue
                    ? target.Psyche.FirstOrDefault(s => s.Disorder == targetDisorder.Value && s.IsTreated)
                    : target.Psyche.FirstOrDefault(s => s.IsTreated);
                if (treatedSlot is null)
                    return SideEffectsActionResult.Fail($"{target.DisplayName} chưa có thuốc nào để gỡ.");

                player.Hand.Remove(card);
                state.DiscardPile.Add(treatedSlot.AttachedDrug!);
                treatedSlot.AttachedDrug = null;
                state.DiscardPile.Add(card);
                AppendLog(state, $"⚡ {player.DisplayName} đánh Quá Liều! Gỡ thuốc trị {GetDisorderName(treatedSlot.Disorder)} của {target.DisplayName}!");
                break;
            }

            case SideEffectsCardKind.Relapse:
            {
                var target = state.Players.FirstOrDefault(p => p.Id == targetPlayerId && p.Id != player.Id);
                if (target is null)
                    return SideEffectsActionResult.Fail("Hãy chọn 1 đối thủ để gây Tái Phát.");

                var treatedSlot = targetDisorder.HasValue
                    ? target.Psyche.FirstOrDefault(s => s.Disorder == targetDisorder.Value && s.IsTreated)
                    : target.Psyche.FirstOrDefault(s => s.IsTreated);

                if (treatedSlot is null && target.Hand.Count == 0)
                    return SideEffectsActionResult.Fail($"{target.DisplayName} không có thuốc hay bài để tái phát.");

                player.Hand.Remove(card);
                if (treatedSlot is not null)
                {
                    state.DiscardPile.Add(treatedSlot.AttachedDrug!);
                    treatedSlot.AttachedDrug = null;
                }
                if (target.Hand.Count > 0)
                {
                    var dropIdx = rng.Next(target.Hand.Count);
                    var dropped = target.Hand[dropIdx];
                    target.Hand.RemoveAt(dropIdx);
                    state.DiscardPile.Add(dropped);
                }
                state.DiscardPile.Add(card);
                AppendLog(state, $"🔄 {player.DisplayName} đánh Tái Phát lên {target.DisplayName} (gỡ thuốc & bỏ 1 lá trên tay)!");
                break;
            }

            case SideEffectsCardKind.GroupTherapy:
            {
                player.Hand.Remove(card);
                state.DiscardPile.Add(card);
                DrawCards(state, player, 2, rng);
                AppendLog(state, $"✨ {player.DisplayName} đánh Trị Liệu Nhóm và rút thêm 2 lá bài!");
                break;
            }

            case SideEffectsCardKind.SwitchMeds:
            {
                var target = state.Players.FirstOrDefault(p => p.Id == targetPlayerId && p.Id != player.Id);
                if (target is null || target.Hand.Count == 0)
                    return SideEffectsActionResult.Fail("Hãy chọn 1 đối thủ còn bài trên tay để tráo đơn thuốc.");

                player.Hand.Remove(card);
                state.DiscardPile.Add(card);
                var stealIdx = rng.Next(target.Hand.Count);
                var stolen = target.Hand[stealIdx];
                target.Hand.RemoveAt(stealIdx);
                player.Hand.Add(stolen);
                AppendLog(state, $"🔀 {player.DisplayName} đánh Đổi Đơn Thuốc, lấy trộm 1 lá bài từ {target.DisplayName}!");
                break;
            }

            case SideEffectsCardKind.Rehab:
            {
                var treatedSlot = targetDisorder.HasValue
                    ? player.Psyche.FirstOrDefault(s => s.Disorder == targetDisorder.Value && s.IsTreated)
                    : player.Psyche.FirstOrDefault(s => s.IsTreated);
                if (treatedSlot is null)
                    return SideEffectsActionResult.Fail("Thanh Lọc chỉ dùng cho hội chứng bạn ĐÃ uống thuốc (để xoá sạch tác dụng phụ).");

                player.Hand.Remove(card);
                state.DiscardPile.Add(treatedSlot.AttachedDrug!);
                player.Psyche.Remove(treatedSlot);
                state.DiscardPile.Add(card);
                AppendLog(state, $"🌿 {player.DisplayName} dùng Thanh Lọc xoá hoàn toàn {GetDisorderName(treatedSlot.Disorder)} cùng tác dụng phụ!");
                break;
            }

            case SideEffectsCardKind.Misdiagnosis:
            {
                var target = state.Players.FirstOrDefault(p => p.Id == targetPlayerId && p.Id != player.Id);
                if (target is null)
                    return SideEffectsActionResult.Fail("Hãy chọn 1 đối thủ để Chẩn Đoán Nhầm (hoán đổi hội chứng).");

                var mySlot = player.Psyche.FirstOrDefault(s => !s.IsTreated);
                if (mySlot is null)
                    return SideEffectsActionResult.Fail("Bạn không có hội chứng chưa trị nào để đổi.");

                var oppSlot = targetDisorder.HasValue
                    ? target.Psyche.FirstOrDefault(s => s.Disorder == targetDisorder.Value && !s.IsTreated)
                    : target.Psyche.FirstOrDefault(s => !s.IsTreated && player.Psyche.All(ms => ms.Disorder != s.Disorder));
                if (oppSlot is null)
                    return SideEffectsActionResult.Fail($"{target.DisplayName} không có hội chứng chưa trị phù hợp để đổi.");

                if (player.Psyche.Any(s => s.Disorder == oppSlot.Disorder))
                    return SideEffectsActionResult.Fail($"Bạn đã có sẵn {GetDisorderName(oppSlot.Disorder)} rồi.");
                if (target.Psyche.Any(s => s.Disorder == mySlot.Disorder))
                    return SideEffectsActionResult.Fail($"{target.DisplayName} đã có sẵn {GetDisorderName(mySlot.Disorder)} rồi.");

                player.Hand.Remove(card);
                state.DiscardPile.Add(card);

                (mySlot.Disorder, oppSlot.Disorder) = (oppSlot.Disorder, mySlot.Disorder);
                (mySlot.DisorderCardId, oppSlot.DisorderCardId) = (oppSlot.DisorderCardId, mySlot.DisorderCardId);

                AppendLog(state, $"🔀 {player.DisplayName} đánh Chẩn Đoán Nhầm! Đổi {GetDisorderName(oppSlot.Disorder)} lấy {GetDisorderName(mySlot.Disorder)} với {target.DisplayName}!");
                break;
            }
        }

        PruneStaleTrades(state);

        // Immediate victory check: 0 untreated disorders left!
        if (player.UntreatedCount == 0)
        {
            state.Phase = SideEffectsPhase.GameOver;
            state.WinnerPlayerId = player.Id;
            state.WinSummary = $"🏆 {player.DisplayName} đã chữa khỏi toàn bộ hội chứng tâm lý và chiến thắng Side Effects!";
            AppendLog(state, state.WinSummary);
            return SideEffectsActionResult.Ok();
        }

        state.PlaysRemaining--;
        if (state.PlaysRemaining <= 0)
        {
            FinishPlayPhase(state, player, rng);
        }

        return SideEffectsActionResult.Ok();
    }

    public static SideEffectsActionResult EndTurn(SideEffectsRoomState state, string playerId, Random? rng = null)
    {
        if (state.Phase != SideEffectsPhase.PlayerTurn)
            return SideEffectsActionResult.Fail("Hiện không thể kết thúc lượt.");

        var player = state.Players[state.CurrentPlayerIndex];
        if (player.Id != playerId)
            return SideEffectsActionResult.Fail("Chưa tới lượt bạn.");

        FinishPlayPhase(state, player, rng ?? Random.Shared);
        return SideEffectsActionResult.Ok();
    }

    public static SideEffectsActionResult DiscardCard(SideEffectsRoomState state, string playerId, string cardId, Random? rng = null)
    {
        if (state.Phase != SideEffectsPhase.DiscardExcess)
            return SideEffectsActionResult.Fail("Hiện không ở bước bỏ bài dư.");

        var player = state.Players[state.CurrentPlayerIndex];
        if (player.Id != playerId)
            return SideEffectsActionResult.Fail("Chưa tới lượt bạn.");

        var card = player.Hand.FirstOrDefault(c => c.Id == cardId);
        if (card is null)
            return SideEffectsActionResult.Fail("Không tìm thấy lá bài này.");

        player.Hand.Remove(card);
        state.DiscardPile.Add(card);
        PruneStaleTrades(state);

        if (player.Hand.Count <= MaxHandSize)
        {
            AdvanceToNextPlayer(state, rng ?? Random.Shared);
        }

        return SideEffectsActionResult.Ok();
    }

    public static SideEffectsActionResult CycleCard(
        SideEffectsRoomState state,
        string playerId,
        string cardId,
        Random? rng = null)
    {
        if (state.Phase != SideEffectsPhase.PlayerTurn)
            return SideEffectsActionResult.Fail("Hiện không ở giai đoạn đánh bài.");

        var player = state.Players[state.CurrentPlayerIndex];
        if (player.Id != playerId)
            return SideEffectsActionResult.Fail($"Chưa tới lượt bạn (đang là lượt của {player.DisplayName}).");
        if (state.PlaysRemaining <= 0)
            return SideEffectsActionResult.Fail("Bạn đã hết lượt hành động trong turn này.");

        var card = player.Hand.FirstOrDefault(c => c.Id == cardId);
        if (card is null)
            return SideEffectsActionResult.Fail("Không tìm thấy lá bài này trên tay bạn.");

        rng ??= Random.Shared;
        player.Hand.Remove(card);
        state.DiscardPile.Add(card);
        DrawCards(state, player, 1, rng);
        PruneStaleTrades(state);

        AppendLog(state, $"🔄 {player.DisplayName} đổi 1 lá trên tay lấy 1 lá mới từ chồng rút.");

        state.PlaysRemaining--;
        if (state.PlaysRemaining <= 0)
        {
            FinishPlayPhase(state, player, rng);
        }

        return SideEffectsActionResult.Ok();
    }

    public static SideEffectsActionResult ProposeTrade(
        SideEffectsRoomState state,
        string fromPlayerId,
        string toPlayerId,
        string offeredCardId)
    {
        if (state.Phase is SideEffectsPhase.WaitingForPlayers or SideEffectsPhase.GameOver)
            return SideEffectsActionResult.Fail("Chỉ được đổi bài khi ván đấu đang diễn ra.");
        if (fromPlayerId == toPlayerId)
            return SideEffectsActionResult.Fail("Không thể tự đổi bài với chính mình.");

        var fromPlayer = state.Players.FirstOrDefault(p => p.Id == fromPlayerId);
        var toPlayer = state.Players.FirstOrDefault(p => p.Id == toPlayerId);
        if (fromPlayer is null || toPlayer is null)
            return SideEffectsActionResult.Fail("Người chơi không hợp lệ.");
        if (toPlayer.IsBot)
            return SideEffectsActionResult.Fail("Không thể thương lượng đổi bài với Máy (chỉ đổi với người chơi thật).");
        if (toPlayer.Hand.Count == 0)
            return SideEffectsActionResult.Fail($"{toPlayer.DisplayName} không còn bài trên tay để đổi.");

        var offered = fromPlayer.Hand.FirstOrDefault(c => c.Id == offeredCardId);
        if (offered is null)
            return SideEffectsActionResult.Fail("Lá bài đề nghị đổi không có trên tay bạn.");

        // Replace any existing offer from same sender to same recipient
        state.PendingTrades.RemoveAll(t => t.FromPlayerId == fromPlayerId && t.ToPlayerId == toPlayerId);

        state.PendingTrades.Add(new SideEffectsTradeOffer
        {
            Id = $"tr-{Guid.NewGuid():N}"[..10],
            FromPlayerId = fromPlayerId,
            ToPlayerId = toPlayerId,
            OfferedCardId = offeredCardId
        });

        AppendLog(state, $"🤝 {fromPlayer.DisplayName} gửi lời mời đổi bài cho {toPlayer.DisplayName}.");
        return SideEffectsActionResult.Ok();
    }

    public static SideEffectsActionResult AcceptTrade(
        SideEffectsRoomState state,
        string accepterId,
        string tradeId,
        string returnCardId)
    {
        if (state.Phase is SideEffectsPhase.WaitingForPlayers or SideEffectsPhase.GameOver)
            return SideEffectsActionResult.Fail("Ván đấu đã kết thúc.");

        PruneStaleTrades(state);
        var trade = state.PendingTrades.FirstOrDefault(t => t.Id == tradeId && t.ToPlayerId == accepterId);
        if (trade is null)
            return SideEffectsActionResult.Fail("Lời mời đổi bài không còn hiệu lực.");

        var fromPlayer = state.Players.FirstOrDefault(p => p.Id == trade.FromPlayerId);
        var toPlayer = state.Players.FirstOrDefault(p => p.Id == trade.ToPlayerId);
        if (fromPlayer is null || toPlayer is null)
            return SideEffectsActionResult.Fail("Người chơi không hợp lệ.");

        var offeredCard = fromPlayer.Hand.FirstOrDefault(c => c.Id == trade.OfferedCardId);
        var returnCard = toPlayer.Hand.FirstOrDefault(c => c.Id == returnCardId);
        if (offeredCard is null || returnCard is null)
            return SideEffectsActionResult.Fail("Một trong hai lá bài không còn trên tay.");

        // Atomic 1-for-1 swap!
        fromPlayer.Hand.Remove(offeredCard);
        toPlayer.Hand.Remove(returnCard);
        fromPlayer.Hand.Add(returnCard);
        toPlayer.Hand.Add(offeredCard);

        state.PendingTrades.Remove(trade);
        PruneStaleTrades(state);

        AppendLog(state, $"🤝 {fromPlayer.DisplayName} và {toPlayer.DisplayName} đã ĐỔI BÀI thành công!");
        return SideEffectsActionResult.Ok();
    }

    public static SideEffectsActionResult DeclineTrade(SideEffectsRoomState state, string playerId, string tradeId)
    {
        var trade = state.PendingTrades.FirstOrDefault(t =>
            t.Id == tradeId && (t.ToPlayerId == playerId || t.FromPlayerId == playerId));
        if (trade is null)
            return SideEffectsActionResult.Fail("Không tìm thấy lời mời đổi bài.");

        state.PendingTrades.Remove(trade);
        var actor = state.Players.FirstOrDefault(p => p.Id == playerId)?.DisplayName ?? "Người chơi";
        AppendLog(state, $"❌ {actor} đã huỷ/từ chối lời mời đổi bài.");
        return SideEffectsActionResult.Ok();
    }

    private static void PruneStaleTrades(SideEffectsRoomState state)
    {
        state.PendingTrades.RemoveAll(t =>
        {
            var from = state.Players.FirstOrDefault(p => p.Id == t.FromPlayerId);
            var to = state.Players.FirstOrDefault(p => p.Id == t.ToPlayerId);
            return from is null || to is null || to.Hand.Count == 0 ||
                   from.Hand.All(c => c.Id != t.OfferedCardId);
        });
    }

    public static SideEffectsPlayerViewDto ToPlayerView(SideEffectsRoomState state, string viewerId)
    {
        var viewer = state.Players.FirstOrDefault(p => p.Id == viewerId);
        var isStarted = state.Phase != SideEffectsPhase.WaitingForPlayers;
        var current = isStarted && state.Players.Count > 0
            ? state.Players[state.CurrentPlayerIndex]
            : null;
        var isMyTurn = current is not null && current.Id == viewerId;

        var playersDto = state.Players.Select(p => new SideEffectsPlayerPublicDto(
            p.Id,
            p.DisplayName,
            p.SeatIndex,
            p.IsHost,
            p.IsBot,
            p.IsConnected,
            isStarted && current?.Id == p.Id,
            p.Hand.Count,
            p.UntreatedCount,
            p.Psyche.Select(s => new PsycheSlotDto(s.DisorderCardId, s.Disorder, s.IsTreated, s.AttachedDrug)).ToList(),
            p.ExposedSideEffects.ToList())).ToList();

        var excess = state.Phase == SideEffectsPhase.DiscardExcess && isMyTurn && viewer is not null
            ? Math.Max(0, viewer.Hand.Count - MaxHandSize)
            : 0;

        SideEffectsTradeOfferDto? MapTrade(SideEffectsTradeOffer t)
        {
            var from = state.Players.FirstOrDefault(p => p.Id == t.FromPlayerId);
            var to = state.Players.FirstOrDefault(p => p.Id == t.ToPlayerId);
            var card = from?.Hand.FirstOrDefault(c => c.Id == t.OfferedCardId);
            if (from is null || to is null || card is null) return null;
            return new SideEffectsTradeOfferDto(t.Id, from.Id, from.DisplayName, to.Id, to.DisplayName, card);
        }

        var incomingTrades = state.PendingTrades
            .Where(t => t.ToPlayerId == viewerId)
            .Select(MapTrade)
            .Where(dto => dto is not null)
            .Cast<SideEffectsTradeOfferDto>()
            .ToList();

        var outgoingTrades = state.PendingTrades
            .Where(t => t.FromPlayerId == viewerId)
            .Select(MapTrade)
            .Where(dto => dto is not null)
            .Cast<SideEffectsTradeOfferDto>()
            .ToList();

        return new SideEffectsPlayerViewDto(
            state.RoomCode,
            state.Phase,
            viewerId,
            current?.Id,
            isMyTurn,
            state.TurnNumber,
            state.PlaysRemaining,
            excess,
            state.DrawPile.Count,
            state.DiscardPile.Count,
            viewer is not null ? viewer.Hand.ToList() : [],
            playersDto,
            incomingTrades,
            outgoingTrades,
            state.WinnerPlayerId,
            state.WinSummary,
            state.ActionLog.TakeLast(40).ToList());
    }

    public static bool StepOneBotAction(SideEffectsRoomState state, Random? rng = null)
    {
        rng ??= Random.Shared;
        if (state.Phase is SideEffectsPhase.WaitingForPlayers or SideEffectsPhase.GameOver)
            return false;

        var bot = state.Players[state.CurrentPlayerIndex];
        if (!bot.IsBot) return false;

        if (state.Phase == SideEffectsPhase.DiscardExcess)
        {
            // Discard least useful card (prefer unplayable disorder or extra action)
            var toDrop = bot.Hand.FirstOrDefault(c => c.Kind == SideEffectsCardKind.Disorder) ?? bot.Hand[0];
            return DiscardCard(state, bot.Id, toDrop.Id, rng).IsOk;
        }

        // 1) Try Therapy on untreated disorder
        var therapy = bot.Hand.FirstOrDefault(c => c.Kind == SideEffectsCardKind.Therapy);
        var untreated = bot.Psyche.FirstOrDefault(s => !s.IsTreated);
        if (therapy is not null && untreated is not null)
        {
            return PlayCard(state, bot.Id, therapy.Id, null, untreated.Disorder, rng).IsOk;
        }

        // 2) Try Drug on untreated disorder
        foreach (var drug in bot.Hand.Where(c => c.Kind == SideEffectsCardKind.Drug))
        {
            var match = bot.Psyche.FirstOrDefault(s => !s.IsTreated && (drug.TreatsAnyDisorder || drug.TreatsDisorders.Contains(s.Disorder)));
            if (match is not null)
            {
                return PlayCard(state, bot.Id, drug.Id, null, match.Disorder, rng).IsOk;
            }
        }

        // 3) Attack opponent closest to winning with Side Effect Disorder!
        var opponents = state.Players
            .Where(p => p.Id != bot.Id)
            .OrderBy(p => p.UntreatedCount)
            .ToList();

        foreach (var disorderCard in bot.Hand.Where(c => c.Kind == SideEffectsCardKind.Disorder && c.DisorderType.HasValue))
        {
            var d = disorderCard.DisorderType!.Value;
            var victim = opponents.FirstOrDefault(o => o.ExposedSideEffects.Contains(d) && o.Psyche.All(s => s.Disorder != d));
            if (victim is not null)
            {
                return PlayCard(state, bot.Id, disorderCard.Id, victim.Id, d, rng).IsOk;
            }
        }

        // 4) Overdose or Relapse on opponent closest to winning who has a treated disorder
        var attackCard = bot.Hand.FirstOrDefault(c => c.Kind is SideEffectsCardKind.Overdose or SideEffectsCardKind.Relapse);
        if (attackCard is not null)
        {
            var victim = opponents.FirstOrDefault(o => o.Psyche.Any(s => s.IsTreated));
            if (victim is not null)
            {
                var slot = victim.Psyche.First(s => s.IsTreated);
                return PlayCard(state, bot.Id, attackCard.Id, victim.Id, slot.Disorder, rng).IsOk;
            }
        }

        // 5) GroupTherapy or SwitchMeds or Rehab
        var group = bot.Hand.FirstOrDefault(c => c.Kind == SideEffectsCardKind.GroupTherapy);
        if (group is not null && bot.Hand.Count <= 5)
            return PlayCard(state, bot.Id, group.Id, null, null, rng).IsOk;

        var steal = bot.Hand.FirstOrDefault(c => c.Kind == SideEffectsCardKind.SwitchMeds);
        if (steal is not null)
        {
            var victim = opponents.FirstOrDefault(o => o.Hand.Count > 0);
            if (victim is not null)
                return PlayCard(state, bot.Id, steal.Id, victim.Id, null, rng).IsOk;
        }

        var rehab = bot.Hand.FirstOrDefault(c => c.Kind == SideEffectsCardKind.Rehab);
        if (rehab is not null && bot.Psyche.Any(s => s.IsTreated))
        {
            var slot = bot.Psyche.First(s => s.IsTreated);
            return PlayCard(state, bot.Id, rehab.Id, null, slot.Disorder, rng).IsOk;
        }

        // Nothing useful to play -> end turn
        return EndTurn(state, bot.Id, rng).IsOk;
    }

    private static void FinishPlayPhase(SideEffectsRoomState state, SideEffectsPlayer player, Random rng)
    {
        if (player.Hand.Count > MaxHandSize)
        {
            state.Phase = SideEffectsPhase.DiscardExcess;
            return;
        }
        AdvanceToNextPlayer(state, rng);
    }

    private static void AdvanceToNextPlayer(SideEffectsRoomState state, Random rng)
    {
        state.CurrentPlayerIndex = (state.CurrentPlayerIndex + 1) % state.Players.Count;
        if (state.CurrentPlayerIndex == 0) state.TurnNumber++;
        state.PlaysRemaining = MaxPlaysPerTurn;
        state.Phase = SideEffectsPhase.PlayerTurn;

        var next = state.Players[state.CurrentPlayerIndex];
        DrawCards(state, next, DrawsPerTurn, rng);
    }

    private static void DrawCards(SideEffectsRoomState state, SideEffectsPlayer player, int count, Random rng)
    {
        for (var i = 0; i < count; i++)
        {
            if (state.DrawPile.Count == 0 && state.DiscardPile.Count > 0)
            {
                state.DrawPile.AddRange(state.DiscardPile);
                state.DiscardPile.Clear();
                Shuffle(state.DrawPile, rng);
                AppendLog(state, "🔄 Đã xào lại chồng bài bỏ thành chồng rút mới.");
            }
            if (state.DrawPile.Count == 0) break;
            var top = state.DrawPile[^1];
            state.DrawPile.RemoveAt(state.DrawPile.Count - 1);
            player.Hand.Add(top);
        }
    }

    public static string GetDisorderName(DisorderKind d) => d switch
    {
        DisorderKind.Anxiety => "😰 Lo Âu",
        DisorderKind.Depression => "🌧️ Trầm Cảm",
        DisorderKind.Insomnia => "🌙 Mất Ngủ",
        DisorderKind.Paranoia => "👁️ Hoang Tưởng",
        DisorderKind.Mania => "⚡ Hưng Cảm",
        DisorderKind.Hallucinations => "🍄 Ảo Giác",
        DisorderKind.Addiction => "🎰 Nghiện Ngập",
        DisorderKind.Amnesia => "🌫️ Mất Trí Nhớ",
        _ => d.ToString()
    };

    public static List<SideEffectsCard> BuildOfficialDeck()
    {
        var deck = new List<SideEffectsCard>();
        var id = 1;

        // 32 Disorder Cards (4 copies of each of the 8 disorders)
        foreach (DisorderKind d in Enum.GetValues<DisorderKind>())
        {
            for (var copy = 0; copy < 4; copy++)
            {
                deck.Add(new SideEffectsCard(
                    $"se-dis-{id++}",
                    SideEffectsCardKind.Disorder,
                    GetDisorderName(d),
                    d,
                    [],
                    false,
                    []));
            }
        }

        // 36 Drug Cards (9 drugs x 4 copies)
        void AddDrug(string name, int copies, DisorderKind[] treats, DisorderKind[] sideEffects, bool treatsAny = false)
        {
            for (var i = 0; i < copies; i++)
            {
                deck.Add(new SideEffectsCard(
                    $"se-drg-{id++}",
                    SideEffectsCardKind.Drug,
                    name,
                    null,
                    treats,
                    treatsAny,
                    sideEffects));
            }
        }

        AddDrug("Calmox", 4, [DisorderKind.Anxiety, DisorderKind.Insomnia], [DisorderKind.Depression, DisorderKind.Amnesia]);
        AddDrug("Sunlift", 4, [DisorderKind.Depression, DisorderKind.Anxiety], [DisorderKind.Insomnia, DisorderKind.Mania]);
        AddDrug("Dreamex", 4, [DisorderKind.Insomnia, DisorderKind.Hallucinations], [DisorderKind.Amnesia, DisorderKind.Depression]);
        AddDrug("Clarion", 4, [DisorderKind.Paranoia, DisorderKind.Hallucinations], [DisorderKind.Anxiety, DisorderKind.Addiction]);
        AddDrug("Stabilix", 4, [DisorderKind.Mania, DisorderKind.Paranoia], [DisorderKind.Depression, DisorderKind.Insomnia]);
        AddDrug("Lucidil", 4, [DisorderKind.Hallucinations, DisorderKind.Amnesia], [DisorderKind.Paranoia, DisorderKind.Mania]);
        AddDrug("Detoxol", 4, [DisorderKind.Addiction, DisorderKind.Mania], [DisorderKind.Anxiety, DisorderKind.Hallucinations]);
        AddDrug("Memora", 4, [DisorderKind.Amnesia, DisorderKind.Addiction], [DisorderKind.Paranoia, DisorderKind.Hallucinations]);
        AddDrug("Placebo+", 4, [], [DisorderKind.Anxiety, DisorderKind.Paranoia, DisorderKind.Addiction], treatsAny: true);

        // 10 Therapy Cards
        for (var i = 0; i < 10; i++)
        {
            deck.Add(new SideEffectsCard($"se-thp-{id++}", SideEffectsCardKind.Therapy, "Trị Liệu Tâm Lý", null, [], true, []));
        }

        // 14 Episode / Action Cards
        for (var i = 0; i < 3; i++)
            deck.Add(new SideEffectsCard($"se-act-{id++}", SideEffectsCardKind.Overdose, "Quá Liều", null, [], false, []));
        for (var i = 0; i < 3; i++)
            deck.Add(new SideEffectsCard($"se-act-{id++}", SideEffectsCardKind.Relapse, "Tái Phát", null, [], false, []));
        for (var i = 0; i < 2; i++)
            deck.Add(new SideEffectsCard($"se-act-{id++}", SideEffectsCardKind.GroupTherapy, "Trị Liệu Nhóm", null, [], false, []));
        for (var i = 0; i < 3; i++)
            deck.Add(new SideEffectsCard($"se-act-{id++}", SideEffectsCardKind.SwitchMeds, "Đổi Đơn Thuốc", null, [], false, []));
        for (var i = 0; i < 3; i++)
            deck.Add(new SideEffectsCard($"se-act-{id++}", SideEffectsCardKind.Rehab, "Thanh Lọc", null, [], false, []));
        for (var i = 0; i < 3; i++)
            deck.Add(new SideEffectsCard($"se-act-{id++}", SideEffectsCardKind.Misdiagnosis, "Chẩn Đoán Nhầm", null, [], false, []));

        return deck;
    }

    private static void Shuffle<T>(IList<T> list, Random rng)
    {
        for (var i = list.Count - 1; i > 0; i--)
        {
            var j = rng.Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    private static void AppendLog(SideEffectsRoomState state, string msg)
    {
        state.ActionLog.Add(msg);
        if (state.ActionLog.Count > 120)
            state.ActionLog.RemoveRange(0, state.ActionLog.Count - 120);
    }
}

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

    public static SideEffectsActionResult StartGame(
        SideEffectsRoomState state,
        string requesterId,
        Random? rng = null,
        IReadOnlyCollection<string>? enabledExpansions = null)
    {
        var requester = state.Players.FirstOrDefault(p => p.Id == requesterId);
        if (requester is null || !requester.IsHost)
            return SideEffectsActionResult.Fail("Chỉ chủ phòng mới có thể bắt đầu.");
        if (state.Phase != SideEffectsPhase.WaitingForPlayers)
            return SideEffectsActionResult.Fail("Ván đấu đang diễn ra.");
        if (state.Players.Count < MinPlayers || state.Players.Count > MaxPlayers)
            return SideEffectsActionResult.Fail($"Side Effects cần từ {MinPlayers} đến {MaxPlayers} người chơi.");

        if (enabledExpansions is not null)
        {
            state.EnabledExpansions = new HashSet<string>(enabledExpansions, StringComparer.OrdinalIgnoreCase);
        }

        rng ??= Random.Shared;

        var allCards = BuildOfficialDeck();
        if (state.BoosterShotEnabled)
        {
            allCards.AddRange(BuildBoosterShotDeck());
        }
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

            case SideEffectsCardKind.Episode:
            {
                var target = state.Players.FirstOrDefault(p => p.Id == targetPlayerId && p.Id != player.Id);
                if (target is null)
                    return SideEffectsActionResult.Fail("Hãy chọn 1 đối thủ để kích hoạt Cơn bộc phát (Episode).");

                var untreatedSlots = target.Psyche.Where(s => !s.IsTreated).ToList();
                if (untreatedSlots.Count == 0)
                    return SideEffectsActionResult.Fail($"{target.DisplayName} không có rối loạn chưa trị nào để kích hoạt.");

                var chosenSlot = targetDisorder.HasValue
                    ? untreatedSlots.FirstOrDefault(s => s.Disorder == targetDisorder.Value)
                    : untreatedSlots[0];
                if (chosenSlot is null)
                    return SideEffectsActionResult.Fail($"{target.DisplayName} không có rối loạn chưa trị {GetDisorderName(targetDisorder!.Value)}.");

                player.Hand.Remove(card);
                state.DiscardPile.Add(card);

                string effectText = "không có tác dụng (hết bài/thuốc)";
                switch (chosenSlot.Disorder)
                {
                    case DisorderKind.Psychosis:
                    case DisorderKind.Paranoia:
                    {
                        var treatedSlot = target.Psyche.FirstOrDefault(s => s.IsTreated);
                        if (treatedSlot is not null)
                        {
                            state.DiscardPile.Add(treatedSlot.AttachedDrug!);
                            treatedSlot.AttachedDrug = null;
                            effectText = $"gỡ thuốc {GetDisorderName(treatedSlot.Disorder)}";
                        }
                        else
                        {
                            var dropped = DiscardRandomFromHand(state, target, 1, rng);
                            if (dropped > 0) effectText = "bỏ 1 lá";
                        }
                        break;
                    }
                    case DisorderKind.SuicidalThoughts:
                    {
                        var dropped = DiscardRandomFromHand(state, target, 2, rng);
                        if (dropped > 0) effectText = $"bỏ {dropped} lá";
                        break;
                    }
                    case DisorderKind.Insomnia:
                    {
                        var dropped = DiscardRandomFromHand(state, target, 1, rng);
                        DrawCards(state, player, 1, rng);
                        effectText = dropped > 0
                            ? $"bỏ 1 lá & {player.DisplayName} rút thêm 1 lá"
                            : $"{player.DisplayName} rút thêm 1 lá";
                        break;
                    }
                    case DisorderKind.Impotence:
                    case DisorderKind.Obsession:
                    {
                        if (target.Hand.Count > 0)
                        {
                            var idx = rng.Next(target.Hand.Count);
                            var stolen = target.Hand[idx];
                            target.Hand.RemoveAt(idx);
                            player.Hand.Add(stolen);
                            effectText = $"mất 1 lá cho {player.DisplayName}";
                        }
                        break;
                    }
                    case DisorderKind.Gambling:
                    {
                        if (target.Hand.Count > 0)
                        {
                            var idx = rng.Next(target.Hand.Count);
                            var stolen = target.Hand[idx];
                            target.Hand.RemoveAt(idx);
                            player.Hand.Add(stolen);
                            DrawCards(state, target, 1, rng);
                            effectText = "bị trộm 1 lá & rút 1 lá";
                        }
                        break;
                    }
                    default:
                    {
                        var dropped = DiscardRandomFromHand(state, target, 1, rng);
                        if (dropped > 0) effectText = "bỏ 1 lá";
                        break;
                    }
                }

                AppendLog(state, $"⚡ {player.DisplayName} đánh CƠN BỘC PHÁT kích hoạt {GetDisorderName(chosenSlot.Disorder)} của {target.DisplayName}: {effectText}!");
                break;
            }

            case SideEffectsCardKind.HighTolerance:
            {
                var target = state.Players.FirstOrDefault(p => p.Id == targetPlayerId && p.Id != player.Id);
                if (target is null)
                    return SideEffectsActionResult.Fail("Hãy chọn 1 đối thủ đang dùng thuốc.");

                var treatedSlot = targetDisorder.HasValue
                    ? target.Psyche.FirstOrDefault(s => s.Disorder == targetDisorder.Value && s.IsTreated)
                    : target.Psyche.FirstOrDefault(s => s.IsTreated);
                if (treatedSlot is null)
                    return SideEffectsActionResult.Fail($"{target.DisplayName} chưa có thuốc nào để vô hiệu hoá.");

                player.Hand.Remove(card);
                state.DiscardPile.Add(treatedSlot.AttachedDrug!);
                treatedSlot.AttachedDrug = null;
                state.DiscardPile.Add(card);
                AppendLog(state, $"🛡️ {player.DisplayName} đánh Kháng Thuốc Cao! Gỡ bỏ thuốc trị {GetDisorderName(treatedSlot.Disorder)} của {target.DisplayName}!");
                break;
            }

            case SideEffectsCardKind.SecondOpinion:
            {
                player.Hand.Remove(card);
                state.DiscardPile.Add(card);
                DrawCards(state, player, 3, rng);
                AppendLog(state, $"🩺 {player.DisplayName} dùng Ý Kiến Thứ Hai — rút ngay 3 lá bài mới!");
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
                    return SideEffectsActionResult.Fail($"{target.DisplayName} chưa có thuốc nào để gây Quá Liều.");

                player.Hand.Remove(card);
                state.DiscardPile.Add(card);
                state.DiscardPile.Add(treatedSlot.AttachedDrug!);
                treatedSlot.AttachedDrug = null;
                var dropped = DiscardRandomFromHand(state, target, 1, rng);
                AppendLog(state, $"💉 {player.DisplayName} đánh QUÁ LIỀU lên {target.DisplayName}: gỡ thuốc {GetDisorderName(treatedSlot.Disorder)} & ép bỏ {dropped} lá!");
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
        if (toPlayer.Hand.Count == 0)
            return SideEffectsActionResult.Fail($"{toPlayer.DisplayName} không còn bài trên tay để đổi.");

        var offered = fromPlayer.Hand.FirstOrDefault(c => c.Id == offeredCardId);
        if (offered is null)
            return SideEffectsActionResult.Fail("Lá bài đề nghị đổi không có trên tay bạn.");

        // If target is a Bot, auto-accept the trade immediately so players can trade in Bot rooms too!
        if (toPlayer.IsBot)
        {
            var botCard = toPlayer.Hand.FirstOrDefault(c => c.Kind != SideEffectsCardKind.Therapy) ?? toPlayer.Hand[0];
            fromPlayer.Hand.Remove(offered);
            toPlayer.Hand.Remove(botCard);
            fromPlayer.Hand.Add(botCard);
            toPlayer.Hand.Add(offered);
            PruneStaleTrades(state);
            AppendLog(state, $"🤝 {fromPlayer.DisplayName} đã đổi bài 1-1 với {toPlayer.DisplayName}!");
            return SideEffectsActionResult.Ok();
        }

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

        // 1) Try Therapy on untreated disorder (prioritize Anorexia since no drug can cure it!)
        var therapy = bot.Hand.FirstOrDefault(c => c.Kind == SideEffectsCardKind.Therapy);
        var anorexiaSlot = bot.Psyche.FirstOrDefault(s => !s.IsTreated && s.Disorder == DisorderKind.Anorexia);
        var untreated = anorexiaSlot ?? bot.Psyche.FirstOrDefault(s => !s.IsTreated);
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

        // 4) HighTolerance on opponent closest to winning who has a treated disorder
        var highTol = bot.Hand.FirstOrDefault(c => c.Kind == SideEffectsCardKind.HighTolerance);
        if (highTol is not null)
        {
            var victim = opponents.FirstOrDefault(o => o.Psyche.Any(s => s.IsTreated));
            if (victim is not null)
            {
                var slot = victim.Psyche.First(s => s.IsTreated);
                return PlayCard(state, bot.Id, highTol.Id, victim.Id, slot.Disorder, rng).IsOk;
            }
        }

        // 5) Episode on opponent with untreated disorders & cards in hand
        var episode = bot.Hand.FirstOrDefault(c => c.Kind == SideEffectsCardKind.Episode);
        if (episode is not null)
        {
            var victim = opponents.FirstOrDefault(o => o.UntreatedCount > 0 && o.Hand.Count > 0);
            if (victim is not null)
                return PlayCard(state, bot.Id, episode.Id, victim.Id, null, rng).IsOk;
        }

        // 6) Misdiagnosis (especially to swap away Anorexia!)
        var mis = bot.Hand.FirstOrDefault(c => c.Kind == SideEffectsCardKind.Misdiagnosis);
        if (mis is not null && bot.Psyche.Any(s => !s.IsTreated))
        {
            var myFirst = bot.Psyche.First(s => !s.IsTreated);
            foreach (var opp in opponents)
            {
                var oppSlot = opp.Psyche.FirstOrDefault(s =>
                    !s.IsTreated &&
                    bot.Psyche.All(ms => ms.Disorder != s.Disorder) &&
                    opp.Psyche.All(os => os.Disorder != myFirst.Disorder));
                if (oppSlot is not null)
                    return PlayCard(state, bot.Id, mis.Id, opp.Id, oppSlot.Disorder, rng).IsOk;
            }
        }

        // 7) Cycle a useless card if hand is getting stuck
        if (bot.Hand.Count > 0 && state.PlaysRemaining == MaxPlaysPerTurn)
        {
            var drop = bot.Hand.FirstOrDefault(c => c.Kind == SideEffectsCardKind.Disorder) ?? bot.Hand[0];
            return CycleCard(state, bot.Id, drop.Id, rng).IsOk;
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

    private static int DiscardRandomFromHand(SideEffectsRoomState state, SideEffectsPlayer target, int count, Random rng)
    {
        var dropped = 0;
        for (var i = 0; i < count && target.Hand.Count > 0; i++)
        {
            var idx = rng.Next(target.Hand.Count);
            var card = target.Hand[idx];
            target.Hand.RemoveAt(idx);
            state.DiscardPile.Add(card);
            dropped++;
        }
        return dropped;
    }

    public static string GetDisorderName(DisorderKind d) => d switch
    {
        DisorderKind.Psychosis => "🌀 Sự điên loạn",
        DisorderKind.Anorexia => "🍽️ Chứng biếng ăn",
        DisorderKind.SuicidalThoughts => "🖤 Suy nghĩ tự tử",
        DisorderKind.Tremors => "🫨 Rung giật",
        DisorderKind.Impotence => "🥀 Yếu sinh lý",
        DisorderKind.Gambling => "🎰 Nghiện cờ bạc",
        DisorderKind.Anxiety => "😰 Lo âu",
        DisorderKind.Depression => "🌧️ Trầm cảm",
        DisorderKind.Insomnia => "🌙 Mất ngủ",
        DisorderKind.Paranoia => "👁️ Hoang tưởng",
        DisorderKind.Obsession => "🧩 Ám ảnh",
        _ => d.ToString()
    };

    // Exact 95-card Official Kickstarter Edition Deck:
    // 38 Disorders + 36 Drugs (7 types, NO drug for Anorexia!) + 21 Action Cards = 95 cards
    public static List<SideEffectsCard> BuildOfficialDeck()
    {
        var deck = new List<SideEffectsCard>(95);
        var id = 1;

        void AddDisorder(DisorderKind kind, int copies)
        {
            for (var i = 0; i < copies; i++)
            {
                deck.Add(new SideEffectsCard(
                    $"se-dis-{id++}",
                    SideEffectsCardKind.Disorder,
                    GetDisorderName(kind),
                    kind,
                    [],
                    false,
                    []));
            }
        }

        // === 38 DISORDER CARDS ===
        AddDisorder(DisorderKind.Psychosis, 4);
        AddDisorder(DisorderKind.Anorexia, 4);
        AddDisorder(DisorderKind.SuicidalThoughts, 5);
        AddDisorder(DisorderKind.Tremors, 5);
        AddDisorder(DisorderKind.Impotence, 5);
        AddDisorder(DisorderKind.Gambling, 5);
        AddDisorder(DisorderKind.Anxiety, 5);
        AddDisorder(DisorderKind.Depression, 5);

        void AddDrug(string name, int copies, DisorderKind treats, DisorderKind[] sideEffects)
        {
            for (var i = 0; i < copies; i++)
            {
                deck.Add(new SideEffectsCard(
                    $"se-drg-{id++}",
                    SideEffectsCardKind.Drug,
                    name,
                    null,
                    [treats],
                    false,
                    sideEffects));
            }
        }

        // === 36 DRUG CARDS (NO drug for Anorexia — must use Therapy!) ===
        AddDrug("Thuốc trị Rung giật", 6, DisorderKind.Tremors, [DisorderKind.Anxiety, DisorderKind.Impotence]);
        AddDrug("Thuốc trị Sự điên loạn", 5, DisorderKind.Psychosis, [DisorderKind.Depression, DisorderKind.Tremors]);
        AddDrug("Thuốc trị Suy nghĩ tự tử", 5, DisorderKind.SuicidalThoughts, [DisorderKind.Psychosis, DisorderKind.Anorexia]);
        AddDrug("Thuốc trị Yếu sinh lý", 5, DisorderKind.Impotence, [DisorderKind.Anxiety, DisorderKind.Gambling]);
        AddDrug("Thuốc trị Nghiện cờ bạc", 5, DisorderKind.Gambling, [DisorderKind.Depression, DisorderKind.SuicidalThoughts]);
        AddDrug("Thuốc trị Lo âu", 5, DisorderKind.Anxiety, [DisorderKind.Impotence, DisorderKind.Anorexia]);
        AddDrug("Thuốc trị Trầm cảm", 5, DisorderKind.Depression, [DisorderKind.SuicidalThoughts, DisorderKind.Tremors]);

        // === 21 ACTION CARDS ===
        for (var i = 0; i < 5; i++)
            deck.Add(new SideEffectsCard($"se-thp-{id++}", SideEffectsCardKind.Therapy, "Liệu pháp", null, [], true, []));
        for (var i = 0; i < 10; i++)
            deck.Add(new SideEffectsCard($"se-epi-{id++}", SideEffectsCardKind.Episode, "Cơn bộc phát", null, [], false, []));
        for (var i = 0; i < 3; i++)
            deck.Add(new SideEffectsCard($"se-mis-{id++}", SideEffectsCardKind.Misdiagnosis, "Chẩn đoán sai", null, [], false, []));
        for (var i = 0; i < 3; i++)
            deck.Add(new SideEffectsCard($"se-tol-{id++}", SideEffectsCardKind.HighTolerance, "Kháng thuốc cao", null, [], false, []));

        return deck;
    }

    // 36-card Booster Shot Expansion: 12 Disorders + 18 Drugs (incl. 3 universal Booster Shots) + 6 Action Cards
    public static List<SideEffectsCard> BuildBoosterShotDeck()
    {
        var deck = new List<SideEffectsCard>(36);
        var id = 1001;

        void AddDisorder(DisorderKind kind, int copies)
        {
            for (var i = 0; i < copies; i++)
            {
                deck.Add(new SideEffectsCard(
                    $"se-bs-dis-{id++}",
                    SideEffectsCardKind.Disorder,
                    GetDisorderName(kind),
                    kind,
                    [],
                    false,
                    []));
            }
        }

        AddDisorder(DisorderKind.Insomnia, 4);
        AddDisorder(DisorderKind.Paranoia, 4);
        AddDisorder(DisorderKind.Obsession, 4);

        void AddDrug(string name, int copies, DisorderKind treats, DisorderKind[] sideEffects)
        {
            for (var i = 0; i < copies; i++)
            {
                deck.Add(new SideEffectsCard(
                    $"se-bs-drg-{id++}",
                    SideEffectsCardKind.Drug,
                    name,
                    null,
                    [treats],
                    false,
                    sideEffects));
            }
        }

        AddDrug("Thuốc trị Mất ngủ", 5, DisorderKind.Insomnia, [DisorderKind.Anxiety, DisorderKind.Paranoia]);
        AddDrug("Thuốc trị Hoang tưởng", 5, DisorderKind.Paranoia, [DisorderKind.Psychosis, DisorderKind.Insomnia]);
        AddDrug("Thuốc trị Ám ảnh", 5, DisorderKind.Obsession, [DisorderKind.Gambling, DisorderKind.Insomnia]);

        // 3 Universal Booster Shot drugs (treat ANY disorder, even Anorexia, but expose Insomnia + Paranoia!)
        for (var i = 0; i < 3; i++)
        {
            deck.Add(new SideEffectsCard(
                $"se-bs-uni-{id++}",
                SideEffectsCardKind.Drug,
                "💉 Mũi Tiêm Tăng Cường",
                null,
                [],
                true,
                [DisorderKind.Insomnia, DisorderKind.Paranoia]));
        }

        // 6 Booster Shot Action Cards
        for (var i = 0; i < 3; i++)
            deck.Add(new SideEffectsCard($"se-bs-opn-{id++}", SideEffectsCardKind.SecondOpinion, "🩺 Ý kiến thứ hai", null, [], false, []));
        for (var i = 0; i < 3; i++)
            deck.Add(new SideEffectsCard($"se-bs-ovd-{id++}", SideEffectsCardKind.Overdose, "💉 Quá liều", null, [], false, []));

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

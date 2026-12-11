namespace BoardGame.Engine;

public static class SplendorEngine
{
    public const int MinPlayers = 2;
    public const int MaxPlayers = 4;
    public const int MaxTokensPerPlayer = 10;
    public const int MaxReservedCards = 3;
    public const int WinningPrestigeTarget = 15;

    public static readonly SplendorGem[] BasicGems =
    [
        SplendorGem.White,
        SplendorGem.Blue,
        SplendorGem.Green,
        SplendorGem.Red,
        SplendorGem.Black
    ];

    public static SplendorRoomState CreateRoom(string roomCode, string hostId, string hostName)
    {
        var state = new SplendorRoomState
        {
            RoomCode = roomCode.Trim().ToUpperInvariant(),
            Phase = SplendorPhase.WaitingForPlayers
        };

        state.Players.Add(new SplendorPlayer
        {
            Id = hostId,
            DisplayName = hostName.Trim(),
            SeatIndex = 0,
            IsHost = true,
            IsConnected = true
        });

        AppendLog(state, $"💎 {hostName.Trim()} đã tạo phòng Splendor ({state.RoomCode}).");
        return state;
    }

    public static SplendorActionResult AddPlayer(SplendorRoomState state, string playerId, string displayName)
    {
        if (state.Phase != SplendorPhase.WaitingForPlayers)
            return SplendorActionResult.Fail("Ván đấu đã bắt đầu.");
        if (state.Players.Count >= MaxPlayers)
            return SplendorActionResult.Fail($"Phòng Splendor tối đa {MaxPlayers} người chơi.");
        if (state.Players.Any(p => p.Id == playerId))
            return SplendorActionResult.Ok();

        state.Players.Add(new SplendorPlayer
        {
            Id = playerId,
            DisplayName = displayName.Trim(),
            SeatIndex = state.Players.Count,
            IsHost = false,
            IsConnected = true
        });

        AppendLog(state, $"💎 {displayName.Trim()} đã tham gia phòng.");
        return SplendorActionResult.Ok();
    }

    public static SplendorActionResult AddBot(SplendorRoomState state, string requesterId)
    {
        var requester = state.Players.FirstOrDefault(p => p.Id == requesterId);
        if (requester is null || !requester.IsHost)
            return SplendorActionResult.Fail("Chỉ chủ phòng mới có thể thêm máy.");
        if (state.Phase != SplendorPhase.WaitingForPlayers)
            return SplendorActionResult.Fail("Chỉ có thể thêm máy trong phòng chờ.");
        if (state.Players.Count >= MaxPlayers)
            return SplendorActionResult.Fail($"Phòng đã đủ tối đa {MaxPlayers} người.");

        var botNumber = 1;
        while (state.Players.Any(p => p.DisplayName.Equals($"Bot Thương Nhân {botNumber}", StringComparison.OrdinalIgnoreCase)))
            botNumber++;

        var botId = $"bot-{Guid.NewGuid():N}"[..12];
        var botName = $"Bot Thương Nhân {botNumber}";

        state.Players.Add(new SplendorPlayer
        {
            Id = botId,
            DisplayName = botName,
            SeatIndex = state.Players.Count,
            IsHost = false,
            IsBot = true,
            IsConnected = true
        });

        AppendLog(state, $"🤖 {botName} đã tham gia phòng.");
        return SplendorActionResult.Ok();
    }

    public static SplendorActionResult RemoveBot(SplendorRoomState state, string requesterId, string botId)
    {
        var requester = state.Players.FirstOrDefault(p => p.Id == requesterId);
        if (requester is null || !requester.IsHost)
            return SplendorActionResult.Fail("Chỉ chủ phòng mới có thể xoá máy.");
        if (state.Phase != SplendorPhase.WaitingForPlayers)
            return SplendorActionResult.Fail("Chỉ có thể xoá máy trong phòng chờ.");

        var bot = state.Players.FirstOrDefault(p => p.Id == botId && p.IsBot);
        if (bot is null)
            return SplendorActionResult.Fail("Không tìm thấy máy này.");

        state.Players.Remove(bot);
        for (var i = 0; i < state.Players.Count; i++)
            state.Players[i].SeatIndex = i;

        AppendLog(state, $"🤖 Đã xoá {bot.DisplayName} khỏi phòng.");
        return SplendorActionResult.Ok();
    }

    public static SplendorActionResult StartGame(
        SplendorRoomState state,
        string requesterId,
        Random? rng = null,
        IReadOnlyCollection<string>? enabledExpansions = null)
    {
        var requester = state.Players.FirstOrDefault(p => p.Id == requesterId);
        if (requester is null || !requester.IsHost)
            return SplendorActionResult.Fail("Chỉ chủ phòng mới có thể bắt đầu.");
        if (state.Phase != SplendorPhase.WaitingForPlayers)
            return SplendorActionResult.Fail("Ván đấu đang diễn ra.");
        if (state.Players.Count < MinPlayers || state.Players.Count > MaxPlayers)
            return SplendorActionResult.Fail($"Splendor cần từ {MinPlayers} đến {MaxPlayers} người chơi.");

        if (enabledExpansions is not null)
        {
            state.EnabledExpansions = new HashSet<string>(enabledExpansions, StringComparer.OrdinalIgnoreCase);
        }

        rng ??= Random.Shared;

        // Reset players
        for (var i = 0; i < state.Players.Count; i++)
        {
            var p = state.Players[i];
            p.SeatIndex = i;
            p.Tokens = SplendorPlayer.CreateEmptyTokenMap();
            p.PurchasedCards = [];
            p.ReservedCards = [];
            p.Nobles = [];
            p.ClaimedCity = null;
        }

        // Official token counts: 2p -> 4, 3p -> 5, 4p -> 7; Gold always 5
        var gemsPerColor = state.Players.Count switch
        {
            2 => 4,
            3 => 5,
            _ => 7
        };
        state.Bank = new Dictionary<SplendorGem, int>
        {
            [SplendorGem.White] = gemsPerColor,
            [SplendorGem.Blue] = gemsPerColor,
            [SplendorGem.Green] = gemsPerColor,
            [SplendorGem.Red] = gemsPerColor,
            [SplendorGem.Black] = gemsPerColor,
            [SplendorGem.Gold] = 5
        };

        var allCards = BuildOfficialDeck();
        state.DeckTier1 = allCards.Where(c => c.Tier == 1).ToList();
        state.DeckTier2 = allCards.Where(c => c.Tier == 2).ToList();
        state.DeckTier3 = allCards.Where(c => c.Tier == 3).ToList();
        Shuffle(state.DeckTier1, rng);
        Shuffle(state.DeckTier2, rng);
        Shuffle(state.DeckTier3, rng);

        state.MarketTier1 = [DrawTop(state.DeckTier1), DrawTop(state.DeckTier1), DrawTop(state.DeckTier1), DrawTop(state.DeckTier1)];
        state.MarketTier2 = [DrawTop(state.DeckTier2), DrawTop(state.DeckTier2), DrawTop(state.DeckTier2), DrawTop(state.DeckTier2)];
        state.MarketTier3 = [DrawTop(state.DeckTier3), DrawTop(state.DeckTier3), DrawTop(state.DeckTier3), DrawTop(state.DeckTier3)];

        if (state.CitiesEnabled)
        {
            state.AvailableNobles = [];
            var allCities = BuildOfficialCities();
            Shuffle(allCities, rng);
            state.AvailableCities = allCities.Take(3).ToList();
        }
        else
        {
            state.AvailableCities = [];
            var allNobles = BuildOfficialNobles();
            Shuffle(allNobles, rng);
            state.AvailableNobles = allNobles.Take(state.Players.Count + 1).ToList();
        }

        state.PendingNobleIds = [];
        state.CurrentPlayerIndex = 0;
        state.TurnNumber = 1;
        state.IsFinalRound = false;
        state.WinnerPlayerId = null;
        state.WinSummary = null;
        state.Phase = SplendorPhase.PlayerTurn;

        var modeDesc = state.CitiesEnabled
            ? $"🏛️ Cities of Splendor ({state.AvailableCities.Count} Thành phố)"
            : $"{state.AvailableNobles.Count} Quý tộc";
        AppendLog(state, $"💎 Ván Splendor bắt đầu! ({state.Players.Count} người chơi, {gemsPerColor} viên/màu, {modeDesc}). Lượt của {state.Players[0].DisplayName}.");
        return SplendorActionResult.Ok();
    }

    public static SplendorActionResult RestartGame(SplendorRoomState state, string requesterId, Random? rng = null)
    {
        var requester = state.Players.FirstOrDefault(p => p.Id == requesterId);
        if (requester is null || !requester.IsHost)
            return SplendorActionResult.Fail("Chỉ chủ phòng mới có thể chơi ván mới.");

        state.Phase = SplendorPhase.WaitingForPlayers;
        return StartGame(state, requesterId, rng);
    }

    public static SplendorActionResult TakeDifferentGems(
        SplendorRoomState state,
        string playerId,
        IReadOnlyList<SplendorGem> gems)
    {
        var check = ValidateCurrentTurn(state, playerId, SplendorPhase.PlayerTurn);
        if (!check.IsOk) return check;

        var distinct = gems.Distinct().ToList();
        if (distinct.Count == 0 || distinct.Count > 3)
            return SplendorActionResult.Fail("Chỉ được lấy tối đa 3 viên đá khác màu.");
        if (distinct.Any(g => g == SplendorGem.Gold))
            return SplendorActionResult.Fail("Không thể lấy trực tiếp đồng Vàng (chỉ nhận khi Đặt cọc thẻ).");

        foreach (var g in distinct)
        {
            if (state.Bank[g] <= 0)
                return SplendorActionResult.Fail($"Ngân hàng đã hết đá màu {GetGemName(g)}.");
        }

        // Standard rule: if bank has >= 3 colors available, player should take 3 (allow fewer if bank has < 3 colors available)
        var availableColorCount = BasicGems.Count(g => state.Bank[g] > 0);
        if (distinct.Count < Math.Min(3, availableColorCount))
            return SplendorActionResult.Fail($"Hãy chọn đủ {Math.Min(3, availableColorCount)} màu đá khác nhau.");

        var player = state.Players[state.CurrentPlayerIndex];
        foreach (var g in distinct)
        {
            state.Bank[g]--;
            player.Tokens[g]++;
        }

        AppendLog(state, $"💎 {player.DisplayName} lấy {string.Join(", ", distinct.Select(GetGemName))}.");
        AfterPrimaryAction(state, player);
        return SplendorActionResult.Ok();
    }

    public static SplendorActionResult TakeTwoSameGems(SplendorRoomState state, string playerId, SplendorGem gem)
    {
        var check = ValidateCurrentTurn(state, playerId, SplendorPhase.PlayerTurn);
        if (!check.IsOk) return check;

        if (gem == SplendorGem.Gold)
            return SplendorActionResult.Fail("Không thể lấy 2 đồng Vàng.");
        if (state.Bank[gem] < 4)
            return SplendorActionResult.Fail($"Cần còn ít nhất 4 viên {GetGemName(gem)} trên bàn mới được lấy 2 viên cùng màu.");

        var player = state.Players[state.CurrentPlayerIndex];
        state.Bank[gem] -= 2;
        player.Tokens[gem] += 2;

        AppendLog(state, $"💎 {player.DisplayName} lấy 2 viên {GetGemName(gem)}.");
        AfterPrimaryAction(state, player);
        return SplendorActionResult.Ok();
    }

    public static SplendorActionResult ReserveCard(
        SplendorRoomState state,
        string playerId,
        string? marketCardId,
        int? blindTier)
    {
        var check = ValidateCurrentTurn(state, playerId, SplendorPhase.PlayerTurn);
        if (!check.IsOk) return check;

        var player = state.Players[state.CurrentPlayerIndex];
        if (player.ReservedCards.Count >= MaxReservedCards)
            return SplendorActionResult.Fail($"Bạn chỉ được đặt cọc tối đa {MaxReservedCards} thẻ cùng lúc.");

        SplendorCard? reservedCard = null;
        var isBlind = false;

        if (!string.IsNullOrWhiteSpace(marketCardId))
        {
            reservedCard = TakeFromMarketAndRefill(state, marketCardId);
            if (reservedCard is null)
                return SplendorActionResult.Fail("Không tìm thấy thẻ này trên bàn.");
        }
        else if (blindTier is >= 1 and <= 3)
        {
            var deck = GetDeck(state, blindTier.Value);
            reservedCard = DrawTop(deck);
            if (reservedCard is null)
                return SplendorActionResult.Fail($"Chồng bài Cấp {blindTier.Value} đã hết.");
            isBlind = true;
        }
        else
        {
            return SplendorActionResult.Fail("Vui lòng chọn thẻ trên bàn hoặc chồng bài để đặt cọc.");
        }

        player.ReservedCards.Add(new SplendorReservedEntry { Card = reservedCard, IsBlind = isBlind });

        var gotGold = false;
        if (state.Bank[SplendorGem.Gold] > 0)
        {
            state.Bank[SplendorGem.Gold]--;
            player.Tokens[SplendorGem.Gold]++;
            gotGold = true;
        }

        var goldText = gotGold ? " và nhận 1 🟡 Vàng" : "";
        AppendLog(state, isBlind
            ? $"📌 {player.DisplayName} đặt cọc úp 1 thẻ Cấp {reservedCard.Tier}{goldText}."
            : $"📌 {player.DisplayName} đặt cọc thẻ Cấp {reservedCard.Tier} ({GetGemName(reservedCard.BonusGem)}, {reservedCard.Points}đ){goldText}.");

        AfterPrimaryAction(state, player);
        return SplendorActionResult.Ok();
    }

    public static SplendorActionResult BuyCard(SplendorRoomState state, string playerId, string cardId)
    {
        var check = ValidateCurrentTurn(state, playerId, SplendorPhase.PlayerTurn);
        if (!check.IsOk) return check;

        var player = state.Players[state.CurrentPlayerIndex];

        // Check reserved first, then market
        var reservedEntry = player.ReservedCards.FirstOrDefault(r => r.Card.Id == cardId);
        SplendorCard? card = reservedEntry?.Card ?? FindInMarket(state, cardId);
        if (card is null)
            return SplendorActionResult.Fail("Không tìm thấy thẻ bạn muốn mua.");

        if (!CanAfford(player, card, out var payment))
            return SplendorActionResult.Fail("Bạn chưa đủ đá quý (kể cả Vàng) để mua thẻ này.");

        // Pay tokens back to bank
        foreach (var (gem, count) in payment)
        {
            if (count <= 0) continue;
            player.Tokens[gem] -= count;
            state.Bank[gem] += count;
        }

        if (reservedEntry is not null)
        {
            player.ReservedCards.Remove(reservedEntry);
        }
        else
        {
            TakeFromMarketAndRefill(state, cardId);
        }

        player.PurchasedCards.Add(card);
        AppendLog(state, $"✨ {player.DisplayName} mua thẻ Cấp {card.Tier} (+1 {GetGemName(card.BonusGem)}, +{card.Points}đ). Tổng: {player.PrestigePoints}đ.");

        AfterPrimaryAction(state, player);
        return SplendorActionResult.Ok();
    }

    public static SplendorActionResult DiscardToken(SplendorRoomState state, string playerId, SplendorGem gem)
    {
        var check = ValidateCurrentTurn(state, playerId, SplendorPhase.DiscardExcessTokens);
        if (!check.IsOk) return check;

        var player = state.Players[state.CurrentPlayerIndex];
        if (player.Tokens[gem] <= 0)
            return SplendorActionResult.Fail($"Bạn không có viên {GetGemName(gem)} nào để trả.");

        player.Tokens[gem]--;
        state.Bank[gem]++;
        AppendLog(state, $"↩️ {player.DisplayName} trả lại 1 {GetGemName(gem)} (còn {player.TotalTokens}/10 viên).");

        if (player.TotalTokens <= MaxTokensPerPlayer)
        {
            CheckNoblesAndFinishTurn(state, player);
        }

        return SplendorActionResult.Ok();
    }

    public static SplendorActionResult ChooseNoble(SplendorRoomState state, string playerId, string nobleId)
    {
        var check = ValidateCurrentTurn(state, playerId, SplendorPhase.ChooseNoble);
        if (!check.IsOk) return check;

        if (!state.PendingNobleIds.Contains(nobleId))
            return SplendorActionResult.Fail("Quý tộc này không nằm trong danh sách bạn đủ điều kiện chọn.");

        var noble = state.AvailableNobles.FirstOrDefault(n => n.Id == nobleId);
        if (noble is null)
            return SplendorActionResult.Fail("Không tìm thấy thẻ Quý tộc.");

        var player = state.Players[state.CurrentPlayerIndex];
        state.AvailableNobles.Remove(noble);
        state.PendingNobleIds = [];
        player.Nobles.Add(noble);

        AppendLog(state, $"👑 Quý tộc {noble.Name} (+{noble.Points}đ) đã ghé thăm {player.DisplayName}! Tổng: {player.PrestigePoints}đ.");
        AdvanceTurnOrEndGame(state, player);
        return SplendorActionResult.Ok();
    }

    public static bool CanAfford(
        SplendorPlayer player,
        SplendorCard card,
        out Dictionary<SplendorGem, int> payment)
    {
        payment = SplendorPlayer.CreateEmptyTokenMap();
        var bonuses = player.GetBonuses();
        var goldNeeded = 0;

        foreach (var gem in BasicGems)
        {
            var netCost = Math.Max(0, card.GetCost(gem) - bonuses[gem]);
            var available = player.Tokens[gem];
            if (available >= netCost)
            {
                payment[gem] = netCost;
            }
            else
            {
                payment[gem] = available;
                goldNeeded += netCost - available;
            }
        }

        if (goldNeeded > player.Tokens[SplendorGem.Gold])
            return false;

        payment[SplendorGem.Gold] = goldNeeded;
        return true;
    }

    public static SplendorPlayerViewDto ToPlayerView(SplendorRoomState state, string viewerId)
    {
        var viewer = state.Players.FirstOrDefault(p => p.Id == viewerId);
        var isStarted = state.Phase != SplendorPhase.WaitingForPlayers;
        var currentPlayer = isStarted && state.Players.Count > 0
            ? state.Players[state.CurrentPlayerIndex]
            : null;
        var isMyTurn = currentPlayer is not null && currentPlayer.Id == viewerId;

        var playersDto = state.Players.Select(p =>
        {
            var reservedViews = p.ReservedCards.Select(r =>
            {
                var hideCard = r.IsBlind && p.Id != viewerId && state.Phase != SplendorPhase.GameOver;
                var canAfford = p.Id == viewerId && !hideCard && CanAfford(p, r.Card, out _);
                return new SplendorReservedViewDto(
                    r.Card.Id,
                    r.Card.Tier,
                    hideCard,
                    hideCard ? null : r.Card,
                    canAfford);
            }).ToList();

            return new SplendorPlayerPublicDto(
                p.Id,
                p.DisplayName,
                p.SeatIndex,
                p.IsHost,
                p.IsBot,
                p.IsConnected,
                isStarted && currentPlayer?.Id == p.Id,
                p.PrestigePoints,
                p.PurchasedCards.Count,
                p.TotalTokens,
                new Dictionary<SplendorGem, int>(p.Tokens),
                p.GetBonuses(),
                reservedViews,
                p.Nobles.ToList(),
                p.ClaimedCity);
        }).ToList();

        List<SplendorMarketCardDto> MapMarket(List<SplendorCard?> row) =>
            row.Select(c => new SplendorMarketCardDto(
                c,
                c is not null && viewer is not null && CanAfford(viewer, c, out _)))
               .ToList();

        var pendingNobles = state.Phase == SplendorPhase.ChooseNoble && isMyTurn
            ? state.AvailableNobles.Where(n => state.PendingNobleIds.Contains(n.Id)).ToList()
            : [];

        var excess = state.Phase == SplendorPhase.DiscardExcessTokens && isMyTurn && viewer is not null
            ? Math.Max(0, viewer.TotalTokens - MaxTokensPerPlayer)
            : 0;

        return new SplendorPlayerViewDto(
            state.RoomCode,
            state.Phase,
            viewerId,
            currentPlayer?.Id,
            isMyTurn,
            state.TurnNumber,
            state.IsFinalRound,
            excess,
            new Dictionary<SplendorGem, int>(state.Bank),
            state.DeckTier1.Count,
            state.DeckTier2.Count,
            state.DeckTier3.Count,
            MapMarket(state.MarketTier1),
            MapMarket(state.MarketTier2),
            MapMarket(state.MarketTier3),
            state.CitiesEnabled,
            state.AvailableCities.ToList(),
            state.AvailableNobles.ToList(),
            pendingNobles,
            playersDto,
            state.WinnerPlayerId,
            state.WinSummary,
            state.ActionLog.TakeLast(40).ToList());
    }

    public static bool StepOneBotAction(SplendorRoomState state, Random? rng = null)
    {
        rng ??= Random.Shared;
        if (state.Phase is SplendorPhase.WaitingForPlayers or SplendorPhase.GameOver)
            return false;

        var bot = state.Players[state.CurrentPlayerIndex];
        if (!bot.IsBot) return false;

        if (state.Phase == SplendorPhase.DiscardExcessTokens)
        {
            // Discard the basic gem with the highest count (keep gold)
            var gemToDiscard = BasicGems
                .Where(g => bot.Tokens[g] > 0)
                .OrderByDescending(g => bot.Tokens[g])
                .FirstOrDefault(SplendorGem.Gold);
            if (bot.Tokens[gemToDiscard] <= 0)
                gemToDiscard = SplendorGem.Gold;
            return DiscardToken(state, bot.Id, gemToDiscard).IsOk;
        }

        if (state.Phase == SplendorPhase.ChooseNoble)
        {
            var nobleId = state.PendingNobleIds.FirstOrDefault();
            return nobleId is not null && ChooseNoble(state, bot.Id, nobleId).IsOk;
        }

        // PlayerTurn: 1) Try to buy the highest-point affordable card (prefer reserved & higher tier)
        var affordable = new List<SplendorCard>();
        foreach (var r in bot.ReservedCards)
            if (CanAfford(bot, r.Card, out _)) affordable.Add(r.Card);
        foreach (var c in GetAllMarketCards(state))
            if (CanAfford(bot, c, out _)) affordable.Add(c);

        if (affordable.Count > 0)
        {
            var best = affordable
                .OrderByDescending(c => c.Points)
                .ThenByDescending(c => c.Tier)
                .First();
            return BuyCard(state, bot.Id, best.Id).IsOk;
        }

        // 2) Pick a target card to save up for, and take needed gems
        var bonuses = bot.GetBonuses();
        var targetCards = GetAllMarketCards(state)
            .OrderBy(c => DeficitForCard(bot, bonuses, c))
            .ThenByDescending(c => c.Points)
            .ToList();

        var availableBasics = BasicGems.Where(g => state.Bank[g] > 0).ToList();
        if (availableBasics.Count > 0)
        {
            var wanted = new List<SplendorGem>();
            if (targetCards.Count > 0)
            {
                var target = targetCards[0];
                foreach (var g in BasicGems)
                {
                    var need = Math.Max(0, target.GetCost(g) - bonuses[g] - bot.Tokens[g]);
                    if (need > 0 && state.Bank[g] > 0) wanted.Add(g);
                }
            }

            // If we need >= 2 of one gem and bank has >= 4, take 2 same
            if (wanted.Count == 1 && state.Bank[wanted[0]] >= 4 && bot.TotalTokens <= 8)
            {
                return TakeTwoSameGems(state, bot.Id, wanted[0]).IsOk;
            }

            // Otherwise take up to 3 different gems
            var takeCount = Math.Min(3, availableBasics.Count);
            var chosen = wanted.Take(takeCount).ToList();
            foreach (var g in availableBasics.OrderBy(_ => rng.Next()))
            {
                if (chosen.Count >= takeCount) break;
                if (!chosen.Contains(g)) chosen.Add(g);
            }

            if (chosen.Count > 0)
                return TakeDifferentGems(state, bot.Id, chosen).IsOk;
        }

        // 3) Fallback: reserve a card if allowed
        if (bot.ReservedCards.Count < MaxReservedCards)
        {
            var firstMarket = GetAllMarketCards(state).FirstOrDefault();
            if (firstMarket is not null)
                return ReserveCard(state, bot.Id, firstMarket.Id, null).IsOk;
        }

        return false;
    }

    private static int DeficitForCard(SplendorPlayer p, Dictionary<SplendorGem, int> bonuses, SplendorCard c)
    {
        var sum = 0;
        foreach (var g in BasicGems)
            sum += Math.Max(0, c.GetCost(g) - bonuses[g] - p.Tokens[g]);
        return Math.Max(0, sum - p.Tokens[SplendorGem.Gold]);
    }

    private static void AfterPrimaryAction(SplendorRoomState state, SplendorPlayer player)
    {
        if (player.TotalTokens > MaxTokensPerPlayer)
        {
            state.Phase = SplendorPhase.DiscardExcessTokens;
            return;
        }

        CheckNoblesAndFinishTurn(state, player);
    }

    private static void CheckNoblesAndFinishTurn(SplendorRoomState state, SplendorPlayer player)
    {
        var bonuses = player.GetBonuses();

        // Cities of Splendor mode: Cities replace Nobles & 15-point win condition!
        if (state.CitiesEnabled)
        {
            if (player.ClaimedCity is null)
            {
                var eligibleCities = state.AvailableCities
                    .Where(c => player.PrestigePoints >= c.ReqPoints &&
                                BasicGems.All(g => bonuses[g] >= c.GetReq(g)))
                    .OrderByDescending(c => c.ReqPoints)
                    .ToList();

                if (eligibleCities.Count > 0)
                {
                    var city = eligibleCities[0];
                    state.AvailableCities.Remove(city);
                    player.ClaimedCity = city;
                    if (!state.IsFinalRound)
                    {
                        state.IsFinalRound = true;
                        AppendLog(state, $"🏛️ {player.DisplayName} đã chinh phục Thành phố {city.Name} ({city.ReqPoints}đ)! VÒNG CUỐI CÙNG bắt đầu!");
                    }
                    else
                    {
                        AppendLog(state, $"🏛️ {player.DisplayName} cũng chinh phục được Thành phố {city.Name} ({city.ReqPoints}đ)!");
                    }
                }
            }

            AdvanceTurnOrEndGame(state, player);
            return;
        }

        var eligible = state.AvailableNobles
            .Where(n => BasicGems.All(g => bonuses[g] >= n.GetReq(g)))
            .ToList();

        if (eligible.Count == 1)
        {
            var noble = eligible[0];
            state.AvailableNobles.Remove(noble);
            player.Nobles.Add(noble);
            AppendLog(state, $"👑 Quý tộc {noble.Name} (+{noble.Points}đ) đã ghé thăm {player.DisplayName}! Tổng: {player.PrestigePoints}đ.");
            AdvanceTurnOrEndGame(state, player);
        }
        else if (eligible.Count > 1)
        {
            state.PendingNobleIds = eligible.Select(n => n.Id).ToList();
            state.Phase = SplendorPhase.ChooseNoble;
            AppendLog(state, $"👑 {player.DisplayName} đủ điều kiện nhận {eligible.Count} Quý tộc — hãy chọn 1!");
        }
        else
        {
            AdvanceTurnOrEndGame(state, player);
        }
    }

    private static void AdvanceTurnOrEndGame(SplendorRoomState state, SplendorPlayer currentPlayer)
    {
        if (!state.CitiesEnabled && currentPlayer.PrestigePoints >= WinningPrestigeTarget && !state.IsFinalRound)
        {
            state.IsFinalRound = true;
            AppendLog(state, $"🔥 {currentPlayer.DisplayName} đã chạm {currentPlayer.PrestigePoints} điểm! VÒNG CUỐI CÙNG bắt đầu!");
        }

        var nextIndex = (state.CurrentPlayerIndex + 1) % state.Players.Count;

        // Final round ends when turn wraps back to seat 0 (everyone had equal turns)
        if (state.IsFinalRound && nextIndex == 0)
        {
            var contenders = state.CitiesEnabled
                ? state.Players.Where(p => p.ClaimedCity is not null).ToList()
                : state.Players;
            if (contenders.Count == 0) contenders = state.Players;

            var winner = contenders
                .OrderByDescending(p => p.PrestigePoints)
                .ThenBy(p => p.PurchasedCards.Count)
                .First();

            state.Phase = SplendorPhase.GameOver;
            state.WinnerPlayerId = winner.Id;
            state.WinSummary = state.CitiesEnabled && winner.ClaimedCity is not null
                ? $"🏛️ {winner.DisplayName} chiến thắng bằng Thành phố {winner.ClaimedCity.Name} với {winner.PrestigePoints} điểm Uy tín ({winner.PurchasedCards.Count} thẻ)!"
                : $"🏆 {winner.DisplayName} chiến thắng với {winner.PrestigePoints} điểm Uy tín ({winner.PurchasedCards.Count} thẻ phát triển)!";
            AppendLog(state, state.WinSummary);
            return;
        }

        state.CurrentPlayerIndex = nextIndex;
        if (nextIndex == 0) state.TurnNumber++;
        state.Phase = SplendorPhase.PlayerTurn;
    }

    private static SplendorActionResult ValidateCurrentTurn(
        SplendorRoomState state,
        string playerId,
        SplendorPhase expectedPhase)
    {
        if (state.Phase != expectedPhase)
            return SplendorActionResult.Fail("Hành động không hợp lệ ở giai đoạn hiện tại.");
        var current = state.Players[state.CurrentPlayerIndex];
        if (current.Id != playerId)
            return SplendorActionResult.Fail($"Chưa tới lượt bạn (đang là lượt của {current.DisplayName}).");
        return SplendorActionResult.Ok();
    }

    private static IEnumerable<SplendorCard> GetAllMarketCards(SplendorRoomState state) =>
        state.MarketTier3.Concat(state.MarketTier2).Concat(state.MarketTier1)
            .Where(c => c is not null)!;

    private static SplendorCard? FindInMarket(SplendorRoomState state, string cardId) =>
        GetAllMarketCards(state).FirstOrDefault(c => c.Id == cardId);

    private static SplendorCard? TakeFromMarketAndRefill(SplendorRoomState state, string cardId)
    {
        (List<SplendorCard?> Market, List<SplendorCard> Deck)[] rows =
        [
            (state.MarketTier1, state.DeckTier1),
            (state.MarketTier2, state.DeckTier2),
            (state.MarketTier3, state.DeckTier3)
        ];

        foreach (var (market, deck) in rows)
        {
            for (var i = 0; i < market.Count; i++)
            {
                if (market[i]?.Id == cardId)
                {
                    var card = market[i]!;
                    market[i] = DrawTop(deck);
                    return card;
                }
            }
        }
        return null;
    }

    private static List<SplendorCard> GetDeck(SplendorRoomState state, int tier) => tier switch
    {
        1 => state.DeckTier1,
        2 => state.DeckTier2,
        3 => state.DeckTier3,
        _ => state.DeckTier1
    };

    private static SplendorCard? DrawTop(List<SplendorCard> deck)
    {
        if (deck.Count == 0) return null;
        var last = deck[^1];
        deck.RemoveAt(deck.Count - 1);
        return last;
    }

    public static string GetGemName(SplendorGem gem) => gem switch
    {
        SplendorGem.White => "⚪ Kim cương",
        SplendorGem.Blue => "🔵 Sapphire",
        SplendorGem.Green => "🟢 Ngọc lục bảo",
        SplendorGem.Red => "🔴 Hồng ngọc",
        SplendorGem.Black => "⚫ Mã não",
        SplendorGem.Gold => "🟡 Vàng",
        _ => gem.ToString()
    };

    private static void Shuffle<T>(IList<T> list, Random rng)
    {
        for (var i = list.Count - 1; i > 0; i--)
        {
            var j = rng.Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    private static void AppendLog(SplendorRoomState state, string msg)
    {
        state.ActionLog.Add(msg);
        if (state.ActionLog.Count > 120)
            state.ActionLog.RemoveRange(0, state.ActionLog.Count - 120);
    }

    // Complete 90 official Splendor Development Cards (40 Tier 1, 30 Tier 2, 20 Tier 3)
    public static List<SplendorCard> BuildOfficialDeck()
    {
        var cards = new List<SplendorCard>(90);
        var id = 1;
        void Add(int tier, SplendorGem bonus, int pts, int w, int u, int g, int r, int k) =>
            cards.Add(new SplendorCard($"sp-{tier}-{id++}", tier, bonus, pts, w, u, g, r, k));

        // === TIER 1 (40 cards: 8 per color) ===
        // White (8)
        Add(1, SplendorGem.White, 0, 0, 3, 0, 0, 0);
        Add(1, SplendorGem.White, 0, 0, 0, 0, 2, 1);
        Add(1, SplendorGem.White, 0, 0, 1, 1, 1, 1);
        Add(1, SplendorGem.White, 0, 0, 2, 0, 0, 2);
        Add(1, SplendorGem.White, 0, 0, 1, 2, 1, 1);
        Add(1, SplendorGem.White, 0, 0, 2, 2, 0, 1);
        Add(1, SplendorGem.White, 0, 3, 1, 0, 0, 1);
        Add(1, SplendorGem.White, 1, 0, 0, 4, 0, 0);
        // Blue (8)
        Add(1, SplendorGem.Blue, 0, 0, 0, 0, 0, 3);
        Add(1, SplendorGem.Blue, 0, 1, 0, 0, 0, 2);
        Add(1, SplendorGem.Blue, 0, 1, 0, 1, 1, 1);
        Add(1, SplendorGem.Blue, 0, 0, 0, 2, 0, 2);
        Add(1, SplendorGem.Blue, 0, 1, 0, 1, 2, 1);
        Add(1, SplendorGem.Blue, 0, 1, 0, 2, 2, 0);
        Add(1, SplendorGem.Blue, 0, 0, 1, 3, 1, 0);
        Add(1, SplendorGem.Blue, 1, 0, 0, 0, 4, 0);
        // Green (8)
        Add(1, SplendorGem.Green, 0, 0, 0, 0, 3, 0);
        Add(1, SplendorGem.Green, 0, 2, 1, 0, 0, 0);
        Add(1, SplendorGem.Green, 0, 1, 1, 0, 1, 1);
        Add(1, SplendorGem.Green, 0, 0, 2, 0, 2, 0);
        Add(1, SplendorGem.Green, 0, 1, 1, 0, 1, 2);
        Add(1, SplendorGem.Green, 0, 0, 1, 0, 2, 2);
        Add(1, SplendorGem.Green, 0, 1, 3, 1, 0, 0);
        Add(1, SplendorGem.Green, 1, 0, 0, 0, 0, 4);
        // Red (8)
        Add(1, SplendorGem.Red, 0, 3, 0, 0, 0, 0);
        Add(1, SplendorGem.Red, 0, 0, 2, 1, 0, 0);
        Add(1, SplendorGem.Red, 0, 1, 1, 1, 0, 1);
        Add(1, SplendorGem.Red, 0, 2, 0, 0, 2, 0);
        Add(1, SplendorGem.Red, 0, 2, 1, 1, 0, 1);
        Add(1, SplendorGem.Red, 0, 2, 0, 1, 0, 2);
        Add(1, SplendorGem.Red, 0, 1, 0, 0, 1, 3);
        Add(1, SplendorGem.Red, 1, 4, 0, 0, 0, 0);
        // Black (8)
        Add(1, SplendorGem.Black, 0, 0, 0, 3, 0, 0);
        Add(1, SplendorGem.Black, 0, 0, 0, 2, 1, 0);
        Add(1, SplendorGem.Black, 0, 1, 1, 1, 1, 0);
        Add(1, SplendorGem.Black, 0, 2, 0, 2, 0, 0);
        Add(1, SplendorGem.Black, 0, 1, 2, 1, 1, 0);
        Add(1, SplendorGem.Black, 0, 2, 2, 0, 1, 0);
        Add(1, SplendorGem.Black, 0, 0, 0, 1, 3, 1);
        Add(1, SplendorGem.Black, 1, 0, 4, 0, 0, 0);

        // === TIER 2 (30 cards: 6 per color) ===
        // White (6)
        Add(2, SplendorGem.White, 1, 0, 0, 3, 2, 2);
        Add(2, SplendorGem.White, 1, 2, 3, 0, 3, 0);
        Add(2, SplendorGem.White, 2, 0, 0, 1, 4, 2);
        Add(2, SplendorGem.White, 2, 0, 0, 0, 5, 3);
        Add(2, SplendorGem.White, 2, 0, 0, 0, 5, 0);
        Add(2, SplendorGem.White, 3, 6, 0, 0, 0, 0);
        // Blue (6)
        Add(2, SplendorGem.Blue, 1, 0, 2, 2, 3, 0);
        Add(2, SplendorGem.Blue, 1, 0, 2, 3, 0, 3);
        Add(2, SplendorGem.Blue, 2, 5, 3, 0, 0, 0);
        Add(2, SplendorGem.Blue, 2, 2, 0, 0, 1, 4);
        Add(2, SplendorGem.Blue, 2, 0, 5, 0, 0, 0);
        Add(2, SplendorGem.Blue, 3, 0, 6, 0, 0, 0);
        // Green (6)
        Add(2, SplendorGem.Green, 1, 3, 0, 2, 3, 0);
        Add(2, SplendorGem.Green, 1, 2, 3, 0, 0, 2);
        Add(2, SplendorGem.Green, 2, 4, 2, 0, 0, 1);
        Add(2, SplendorGem.Green, 2, 0, 5, 3, 0, 0);
        Add(2, SplendorGem.Green, 2, 0, 0, 5, 0, 0);
        Add(2, SplendorGem.Green, 3, 0, 0, 6, 0, 0);
        // Red (6)
        Add(2, SplendorGem.Red, 1, 2, 0, 0, 2, 3);
        Add(2, SplendorGem.Red, 1, 0, 3, 0, 2, 3);
        Add(2, SplendorGem.Red, 2, 1, 4, 2, 0, 0);
        Add(2, SplendorGem.Red, 2, 3, 0, 0, 0, 5);
        Add(2, SplendorGem.Red, 2, 0, 0, 0, 0, 5);
        Add(2, SplendorGem.Red, 3, 0, 0, 0, 6, 0);
        // Black (6)
        Add(2, SplendorGem.Black, 1, 3, 2, 2, 0, 0);
        Add(2, SplendorGem.Black, 1, 3, 0, 3, 0, 2);
        Add(2, SplendorGem.Black, 2, 0, 1, 4, 2, 0);
        Add(2, SplendorGem.Black, 2, 0, 0, 5, 3, 0);
        Add(2, SplendorGem.Black, 2, 5, 0, 0, 0, 0);
        Add(2, SplendorGem.Black, 3, 0, 0, 0, 0, 6);

        // === TIER 3 (20 cards: 4 per color) ===
        // White (4)
        Add(3, SplendorGem.White, 3, 0, 3, 3, 5, 3);
        Add(3, SplendorGem.White, 4, 0, 0, 0, 0, 7);
        Add(3, SplendorGem.White, 4, 3, 0, 0, 3, 6);
        Add(3, SplendorGem.White, 5, 3, 0, 0, 0, 7);
        // Blue (4)
        Add(3, SplendorGem.Blue, 3, 3, 0, 3, 3, 5);
        Add(3, SplendorGem.Blue, 4, 7, 0, 0, 0, 0);
        Add(3, SplendorGem.Blue, 4, 6, 3, 0, 0, 3);
        Add(3, SplendorGem.Blue, 5, 7, 3, 0, 0, 0);
        // Green (4)
        Add(3, SplendorGem.Green, 3, 5, 3, 0, 3, 3);
        Add(3, SplendorGem.Green, 4, 0, 7, 0, 0, 0);
        Add(3, SplendorGem.Green, 4, 3, 6, 3, 0, 0);
        Add(3, SplendorGem.Green, 5, 0, 7, 3, 0, 0);
        // Red (4)
        Add(3, SplendorGem.Red, 3, 3, 5, 3, 0, 3);
        Add(3, SplendorGem.Red, 4, 0, 0, 7, 0, 0);
        Add(3, SplendorGem.Red, 4, 0, 3, 6, 3, 0);
        Add(3, SplendorGem.Red, 5, 0, 0, 7, 3, 0);
        // Black (4)
        Add(3, SplendorGem.Black, 3, 3, 3, 5, 3, 0);
        Add(3, SplendorGem.Black, 4, 0, 0, 0, 7, 0);
        Add(3, SplendorGem.Black, 4, 0, 0, 3, 6, 3);
        Add(3, SplendorGem.Black, 5, 0, 0, 0, 7, 3);

        return cards;
    }

    // Complete 10 official Splendor Nobles (each worth 3 Prestige Points)
    public static List<SplendorNoble> BuildOfficialNobles() =>
    [
        new("nb-1", "Nữ hoàng Isabella", 3, 4, 0, 0, 0, 4),
        new("nb-2", "Công tước Charles", 3, 4, 4, 0, 0, 0),
        new("nb-3", "Vua Francis I", 3, 0, 4, 4, 0, 0),
        new("nb-4", "Hoàng hậu Catherine", 3, 0, 0, 4, 4, 0),
        new("nb-5", "Bá tước Suleiman", 3, 0, 0, 0, 4, 4),
        new("nb-6", "Công nương Anne", 3, 3, 3, 3, 0, 0),
        new("nb-7", "Hầu tước Henry", 3, 0, 3, 3, 3, 0),
        new("nb-8", "Vương phi Mary", 3, 0, 0, 3, 3, 3),
        new("nb-9", "Lãnh chúa Niccolò", 3, 3, 0, 0, 3, 3),
        new("nb-10", "Đức vua Elisabeth", 3, 3, 3, 0, 0, 3),
    ];

    // 10 Official Cities of Splendor tiles (each requires Prestige Points + specific gem bonuses)
    public static List<SplendorCity> BuildOfficialCities() =>
    [
        new("ct-1", "Venice", 13, 3, 4, 0, 0, 0),
        new("ct-2", "Florence", 14, 0, 0, 4, 3, 0),
        new("ct-3", "Milan", 14, 3, 0, 0, 0, 4),
        new("ct-4", "Genoa", 13, 0, 3, 0, 4, 0),
        new("ct-5", "Antwerp", 13, 4, 0, 0, 0, 3),
        new("ct-6", "Bruges", 12, 2, 2, 2, 2, 2),
        new("ct-7", "Seville", 15, 0, 0, 3, 3, 3),
        new("ct-8", "Lisbon", 15, 3, 3, 3, 0, 0),
        new("ct-9", "Augsburg", 16, 3, 0, 0, 3, 2),
        new("ct-10", "Lyon", 17, 0, 3, 0, 0, 3),
    ];
}

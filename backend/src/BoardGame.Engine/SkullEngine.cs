namespace BoardGame.Engine;

public static class SkullEngine
{
    public const int MinPlayers = 3;
    public const int MaxPlayers = 6;
    public const int PointsToWin = 2;

    public static SkullRoomState CreateRoom(string roomCode, string hostId, string hostName)
    {
        var state = new SkullRoomState
        {
            RoomCode = roomCode.Trim().ToUpperInvariant(),
            Phase = SkullPhase.WaitingForPlayers
        };

        state.Players.Add(new SkullPlayer
        {
            Id = hostId,
            DisplayName = hostName.Trim(),
            SeatIndex = 0,
            IsHost = true,
            IsConnected = true
        });

        AppendLog(state, $"💀 {hostName.Trim()} đã tạo phòng Skull ({state.RoomCode}).");
        return state;
    }

    public static SkullActionResult AddPlayer(SkullRoomState state, string playerId, string displayName)
    {
        if (state.Phase != SkullPhase.WaitingForPlayers)
            return SkullActionResult.Fail("Ván đấu đã bắt đầu.");
        if (state.Players.Count >= MaxPlayers)
            return SkullActionResult.Fail($"Phòng Skull tối đa {MaxPlayers} người chơi.");
        if (state.Players.Any(p => p.Id == playerId))
            return SkullActionResult.Ok();

        state.Players.Add(new SkullPlayer
        {
            Id = playerId,
            DisplayName = displayName.Trim(),
            SeatIndex = state.Players.Count,
            IsHost = false,
            IsConnected = true
        });

        AppendLog(state, $"🌸 {displayName.Trim()} đã tham gia phòng.");
        return SkullActionResult.Ok();
    }

    public static SkullActionResult AddBot(SkullRoomState state, string requesterId)
    {
        var requester = state.Players.FirstOrDefault(p => p.Id == requesterId);
        if (requester is null || !requester.IsHost)
            return SkullActionResult.Fail("Chỉ chủ phòng mới có thể thêm máy.");
        if (state.Phase != SkullPhase.WaitingForPlayers)
            return SkullActionResult.Fail("Chỉ có thể thêm máy trong phòng chờ.");
        if (state.Players.Count >= MaxPlayers)
            return SkullActionResult.Fail($"Phòng đã đủ tối đa {MaxPlayers} người.");

        var botNumber = 1;
        while (state.Players.Any(p => p.DisplayName.Equals($"Bot Liều Lĩnh {botNumber}", StringComparison.OrdinalIgnoreCase)))
            botNumber++;

        var botId = $"bot-{Guid.NewGuid():N}"[..12];
        var botName = $"Bot Liều Lĩnh {botNumber}";

        state.Players.Add(new SkullPlayer
        {
            Id = botId,
            DisplayName = botName,
            SeatIndex = state.Players.Count,
            IsHost = false,
            IsBot = true,
            IsConnected = true
        });

        AppendLog(state, $"🤖 {botName} đã tham gia phòng.");
        return SkullActionResult.Ok();
    }

    public static SkullActionResult RemoveBot(SkullRoomState state, string requesterId, string botId)
    {
        var requester = state.Players.FirstOrDefault(p => p.Id == requesterId);
        if (requester is null || !requester.IsHost)
            return SkullActionResult.Fail("Chỉ chủ phòng mới có thể xoá máy.");
        if (state.Phase != SkullPhase.WaitingForPlayers)
            return SkullActionResult.Fail("Chỉ có thể xoá máy trong phòng chờ.");

        var bot = state.Players.FirstOrDefault(p => p.Id == botId && p.IsBot);
        if (bot is null)
            return SkullActionResult.Fail("Không tìm thấy máy này.");

        state.Players.Remove(bot);
        for (var i = 0; i < state.Players.Count; i++)
            state.Players[i].SeatIndex = i;

        AppendLog(state, $"🤖 Đã xoá {bot.DisplayName} khỏi phòng.");
        return SkullActionResult.Ok();
    }

    public static SkullActionResult StartGame(SkullRoomState state, string requesterId, Random? rng = null)
    {
        var requester = state.Players.FirstOrDefault(p => p.Id == requesterId);
        if (requester is null || !requester.IsHost)
            return SkullActionResult.Fail("Chỉ chủ phòng mới có thể bắt đầu.");
        if (state.Phase != SkullPhase.WaitingForPlayers)
            return SkullActionResult.Fail("Ván đấu đang diễn ra.");
        if (state.Players.Count < MinPlayers || state.Players.Count > MaxPlayers)
            return SkullActionResult.Fail($"Skull cần từ {MinPlayers} đến {MaxPlayers} người chơi.");

        rng ??= Random.Shared;

        for (var i = 0; i < state.Players.Count; i++)
        {
            var p = state.Players[i];
            p.SeatIndex = i;
            p.Points = 0;
            p.TotalDiscs = [SkullDiscType.Flower, SkullDiscType.Flower, SkullDiscType.Flower, SkullDiscType.Skull];
            p.HandDiscs = [.. p.TotalDiscs];
            p.Stack = [];
            p.HasPassedBid = false;
        }

        state.RoundNumber = 1;
        state.CurrentPlayerIndex = rng.Next(state.Players.Count);
        state.CurrentBid = 0;
        state.HighestBidderId = null;
        state.RevealedFlowersCount = 0;
        state.NextRoundStarterId = null;
        state.LastRoundSummary = null;
        state.LastChallengeSucceeded = null;
        state.WinnerPlayerId = null;
        state.WinSummary = null;
        state.Phase = SkullPhase.InitialPlacement;

        AppendLog(state, $"💀 Ván Skull bắt đầu! Mỗi người có 3 🌸 Hoa & 1 💀 Đầu lâu. Tất cả hãy bí mật đặt lá đầu tiên!");
        return SkullActionResult.Ok();
    }

    public static SkullActionResult RestartGame(SkullRoomState state, string requesterId, Random? rng = null)
    {
        var requester = state.Players.FirstOrDefault(p => p.Id == requesterId);
        if (requester is null || !requester.IsHost)
            return SkullActionResult.Fail("Chỉ chủ phòng mới có thể chơi ván mới.");

        state.Phase = SkullPhase.WaitingForPlayers;
        return StartGame(state, requesterId, rng);
    }

    public static SkullActionResult PlaceDisc(SkullRoomState state, string playerId, SkullDiscType discType)
    {
        var player = state.Players.FirstOrDefault(p => p.Id == playerId);
        if (player is null || player.IsEliminated)
            return SkullActionResult.Fail("Người chơi không hợp lệ hoặc đã bị loại.");

        if (state.Phase == SkullPhase.InitialPlacement)
        {
            if (player.Stack.Count >= 1)
                return SkullActionResult.Fail("Bạn đã đặt lá mở màn rồi.");
            if (!player.HandDiscs.Remove(discType))
                return SkullActionResult.Fail("Bạn không có loại thẻ này trên tay.");

            player.Stack.Add(new SkullPlacedDisc { Type = discType, IsRevealed = false });

            // When all alive players have placed 1 disc -> move to PlacingOrBidding
            if (state.Players.Where(p => !p.IsEliminated).All(p => p.Stack.Count >= 1))
            {
                state.Phase = SkullPhase.PlacingOrBidding;
                var starter = state.Players[state.CurrentPlayerIndex];
                AppendLog(state, $"🎯 Mọi người đã đặt lá đầu tiên! Lượt của {starter.DisplayName}: Đặt thêm thẻ hoặc Cược!");
            }
            return SkullActionResult.Ok();
        }

        if (state.Phase == SkullPhase.PlacingOrBidding)
        {
            var current = state.Players[state.CurrentPlayerIndex];
            if (current.Id != playerId)
                return SkullActionResult.Fail($"Chưa tới lượt bạn (đang là lượt của {current.DisplayName}).");
            if (!player.HandDiscs.Remove(discType))
                return SkullActionResult.Fail("Bạn không còn loại thẻ này trên tay.");

            player.Stack.Add(new SkullPlacedDisc { Type = discType, IsRevealed = false });
            AppendLog(state, $"🃏 {player.DisplayName} úp thêm 1 thẻ (chồng {player.Stack.Count} thẻ).");

            state.CurrentPlayerIndex = NextAliveIndex(state, state.CurrentPlayerIndex);
            return SkullActionResult.Ok();
        }

        return SkullActionResult.Fail("Hiện không thể đặt thẻ.");
    }

    public static SkullActionResult PlaceBid(SkullRoomState state, string playerId, int bidAmount)
    {
        if (state.Phase is not (SkullPhase.PlacingOrBidding or SkullPhase.Bidding))
            return SkullActionResult.Fail("Hiện không ở giai đoạn cược.");

        var current = state.Players[state.CurrentPlayerIndex];
        if (current.Id != playerId)
            return SkullActionResult.Fail($"Chưa tới lượt bạn (đang là lượt của {current.DisplayName}).");

        var maxBid = state.TotalDiscsOnTable;
        var minBid = state.Phase == SkullPhase.PlacingOrBidding ? 1 : state.CurrentBid + 1;

        if (bidAmount < minBid || bidAmount > maxBid)
            return SkullActionResult.Fail($"Mức cược phải từ {minBid} đến {maxBid}.");

        state.CurrentBid = bidAmount;
        state.HighestBidderId = playerId;
        state.Phase = SkullPhase.Bidding;

        AppendLog(state, $"🔥 {current.DisplayName} cược lật {bidAmount} bông Hoa!");

        // If bid reaches max discs on table -> immediately enter Revealing!
        if (bidAmount >= maxBid)
        {
            BeginRevealingPhase(state, current);
            return SkullActionResult.Ok();
        }

        // Advance to next alive player who hasn't passed
        var nextIdx = NextActiveBidderIndex(state, state.CurrentPlayerIndex);
        if (nextIdx == state.CurrentPlayerIndex)
        {
            BeginRevealingPhase(state, current);
        }
        else
        {
            state.CurrentPlayerIndex = nextIdx;
        }

        return SkullActionResult.Ok();
    }

    public static SkullActionResult PassBid(SkullRoomState state, string playerId)
    {
        if (state.Phase != SkullPhase.Bidding)
            return SkullActionResult.Fail("Chỉ được bỏ cược khi đang đấu giá.");

        var current = state.Players[state.CurrentPlayerIndex];
        if (current.Id != playerId)
            return SkullActionResult.Fail($"Chưa tới lượt bạn (đang là lượt của {current.DisplayName}).");
        if (state.HighestBidderId == playerId)
            return SkullActionResult.Fail("Bạn đang giữ mức cược cao nhất, không thể bỏ cược.");

        current.HasPassedBid = true;
        AppendLog(state, $"✋ {current.DisplayName} bỏ cược.");

        var activeBidders = state.Players.Where(p => !p.IsEliminated && !p.HasPassedBid).ToList();
        if (activeBidders.Count <= 1)
        {
            var challenger = state.Players.First(p => p.Id == state.HighestBidderId);
            BeginRevealingPhase(state, challenger);
        }
        else
        {
            state.CurrentPlayerIndex = NextActiveBidderIndex(state, state.CurrentPlayerIndex);
        }

        return SkullActionResult.Ok();
    }

    public static SkullActionResult RevealTopDisc(
        SkullRoomState state,
        string challengerId,
        string targetPlayerId,
        Random? rng = null)
    {
        if (state.Phase != SkullPhase.Revealing)
            return SkullActionResult.Fail("Hiện không ở giai đoạn lật thẻ.");

        var challenger = state.Players[state.CurrentPlayerIndex];
        if (challenger.Id != challengerId)
            return SkullActionResult.Fail($"Chỉ {challenger.DisplayName} mới được lật thẻ.");

        var target = state.Players.FirstOrDefault(p => p.Id == targetPlayerId);
        if (target is null)
            return SkullActionResult.Fail("Người chơi không hợp lệ.");

        // Official Skull rule: Challenger MUST flip all of their own unrevealed discs first!
        var challengerHasUnrevealed = challenger.Stack.Any(d => !d.IsRevealed);
        if (challengerHasUnrevealed && target.Id != challenger.Id)
            return SkullActionResult.Fail("Luật Skull: Bạn bắt buộc phải lật hết chồng thẻ của CHÍNH MÌNH trước!");

        // Find top unrevealed disc on target's stack
        var topDisc = target.Stack.LastOrDefault(d => !d.IsRevealed);
        if (topDisc is null)
            return SkullActionResult.Fail($"Chồng thẻ của {target.DisplayName} đã lật hết rồi.");

        topDisc.IsRevealed = true;

        if (topDisc.Type == SkullDiscType.Flower)
        {
            state.RevealedFlowersCount++;
            AppendLog(state, $"🌸 {challenger.DisplayName} lật thẻ của {target.DisplayName}: HOA HỒNG! ({state.RevealedFlowersCount}/{state.CurrentBid})");

            if (state.RevealedFlowersCount >= state.CurrentBid)
            {
                challenger.Points++;
                state.LastChallengeSucceeded = true;
                state.LastRoundSummary = $"🏆 {challenger.DisplayName} lật đủ {state.CurrentBid} Hoa Hồng và ghi +1 điểm ({challenger.Points}/{PointsToWin} điểm)!";
                AppendLog(state, state.LastRoundSummary);

                if (challenger.Points >= PointsToWin)
                {
                    state.Phase = SkullPhase.GameOver;
                    state.WinnerPlayerId = challenger.Id;
                    state.WinSummary = $"🏆 {challenger.DisplayName} đạt {PointsToWin} điểm và chiến thắng ván Skull!";
                    AppendLog(state, state.WinSummary);
                }
                else
                {
                    state.NextRoundStarterId = challenger.Id;
                    state.Phase = SkullPhase.RoundResult;
                }
            }

            return SkullActionResult.Ok();
        }

        // Hit a SKULL!
        rng ??= Random.Shared;
        state.LastChallengeSucceeded = false;
        var hitOwnSkull = target.Id == challenger.Id;
        AppendLog(state, hitOwnSkull
            ? $"💀 ỐI! {challenger.DisplayName} tự lật trúng ĐẦU LÂU của chính mình!"
            : $"💀 BÙM! {challenger.DisplayName} lật trúng ĐẦU LÂU của {target.DisplayName}!");

        // Determine next round starter (owner of skull if alive & different, else next alive)
        state.NextRoundStarterId = target.Id;

        if (hitOwnSkull)
        {
            var hasFlower = challenger.TotalDiscs.Contains(SkullDiscType.Flower);
            var hasSkull = challenger.TotalDiscs.Contains(SkullDiscType.Skull);
            if (hasFlower && hasSkull)
            {
                // Official rule: hitting own skull lets you choose which disc to sacrifice
                state.Phase = SkullPhase.ChooseDiscToLose;
                AppendLog(state, $"⚖️ Tự trúng Đầu lâu của mình: {challenger.DisplayName} được chọn bỏ 1 thẻ Hoa hoặc Đầu lâu.");
                return SkullActionResult.Ok();
            }

            // Only one type left -> remove automatically
            RemoveDiscFromChallenger(state, challenger, challenger.TotalDiscs[0], target.DisplayName, hitOwnSkull: true);
            return SkullActionResult.Ok();
        }

        // Hit opponent's skull -> randomly discard 1 of challenger's discs (blind)
        var lostIdx = rng.Next(challenger.TotalDiscs.Count);
        var lostType = challenger.TotalDiscs[lostIdx];
        RemoveDiscFromChallenger(state, challenger, lostType, target.DisplayName, hitOwnSkull: false);
        return SkullActionResult.Ok();
    }

    public static SkullActionResult ChooseDiscToLose(SkullRoomState state, string playerId, SkullDiscType discType)
    {
        if (state.Phase != SkullPhase.ChooseDiscToLose)
            return SkullActionResult.Fail("Hiện không ở bước chọn bỏ thẻ.");

        var challenger = state.Players[state.CurrentPlayerIndex];
        if (challenger.Id != playerId)
            return SkullActionResult.Fail("Không phải lượt chọn bỏ thẻ của bạn.");
        if (!challenger.TotalDiscs.Contains(discType))
            return SkullActionResult.Fail("Bạn không có loại thẻ này để bỏ.");

        RemoveDiscFromChallenger(state, challenger, discType, challenger.DisplayName, hitOwnSkull: true);
        return SkullActionResult.Ok();
    }

    public static SkullActionResult StartNextRound(SkullRoomState state, string requesterId)
    {
        if (state.Phase != SkullPhase.RoundResult)
            return SkullActionResult.Fail("Chưa kết thúc vòng hiện tại.");
        if (state.Players.All(p => p.Id != requesterId))
            return SkullActionResult.Fail("Người chơi không hợp lệ.");

        state.RoundNumber++;
        state.CurrentBid = 0;
        state.HighestBidderId = null;
        state.RevealedFlowersCount = 0;
        state.LastRoundSummary = null;
        state.LastChallengeSucceeded = null;

        foreach (var p in state.Players)
        {
            p.Stack = [];
            p.HasPassedBid = false;
            p.HandDiscs = [.. p.TotalDiscs];
        }

        // Choose starter
        var starterIdx = state.Players.FindIndex(p => p.Id == state.NextRoundStarterId && !p.IsEliminated);
        if (starterIdx < 0)
        {
            starterIdx = NextAliveIndex(state, state.CurrentPlayerIndex);
        }
        state.CurrentPlayerIndex = starterIdx;
        state.Phase = SkullPhase.InitialPlacement;

        AppendLog(state, $"🔄 Vòng {state.RoundNumber} bắt đầu! Tất cả người còn sống hãy đặt lá mở màn.");
        return SkullActionResult.Ok();
    }

    public static SkullPlayerViewDto ToPlayerView(SkullRoomState state, string viewerId)
    {
        var viewer = state.Players.FirstOrDefault(p => p.Id == viewerId);
        var isStarted = state.Phase != SkullPhase.WaitingForPlayers;
        var current = isStarted && state.Players.Count > 0
            ? state.Players[state.CurrentPlayerIndex]
            : null;
        var isMyTurn = state.Phase == SkullPhase.InitialPlacement
            ? (viewer is not null && !viewer.IsEliminated && viewer.Stack.Count == 0)
            : (current is not null && current.Id == viewerId);

        var playersDto = state.Players.Select(p =>
        {
            var stackDto = p.Stack.Select(d =>
            {
                var canSee = d.IsRevealed || p.Id == viewerId || state.Phase == SkullPhase.GameOver;
                return new SkullStackSlotDto(d.IsRevealed, canSee ? d.Type : null);
            }).ToList();

            return new SkullPlayerPublicDto(
                p.Id,
                p.DisplayName,
                p.SeatIndex,
                p.IsHost,
                p.IsBot,
                p.IsConnected,
                p.IsEliminated,
                isStarted && state.Phase != SkullPhase.InitialPlacement && state.Phase != SkullPhase.RoundResult && current?.Id == p.Id,
                state.HighestBidderId == p.Id,
                p.HasPassedBid,
                p.Stack.Count >= 1,
                p.Points,
                p.TotalDiscs.Count,
                p.HandDiscs.Count,
                stackDto,
                p.Stack.Count(d => !d.IsRevealed));
        }).ToList();

        var mustRevealOwn = state.Phase == SkullPhase.Revealing &&
                            current?.Id == viewerId &&
                            viewer is not null &&
                            viewer.Stack.Any(d => !d.IsRevealed);

        return new SkullPlayerViewDto(
            state.RoomCode,
            state.Phase,
            viewerId,
            state.RoundNumber,
            current?.Id,
            isMyTurn,
            state.CurrentBid,
            state.HighestBidderId,
            state.TotalDiscsOnTable,
            state.RevealedFlowersCount,
            viewer?.HandDiscs.Count(d => d == SkullDiscType.Flower) ?? 0,
            viewer?.HandDiscs.Contains(SkullDiscType.Skull) ?? false,
            (viewer?.Stack.Count ?? 0) >= 1,
            mustRevealOwn,
            viewer?.TotalDiscs.Count(d => d == SkullDiscType.Flower) ?? 0,
            viewer?.TotalDiscs.Contains(SkullDiscType.Skull) ?? false,
            state.LastRoundSummary,
            state.LastChallengeSucceeded,
            playersDto,
            state.WinnerPlayerId,
            state.WinSummary,
            state.ActionLog.TakeLast(40).ToList());
    }

    public static bool StepOneBotAction(SkullRoomState state, Random? rng = null)
    {
        rng ??= Random.Shared;
        if (state.Phase is SkullPhase.WaitingForPlayers or SkullPhase.GameOver)
            return false;

        if (state.Phase == SkullPhase.InitialPlacement)
        {
            var bot = state.Players.FirstOrDefault(p => p.IsBot && !p.IsEliminated && p.Stack.Count == 0);
            if (bot is null) return false;

            var hasFlower = bot.HandDiscs.Contains(SkullDiscType.Flower);
            var hasSkull = bot.HandDiscs.Contains(SkullDiscType.Skull);
            var pick = (hasSkull && (!hasFlower || rng.NextDouble() < 0.28))
                ? SkullDiscType.Skull
                : SkullDiscType.Flower;
            return PlaceDisc(state, bot.Id, pick).IsOk;
        }

        if (state.Phase == SkullPhase.RoundResult)
        {
            // Only auto-advance if ALL alive players are bots (otherwise human clicks Next Round)
            if (state.Players.Where(p => !p.IsEliminated).All(p => p.IsBot))
            {
                return StartNextRound(state, state.Players[0].Id).IsOk;
            }
            return false;
        }

        var current = state.Players[state.CurrentPlayerIndex];
        if (!current.IsBot) return false;

        if (state.Phase == SkullPhase.PlacingOrBidding)
        {
            var canPlace = current.HandDiscs.Count > 0;
            var totalOnTable = state.TotalDiscsOnTable;
            var myHasSkullOnTable = current.Stack.Any(d => d.Type == SkullDiscType.Skull);

            // Start bidding if out of cards, or table has enough cards and we didn't place our own skull
            if (!canPlace || (totalOnTable >= state.Players.Count + 1 && !myHasSkullOnTable && rng.NextDouble() < 0.55))
            {
                var safeBid = Math.Max(1, Math.Min(totalOnTable, current.Stack.Count + rng.Next(0, 2)));
                return PlaceBid(state, current.Id, safeBid).IsOk;
            }

            var hasFlower = current.HandDiscs.Contains(SkullDiscType.Flower);
            var hasSkull = current.HandDiscs.Contains(SkullDiscType.Skull);
            var pick = (hasSkull && (!hasFlower || rng.NextDouble() < 0.35))
                ? SkullDiscType.Skull
                : SkullDiscType.Flower;
            return PlaceDisc(state, current.Id, pick).IsOk;
        }

        if (state.Phase == SkullPhase.Bidding)
        {
            var myHasSkullOnTable = current.Stack.Any(d => d.Type == SkullDiscType.Skull);
            var maxBid = state.TotalDiscsOnTable;
            var comfortableMax = Math.Max(1, (int)Math.Floor(maxBid * 0.65));

            if (!myHasSkullOnTable && state.CurrentBid < comfortableMax && rng.NextDouble() < 0.55)
            {
                return PlaceBid(state, current.Id, state.CurrentBid + 1).IsOk;
            }
            return PassBid(state, current.Id).IsOk;
        }

        if (state.Phase == SkullPhase.Revealing)
        {
            if (current.Stack.Any(d => !d.IsRevealed))
                return RevealTopDisc(state, current.Id, current.Id, rng).IsOk;

            var targets = state.Players
                .Where(p => p.Id != current.Id && p.Stack.Any(d => !d.IsRevealed))
                .ToList();
            if (targets.Count == 0) return false;
            var target = targets[rng.Next(targets.Count)];
            return RevealTopDisc(state, current.Id, target.Id, rng).IsOk;
        }

        if (state.Phase == SkullPhase.ChooseDiscToLose)
        {
            // Keep skull if possible, sacrifice flower
            var lose = current.TotalDiscs.Contains(SkullDiscType.Flower)
                ? SkullDiscType.Flower
                : SkullDiscType.Skull;
            return ChooseDiscToLose(state, current.Id, lose).IsOk;
        }

        return false;
    }

    private static void BeginRevealingPhase(SkullRoomState state, SkullPlayer challenger)
    {
        state.CurrentPlayerIndex = state.Players.IndexOf(challenger);
        state.RevealedFlowersCount = 0;
        state.Phase = SkullPhase.Revealing;
        AppendLog(state, $"⚔️ {challenger.DisplayName} thắng đấu giá với mức {state.CurrentBid} Hoa! Hãy lật hết chồng thẻ của mình trước rồi lật tiếp!");
    }

    private static void RemoveDiscFromChallenger(
        SkullRoomState state,
        SkullPlayer challenger,
        SkullDiscType lostType,
        string skullOwnerName,
        bool hitOwnSkull)
    {
        challenger.TotalDiscs.Remove(lostType);
        var remain = challenger.TotalDiscs.Count;

        if (remain == 0)
        {
            state.LastRoundSummary = $"💀 {challenger.DisplayName} lật trúng Đầu lâu của {skullOwnerName}, mất thẻ cuối cùng và BỊ LOẠI!";
        }
        else
        {
            state.LastRoundSummary = hitOwnSkull
                ? $"💀 {challenger.DisplayName} tự trúng Đầu lâu của mình và bỏ đi 1 thẻ (còn {remain} thẻ)."
                : $"💀 {challenger.DisplayName} lật trúng Đầu lâu của {skullOwnerName} và mất ngẫu nhiên 1 thẻ (còn {remain} thẻ).";
        }
        AppendLog(state, state.LastRoundSummary);

        var alivePlayers = state.Players.Where(p => !p.IsEliminated).ToList();
        if (alivePlayers.Count == 1)
        {
            var survivor = alivePlayers[0];
            state.Phase = SkullPhase.GameOver;
            state.WinnerPlayerId = survivor.Id;
            state.WinSummary = $"🏆 {survivor.DisplayName} là người sống sót cuối cùng và chiến thắng ván Skull!";
            AppendLog(state, state.WinSummary);
            return;
        }

        state.Phase = SkullPhase.RoundResult;
    }

    private static int NextAliveIndex(SkullRoomState state, int fromIndex)
    {
        var count = state.Players.Count;
        for (var step = 1; step <= count; step++)
        {
            var idx = (fromIndex + step) % count;
            if (!state.Players[idx].IsEliminated) return idx;
        }
        return fromIndex;
    }

    private static int NextActiveBidderIndex(SkullRoomState state, int fromIndex)
    {
        var count = state.Players.Count;
        for (var step = 1; step <= count; step++)
        {
            var idx = (fromIndex + step) % count;
            if (!state.Players[idx].IsEliminated && !state.Players[idx].HasPassedBid) return idx;
        }
        return fromIndex;
    }

    private static void AppendLog(SkullRoomState state, string msg)
    {
        state.ActionLog.Add(msg);
        if (state.ActionLog.Count > 120)
            state.ActionLog.RemoveRange(0, state.ActionLog.Count - 120);
    }
}

using BoardGame.Engine.Models;

namespace BoardGame.Engine.Uno;

public sealed class UnoEngine
{
    public const int MinPlayers = 2;
    public const int MaxPlayers = 8;
    public const int InitialHandSize = 7;
    public const int MaxEventLogEntries = 45;

    private readonly IRandomProvider _random;
    private readonly Func<DateTimeOffset> _utcNow;

    public UnoEngine(
        IRandomProvider? random = null,
        Func<DateTimeOffset>? utcNow = null)
    {
        _random = random ?? new SystemRandomProvider();
        _utcNow = utcNow ?? (() => DateTimeOffset.UtcNow);
    }

    public UnoGameState CreateRoom(
        string roomCode,
        string hostPlayerId,
        string hostDisplayName,
        string reconnectToken)
    {
        var name = NormalizeName(hostDisplayName);
        var state = new UnoGameState
        {
            RoomCode = roomCode.Trim().ToUpperInvariant(),
            StateVersion = 1,
            Phase = UnoPhase.WaitingForPlayers,
            Players =
            [
                new UnoPlayerState
                {
                    PlayerId = hostPlayerId,
                    DisplayName = name,
                    ReconnectToken = reconnectToken,
                    IsHost = true,
                    IsConnected = true
                }
            ]
        };

        AppendEvent(state, "ROOM_CREATED", $"{name} đã tạo phòng UNO! {state.RoomCode}.", hostPlayerId);
        return state;
    }

    public EngineResult JoinRoom(
        UnoGameState state,
        string playerId,
        string displayName,
        string reconnectToken)
    {
        if (state.Phase != UnoPhase.WaitingForPlayers)
        {
            return EngineResult.Fail("Phòng UNO! đã bắt đầu, không thể vào thêm.");
        }

        if (state.Players.Count >= MaxPlayers)
        {
            return EngineResult.Fail($"Phòng UNO! tối đa {MaxPlayers} người chơi.");
        }

        var name = NormalizeName(displayName);
        if (string.IsNullOrWhiteSpace(name))
        {
            return EngineResult.Fail("Tên người chơi không được để trống.");
        }

        if (state.Players.Any(p => p.PlayerId == playerId))
        {
            return EngineResult.Fail("Người chơi đã ở trong phòng.");
        }

        state.Players.Add(new UnoPlayerState
        {
            PlayerId = playerId,
            DisplayName = name,
            ReconnectToken = reconnectToken,
            IsHost = false,
            IsConnected = true
        });

        AppendEvent(state, "PLAYER_JOINED", $"{name} đã vào phòng UNO!.", playerId);
        BumpVersion(state);
        return EngineResult.Ok();
    }

    public EngineResult AddBot(UnoGameState state, string requesterPlayerId)
    {
        if (state.Phase != UnoPhase.WaitingForPlayers)
        {
            return EngineResult.Fail("Chỉ có thể thêm máy khi đang ở phòng chờ.");
        }

        var host = state.Players.FirstOrDefault(p => p.PlayerId == requesterPlayerId);
        if (host is null || !host.IsHost)
        {
            return EngineResult.Fail("Chỉ chủ phòng mới có quyền thêm máy.");
        }

        if (state.Players.Count >= MaxPlayers)
        {
            return EngineResult.Fail($"Phòng đã đủ tối đa {MaxPlayers} người chơi.");
        }

        var num = 1;
        while (state.Players.Any(p => p.DisplayName == $"UNO Máy {num}")) num++;

        var botId = $"ubot-{Guid.NewGuid():N}"[..10];
        var botName = $"UNO Máy {num}";
        state.Players.Add(new UnoPlayerState
        {
            PlayerId = botId,
            DisplayName = botName,
            ReconnectToken = string.Empty,
            IsHost = false,
            IsBot = true,
            IsConnected = true
        });

        AppendEvent(state, "BOT_ADDED", $"🤖 {botName} đã được thêm vào phòng.", botId);
        BumpVersion(state);
        return EngineResult.Ok();
    }

    public EngineResult RemoveBot(UnoGameState state, string requesterPlayerId, string botPlayerId)
    {
        if (state.Phase != UnoPhase.WaitingForPlayers)
        {
            return EngineResult.Fail("Chỉ có thể xóa máy khi đang ở phòng chờ.");
        }

        var host = state.Players.FirstOrDefault(p => p.PlayerId == requesterPlayerId);
        if (host is null || !host.IsHost)
        {
            return EngineResult.Fail("Chỉ chủ phòng mới có quyền xóa máy.");
        }

        var bot = state.Players.FirstOrDefault(p => p.PlayerId == botPlayerId && p.IsBot);
        if (bot is null) return EngineResult.Fail("Không tìm thấy máy này trong phòng.");

        state.Players.Remove(bot);
        AppendEvent(state, "BOT_REMOVED", $"Đã xóa {bot.DisplayName} khỏi phòng.", requesterPlayerId);
        BumpVersion(state);
        return EngineResult.Ok();
    }

    public EngineResult SetConnectionStatus(UnoGameState state, string playerId, bool isConnected)
    {
        var p = state.Players.FirstOrDefault(x => x.PlayerId == playerId);
        if (p is null) return EngineResult.Fail("Không tìm thấy người chơi.");
        if (p.IsConnected == isConnected) return EngineResult.Ok();
        p.IsConnected = isConnected;
        BumpVersion(state);
        return EngineResult.Ok();
    }

    public EngineResult StartGame(
        UnoGameState state,
        string requesterPlayerId,
        IReadOnlyCollection<string>? enabledExpansions = null)
    {
        if (state.Phase != UnoPhase.WaitingForPlayers)
        {
            return EngineResult.Fail("Ván UNO! đang diễn ra hoặc đã kết thúc.");
        }

        var host = state.Players.FirstOrDefault(p => p.PlayerId == requesterPlayerId);
        if (host is null || !host.IsHost)
        {
            return EngineResult.Fail("Chỉ chủ phòng mới có quyền bắt đầu ván.");
        }

        if (state.Players.Count < MinPlayers)
        {
            return EngineResult.Fail($"Cần ít nhất {MinPlayers} người chơi để bắt đầu UNO!.");
        }

        if (enabledExpansions is not null)
        {
            state.EnabledExpansions = new HashSet<string>(enabledExpansions, StringComparer.OrdinalIgnoreCase);
        }

        state.DrawPile.Clear();
        state.DiscardPile.Clear();
        state.WinnerPlayerId = null;
        state.Direction = 1;
        state.PendingDrawCount = 0;
        state.PendingDrawMinTier = 0;
        state.HasDrawnThisTurn = false;
        state.CurrentTurnPlayerIndex = 0;

        state.DrawPile.AddRange(BuildStandardDeck(state));
        if (state.NoMercyEnabled)
        {
            for (var i = 0; i < 4; i++)
            {
                state.DrawPile.Add(new UnoCard($"u-{state.NextCardSeq++}", UnoColor.Wild, UnoCardValue.WildDrawSix));
                state.DrawPile.Add(new UnoCard($"u-{state.NextCardSeq++}", UnoColor.Wild, UnoCardValue.WildDrawTen));
            }
        }
        ShuffleList(state.DrawPile);

        foreach (var p in state.Players)
        {
            p.Hand.Clear();
            p.IsEliminated = false;
            p.HasCalledUno = false;
            DrawCardsToPlayer(state, p, InitialHandSize);
        }

        // Flip the first standard number card as starter
        var starterIdx = state.DrawPile.FindIndex(c =>
            c.Color != UnoColor.Wild &&
            c.Value <= UnoCardValue.Nine);
        if (starterIdx < 0) starterIdx = 0;

        var starter = state.DrawPile[starterIdx];
        state.DrawPile.RemoveAt(starterIdx);
        state.DiscardPile.Add(starter);
        state.ActiveColor = starter.Color == UnoColor.Wild ? UnoColor.Red : starter.Color;
        state.Phase = UnoPhase.Playing;

        AppendEvent(
            state,
            "GAME_STARTED",
            $"Ván UNO! bắt đầu với {state.Players.Count} người chơi! Lá mở bàn: {UnoCatalog.GetColorName(state.ActiveColor)} {UnoCatalog.GetValueLabel(starter.Value)}.",
            requesterPlayerId);
        BumpVersion(state);
        return EngineResult.Ok();
    }

    public static int GetDrawPenaltyTier(UnoCardValue value) => value switch
    {
        UnoCardValue.DrawTwo => 2,
        UnoCardValue.WildDrawFour => 4,
        UnoCardValue.WildDrawSix => 6,
        UnoCardValue.WildDrawTen => 10,
        _ => 0
    };

    public static bool CanPlayCard(UnoGameState state, UnoCard card)
    {
        if (state.Phase != UnoPhase.Playing || state.DiscardPile.Count == 0) return false;

        // If draw stack is active, any draw card >= current penalty tier can stack (+2 <= +4 <= +6 <= +10)
        if (state.PendingDrawCount > 0)
        {
            var cardTier = GetDrawPenaltyTier(card.Value);
            return cardTier > 0 && cardTier >= state.PendingDrawMinTier;
        }

        if (card.Color == UnoColor.Wild) return true;
        if (card.Color == state.ActiveColor) return true;

        var top = state.DiscardPile[^1];
        return card.Value == top.Value;
    }

    public EngineResult PlayCard(
        UnoGameState state,
        string playerId,
        string cardId,
        UnoColor? chosenWildColor = null)
    {
        if (state.Phase != UnoPhase.Playing)
        {
            return EngineResult.Fail("Ván UNO! chưa bắt đầu hoặc đã kết thúc.");
        }

        var player = GetCurrentPlayer(state);
        if (player is null || player.PlayerId != playerId)
        {
            return EngineResult.Fail("Chưa tới lượt của bạn.");
        }

        var card = player.Hand.FirstOrDefault(c => c.Id == cardId);
        if (card is null)
        {
            return EngineResult.Fail("Lá bài không có trên tay bạn.");
        }

        if (!CanPlayCard(state, card))
        {
            return EngineResult.Fail(state.PendingDrawCount > 0
                ? $"Bạn đang phải rút +{state.PendingDrawCount} lá (chỉ được chồng lá +{state.PendingDrawMinTier} trở lên hoặc bấm Rút bài)."
                : "Lá bài không khớp màu hoặc số với lá trên bàn.");
        }

        UnoColor nextColor = card.Color;
        if (card.Color == UnoColor.Wild)
        {
            if (chosenWildColor is null || chosenWildColor == UnoColor.Wild)
            {
                return EngineResult.Fail("Vui lòng chọn 1 màu mới (Đỏ, Vàng, Xanh lá hoặc Xanh dương).");
            }
            nextColor = chosenWildColor.Value;
        }

        player.Hand.Remove(card);
        state.DiscardPile.Add(card);
        state.ActiveColor = nextColor;
        state.HasDrawnThisTurn = false;

        if (player.Hand.Count != 1)
        {
            player.HasCalledUno = false;
        }

        // Check immediate Win!
        if (player.Hand.Count == 0)
        {
            state.WinnerPlayerId = player.PlayerId;
            state.Phase = UnoPhase.GameOver;
            AppendEvent(
                state,
                "GAME_OVER",
                $"🏆 {player.DisplayName} đã hết bài và CHIẾN THẮNG ván UNO!!",
                playerId);
            BumpVersion(state);
            return EngineResult.Ok();
        }

        var cardLabel = card.Color == UnoColor.Wild
            ? $"{UnoCatalog.GetValueLabel(card.Value)} → đổi sang {UnoCatalog.GetColorName(nextColor)}"
            : $"{UnoCatalog.GetColorName(card.Color)} {UnoCatalog.GetValueLabel(card.Value)}";

        var stepAdvance = 1;
        switch (card.Value)
        {
            case UnoCardValue.Skip:
                stepAdvance = 2;
                AppendEvent(state, "SKIP_PLAYED", $"{player.DisplayName} đánh {cardLabel} — người kế tiếp mất lượt!", playerId);
                break;

            case UnoCardValue.Reverse:
                if (state.Players.Count == 2)
                {
                    stepAdvance = 2;
                    AppendEvent(state, "REVERSE_PLAYED", $"{player.DisplayName} đánh {cardLabel} (2 người = nhảy lượt)!", playerId);
                }
                else
                {
                    state.Direction *= -1;
                    AppendEvent(state, "REVERSE_PLAYED", $"{player.DisplayName} đánh {cardLabel} — đổi chiều vòng chơi!", playerId);
                }
                break;

            case UnoCardValue.DrawTwo:
                state.PendingDrawCount += 2;
                state.PendingDrawMinTier = 2;
                AppendEvent(state, "DRAW_TWO_PLAYED", $"{player.DisplayName} đánh +2! Tổng phạt cộng dồn: +{state.PendingDrawCount} lá.", playerId);
                break;

            case UnoCardValue.WildDrawFour:
                state.PendingDrawCount += 4;
                state.PendingDrawMinTier = 4;
                AppendEvent(
                    state,
                    "WILD_FOUR_PLAYED",
                    $"{player.DisplayName} đánh {cardLabel}! Tổng phạt cộng dồn: +{state.PendingDrawCount} lá (có thể chồng +4)!",
                    playerId);
                break;

            case UnoCardValue.WildDrawSix:
                state.PendingDrawCount += 6;
                state.PendingDrawMinTier = 6;
                AppendEvent(
                    state,
                    "WILD_SIX_PLAYED",
                    $"🔥 {player.DisplayName} đánh {cardLabel}! Tổng phạt cộng dồn: +{state.PendingDrawCount} lá!",
                    playerId);
                break;

            case UnoCardValue.WildDrawTen:
                state.PendingDrawCount += 10;
                state.PendingDrawMinTier = 10;
                AppendEvent(
                    state,
                    "WILD_TEN_PLAYED",
                    $"💀 {player.DisplayName} đánh {cardLabel}! Tổng phạt cộng dồn: +{state.PendingDrawCount} lá!",
                    playerId);
                break;

            case UnoCardValue.Zero when state.NoMercyEnabled:
            {
                var alive = state.Players.Where(p => !p.IsEliminated).ToList();
                if (alive.Count >= 2)
                {
                    var hands = alive.Select(p => p.Hand).ToList();
                    for (var i = 0; i < alive.Count; i++)
                    {
                        var fromIdx = (i - state.Direction + alive.Count) % alive.Count;
                        alive[i].Hand = hands[fromIdx];
                        alive[i].HasCalledUno = alive[i].Hand.Count == 1;
                    }
                    AppendEvent(state, "NO_MERCY_ZERO", $"🔄 Luật 0 (No Mercy): {player.DisplayName} đánh số 0 — Cả bàn xoay chuyền toàn bộ tay bài!", playerId);
                }
                else
                {
                    AppendEvent(state, "CARD_PLAYED", $"{player.DisplayName} đánh {cardLabel}.", playerId);
                }
                break;
            }

            case UnoCardValue.Seven when state.NoMercyEnabled:
            {
                var bestTarget = state.Players
                    .Where(p => !p.IsEliminated && p.PlayerId != player.PlayerId)
                    .OrderBy(p => p.Hand.Count)
                    .FirstOrDefault();
                if (bestTarget is not null)
                {
                    (player.Hand, bestTarget.Hand) = (bestTarget.Hand, player.Hand);
                    player.HasCalledUno = player.Hand.Count == 1;
                    bestTarget.HasCalledUno = bestTarget.Hand.Count == 1;
                    AppendEvent(state, "NO_MERCY_SEVEN", $"🔀 Luật 7 (No Mercy): {player.DisplayName} đổi toàn bộ tay bài với {bestTarget.DisplayName}!", playerId);
                }
                else
                {
                    AppendEvent(state, "CARD_PLAYED", $"{player.DisplayName} đánh {cardLabel}.", playerId);
                }
                break;
            }

            default:
                AppendEvent(state, "CARD_PLAYED", $"{player.DisplayName} đánh {cardLabel}.", playerId);
                break;
        }

        state.CurrentTurnPlayerIndex = GetNextPlayerIndex(state, stepAdvance);
        BumpVersion(state);
        return EngineResult.Ok();
    }

    public EngineResult DrawCard(UnoGameState state, string playerId)
    {
        if (state.Phase != UnoPhase.Playing)
        {
            return EngineResult.Fail("Hiện không thể rút bài.");
        }

        var player = GetCurrentPlayer(state);
        if (player is null || player.PlayerId != playerId)
        {
            return EngineResult.Fail("Chưa tới lượt rút bài của bạn.");
        }

        // If under draw stack penalty, draw all accumulated cards and end turn
        if (state.PendingDrawCount > 0)
        {
            var penalty = state.PendingDrawCount;
            state.PendingDrawCount = 0;
            state.PendingDrawMinTier = 0;
            DrawCardsToPlayer(state, player, penalty);
            player.HasCalledUno = false;
            state.HasDrawnThisTurn = false;

            AppendEvent(
                state,
                "PENALTY_DRAWN",
                $"{player.DisplayName} rút {penalty} lá bài phạt và qua lượt.",
                playerId);

            if (!CheckNoMercyElimination(state, player))
            {
                state.CurrentTurnPlayerIndex = GetNextPlayerIndex(state, 1);
            }
            BumpVersion(state);
            return EngineResult.Ok();
        }

        if (state.HasDrawnThisTurn)
        {
            return EngineResult.Fail("Bạn đã rút 1 lá trong lượt này rồi — hãy đánh bài hoặc bấm Bỏ qua lượt.");
        }

        var drawn = DrawOneFromDeck(state);
        if (drawn is null)
        {
            state.CurrentTurnPlayerIndex = GetNextPlayerIndex(state, 1);
            AppendEvent(state, "DECK_EMPTY", "Hết bài rút — chuyển lượt.", playerId);
            BumpVersion(state);
            return EngineResult.Ok();
        }

        player.Hand.Add(drawn);
        player.HasCalledUno = false;

        if (CheckNoMercyElimination(state, player))
        {
            state.HasDrawnThisTurn = false;
            BumpVersion(state);
            return EngineResult.Ok();
        }

        if (CanPlayCard(state, drawn))
        {
            state.HasDrawnThisTurn = true;
            AppendEvent(
                state,
                "CARD_DRAWN_PLAYABLE",
                $"{player.DisplayName} rút 1 lá bài (có thể đánh ngay hoặc bỏ qua lượt).",
                playerId);
        }
        else
        {
            state.HasDrawnThisTurn = false;
            state.CurrentTurnPlayerIndex = GetNextPlayerIndex(state, 1);
            AppendEvent(
                state,
                "CARD_DRAWN",
                $"{player.DisplayName} rút 1 lá bài và qua lượt.",
                playerId);
        }

        BumpVersion(state);
        return EngineResult.Ok();
    }

    public EngineResult PassTurn(UnoGameState state, string playerId)
    {
        if (state.Phase != UnoPhase.Playing)
        {
            return EngineResult.Fail("Hiện không thể bỏ qua lượt.");
        }

        var player = GetCurrentPlayer(state);
        if (player is null || player.PlayerId != playerId)
        {
            return EngineResult.Fail("Chưa tới lượt của bạn.");
        }

        if (!state.HasDrawnThisTurn)
        {
            return EngineResult.Fail("Bạn cần rút bài trước khi bỏ qua lượt.");
        }

        state.HasDrawnThisTurn = false;
        state.CurrentTurnPlayerIndex = GetNextPlayerIndex(state, 1);
        AppendEvent(state, "TURN_PASSED", $"{player.DisplayName} bỏ qua lượt.", playerId);
        BumpVersion(state);
        return EngineResult.Ok();
    }

    public EngineResult CallUno(UnoGameState state, string playerId)
    {
        if (state.Phase != UnoPhase.Playing) return EngineResult.Fail("Ván chơi chưa bắt đầu.");

        var player = state.Players.FirstOrDefault(p => p.PlayerId == playerId);
        if (player is null) return EngineResult.Fail("Không tìm thấy người chơi.");

        if (player.Hand.Count > 2)
        {
            return EngineResult.Fail("Chỉ hô UNO! khi còn 1 hoặc 2 lá bài trên tay.");
        }

        if (player.HasCalledUno) return EngineResult.Ok();

        player.HasCalledUno = true;
        AppendEvent(state, "UNO_CALLED", $"📣 {player.DisplayName} hô lớn: UNO!!", playerId);
        BumpVersion(state);
        return EngineResult.Ok();
    }

    public EngineResult CatchUno(UnoGameState state, string catcherPlayerId, string targetPlayerId)
    {
        if (state.Phase != UnoPhase.Playing) return EngineResult.Fail("Ván chơi chưa bắt đầu.");
        if (catcherPlayerId == targetPlayerId) return EngineResult.Fail("Không thể tự bắt lỗi chính mình.");

        var catcher = state.Players.FirstOrDefault(p => p.PlayerId == catcherPlayerId);
        var target = state.Players.FirstOrDefault(p => p.PlayerId == targetPlayerId);
        if (catcher is null || target is null) return EngineResult.Fail("Người chơi không hợp lệ.");

        if (target.Hand.Count != 1 || target.HasCalledUno)
        {
            return EngineResult.Fail($"{target.DisplayName} không vi phạm luật UNO!.");
        }

        DrawCardsToPlayer(state, target, 2);
        target.HasCalledUno = false;
        AppendEvent(
            state,
            "UNO_CAUGHT",
            $"🚨 {catcher.DisplayName} bắt lỗi quên hô UNO! — {target.DisplayName} bị phạt rút +2 lá!",
            catcherPlayerId);
        BumpVersion(state);
        return EngineResult.Ok();
    }

    public EngineResult RestartGame(UnoGameState state, string requesterPlayerId)
    {
        if (state.Phase != UnoPhase.GameOver)
        {
            return EngineResult.Fail("Chỉ có thể về phòng chờ khi ván đã kết thúc.");
        }

        var host = state.Players.FirstOrDefault(p => p.PlayerId == requesterPlayerId);
        if (host is null || !host.IsHost)
        {
            return EngineResult.Fail("Chỉ chủ phòng mới có quyền tạo ván mới.");
        }

        state.DrawPile.Clear();
        state.DiscardPile.Clear();
        state.WinnerPlayerId = null;
        state.PendingDrawCount = 0;
        state.HasDrawnThisTurn = false;
        state.Direction = 1;
        state.CurrentTurnPlayerIndex = 0;
        state.Phase = UnoPhase.WaitingForPlayers;

        foreach (var p in state.Players)
        {
            p.Hand.Clear();
            p.HasCalledUno = false;
        }

        AppendEvent(state, "GAME_RESET", $"{host.DisplayName} đã đưa phòng UNO! về sảnh chờ.", requesterPlayerId);
        BumpVersion(state);
        return EngineResult.Ok();
    }

    private void DrawCardsToPlayer(UnoGameState state, UnoPlayerState player, int count)
    {
        for (var i = 0; i < count; i++)
        {
            var card = DrawOneFromDeck(state);
            if (card is not null) player.Hand.Add(card);
        }
    }

    private UnoCard? DrawOneFromDeck(UnoGameState state)
    {
        if (state.DrawPile.Count == 0)
        {
            if (state.DiscardPile.Count <= 1) return null;
            var top = state.DiscardPile[^1];
            var recycled = state.DiscardPile.Take(state.DiscardPile.Count - 1).ToList();
            state.DiscardPile.Clear();
            state.DiscardPile.Add(top);
            ShuffleList(recycled);
            state.DrawPile.AddRange(recycled);
            AppendEvent(state, "DECK_RESHUFFLED", "Đã xào lại chồng bài bỏ vào bộ bài rút!");
        }

        var drawn = state.DrawPile[0];
        state.DrawPile.RemoveAt(0);
        return drawn;
    }

    private static List<UnoCard> BuildStandardDeck(UnoGameState state)
    {
        var deck = new List<UnoCard>(108);
        var colors = new[] { UnoColor.Red, UnoColor.Yellow, UnoColor.Green, UnoColor.Blue };

        foreach (var color in colors)
        {
            deck.Add(new UnoCard($"u-{state.NextCardSeq++}", color, UnoCardValue.Zero));
            var doubledValues = new[]
            {
                UnoCardValue.One, UnoCardValue.Two, UnoCardValue.Three, UnoCardValue.Four,
                UnoCardValue.Five, UnoCardValue.Six, UnoCardValue.Seven, UnoCardValue.Eight,
                UnoCardValue.Nine, UnoCardValue.Skip, UnoCardValue.Reverse, UnoCardValue.DrawTwo
            };

            foreach (var val in doubledValues)
            {
                deck.Add(new UnoCard($"u-{state.NextCardSeq++}", color, val));
                deck.Add(new UnoCard($"u-{state.NextCardSeq++}", color, val));
            }
        }

        for (var i = 0; i < 4; i++)
        {
            deck.Add(new UnoCard($"u-{state.NextCardSeq++}", UnoColor.Wild, UnoCardValue.Wild));
            deck.Add(new UnoCard($"u-{state.NextCardSeq++}", UnoColor.Wild, UnoCardValue.WildDrawFour));
        }

        return deck;
    }

    private static UnoPlayerState? GetCurrentPlayer(UnoGameState state)
    {
        if (state.Players.Count == 0 ||
            state.CurrentTurnPlayerIndex < 0 ||
            state.CurrentTurnPlayerIndex >= state.Players.Count)
        {
            return null;
        }
        return state.Players[state.CurrentTurnPlayerIndex];
    }

    private bool CheckNoMercyElimination(UnoGameState state, UnoPlayerState player)
    {
        if (!state.NoMercyEnabled || player.IsEliminated || player.Hand.Count < 25)
            return false;

        player.IsEliminated = true;
        state.DrawPile.AddRange(player.Hand);
        player.Hand.Clear();
        ShuffleList(state.DrawPile);
        AppendEvent(
            state,
            "MERCY_ELIMINATED",
            $"💀 MERCY RULE! {player.DisplayName} cầm từ 25 lá trở lên và bị LOẠI khỏi ván!",
            player.PlayerId);

        var survivors = state.Players.Where(p => !p.IsEliminated).ToList();
        if (survivors.Count == 1)
        {
            state.WinnerPlayerId = survivors[0].PlayerId;
            state.Phase = UnoPhase.GameOver;
            AppendEvent(
                state,
                "GAME_OVER",
                $"🏆 {survivors[0].DisplayName} là người sống sót cuối cùng và CHIẾN THẮNG UNO No Mercy!",
                survivors[0].PlayerId);
            return true;
        }

        state.CurrentTurnPlayerIndex = GetNextPlayerIndex(state, 1);
        return true;
    }

    private static int GetNextPlayerIndex(UnoGameState state, int steps)
    {
        var n = state.Players.Count;
        var idx = state.CurrentTurnPlayerIndex;
        var remaining = steps;
        for (var guard = 0; guard < n * 4 && remaining > 0; guard++)
        {
            idx = (idx + state.Direction + n) % n;
            if (!state.Players[idx].IsEliminated)
            {
                remaining--;
            }
        }
        return idx;
    }

    private void ShuffleList<T>(List<T> list)
    {
        for (var i = list.Count - 1; i > 0; i--)
        {
            var j = _random.Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    private void AppendEvent(UnoGameState state, string type, string message, string? actorPlayerId = null)
    {
        state.EventLog.Add(new GameEvent(state.NextEventSeq++, _utcNow(), type, message, actorPlayerId));
        if (state.EventLog.Count > MaxEventLogEntries)
        {
            state.EventLog.RemoveRange(0, state.EventLog.Count - MaxEventLogEntries);
        }
    }

    private static void BumpVersion(UnoGameState state) => state.StateVersion++;

    private static string NormalizeName(string name)
    {
        var trimmed = (name ?? string.Empty).Trim();
        return trimmed.Length > 24 ? trimmed[..24] : trimmed;
    }
}

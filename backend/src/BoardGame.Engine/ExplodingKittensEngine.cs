using BoardGame.Engine.Cards;
using BoardGame.Engine.Models;

namespace BoardGame.Engine;

public sealed class ExplodingKittensEngine
{
    public const int MinPlayers = 2;
    public const int MaxPlayers = 5;
    public const int InitialRandomCardsPerPlayer = 7;
    public const int MaxEventLogEntries = 40;
    public static readonly TimeSpan ReactionWindowDuration = TimeSpan.FromSeconds(5);

    private readonly IRandomProvider _random;
    private readonly Func<DateTimeOffset> _utcNow;

    public ExplodingKittensEngine(
        IRandomProvider? random = null,
        Func<DateTimeOffset>? utcNow = null)
    {
        _random = random ?? new SystemRandomProvider();
        _utcNow = utcNow ?? (() => DateTimeOffset.UtcNow);
    }

    public GameState CreateRoom(
        string roomCode,
        string hostPlayerId,
        string hostDisplayName,
        string reconnectToken)
    {
        var normalizedName = NormalizeDisplayName(hostDisplayName);
        var state = new GameState
        {
            RoomCode = roomCode.Trim().ToUpperInvariant(),
            StateVersion = 1,
            Phase = GamePhase.WaitingForPlayers,
            Players =
            [
                new PlayerState
                {
                    PlayerId = hostPlayerId,
                    DisplayName = normalizedName,
                    ReconnectToken = reconnectToken,
                    IsHost = true,
                    IsAlive = true,
                    IsConnected = true
                }
            ]
        };

        AppendEvent(state, "ROOM_CREATED", $"{normalizedName} đã tạo phòng {state.RoomCode}.", hostPlayerId);
        return state;
    }

    public EngineResult JoinRoom(
        GameState state,
        string playerId,
        string displayName,
        string reconnectToken)
    {
        if (state.Phase != GamePhase.WaitingForPlayers)
        {
            return EngineResult.Fail("Phòng đã bắt đầu ván chơi, không thể tham gia mới.");
        }

        if (state.Players.Count >= MaxPlayers)
        {
            return EngineResult.Fail($"Phòng đã đủ tối đa {MaxPlayers} người chơi.");
        }

        var normalizedName = NormalizeDisplayName(displayName);
        if (string.IsNullOrWhiteSpace(normalizedName))
        {
            return EngineResult.Fail("Tên người chơi không được để trống.");
        }

        if (state.Players.Any(p => p.PlayerId == playerId))
        {
            return EngineResult.Fail("Người chơi đã có trong phòng.");
        }

        state.Players.Add(new PlayerState
        {
            PlayerId = playerId,
            DisplayName = normalizedName,
            ReconnectToken = reconnectToken,
            IsHost = false,
            IsAlive = true,
            IsConnected = true
        });

        AppendEvent(state, "PLAYER_JOINED", $"{normalizedName} đã vào phòng.", playerId);
        BumpVersion(state);
        return EngineResult.Ok();
    }

    public EngineResult AddBot(GameState state, string requesterPlayerId)
    {
        if (state.Phase != GamePhase.WaitingForPlayers)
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

        var botNumber = 1;
        while (state.Players.Any(p => p.DisplayName == $"Mèo Máy {botNumber}"))
        {
            botNumber++;
        }

        var botId = $"bot-{Guid.NewGuid():N}"[..10];
        var botName = $"Mèo Máy {botNumber}";
        state.Players.Add(new PlayerState
        {
            PlayerId = botId,
            DisplayName = botName,
            ReconnectToken = string.Empty,
            IsHost = false,
            IsBot = true,
            IsAlive = true,
            IsConnected = true
        });

        AppendEvent(state, "BOT_ADDED", $"🤖 {botName} đã được thêm vào phòng.", botId);
        BumpVersion(state);
        return EngineResult.Ok();
    }

    public EngineResult RemoveBot(GameState state, string requesterPlayerId, string botPlayerId)
    {
        if (state.Phase != GamePhase.WaitingForPlayers)
        {
            return EngineResult.Fail("Chỉ có thể xóa máy khi đang ở phòng chờ.");
        }

        var host = state.Players.FirstOrDefault(p => p.PlayerId == requesterPlayerId);
        if (host is null || !host.IsHost)
        {
            return EngineResult.Fail("Chỉ chủ phòng mới có quyền xóa máy.");
        }

        var bot = state.Players.FirstOrDefault(p => p.PlayerId == botPlayerId && p.IsBot);
        if (bot is null)
        {
            return EngineResult.Fail("Không tìm thấy máy này trong phòng.");
        }

        state.Players.Remove(bot);
        AppendEvent(state, "BOT_REMOVED", $"Đã xóa {bot.DisplayName} khỏi phòng.", requesterPlayerId);
        BumpVersion(state);
        return EngineResult.Ok();
    }

    public EngineResult SetConnectionStatus(GameState state, string playerId, bool isConnected)
    {
        var player = state.Players.FirstOrDefault(p => p.PlayerId == playerId);
        if (player is null)
        {
            return EngineResult.Fail("Không tìm thấy người chơi trong phòng.");
        }

        if (player.IsConnected == isConnected)
        {
            return EngineResult.Ok();
        }

        player.IsConnected = isConnected;
        BumpVersion(state);
        return EngineResult.Ok();
    }

    public EngineResult StartGame(
        GameState state,
        string requesterPlayerId,
        IReadOnlyCollection<string>? enabledExpansions = null)
    {
        if (state.Phase != GamePhase.WaitingForPlayers)
        {
            return EngineResult.Fail("Ván chơi đang diễn ra hoặc đã kết thúc.");
        }

        var host = state.Players.FirstOrDefault(p => p.PlayerId == requesterPlayerId);
        if (host is null || !host.IsHost)
        {
            return EngineResult.Fail("Chỉ chủ phòng mới có quyền bắt đầu ván chơi.");
        }

        if (state.Players.Count < MinPlayers)
        {
            return EngineResult.Fail($"Cần ít nhất {MinPlayers} người chơi để bắt đầu.");
        }

        state.DrawPile.Clear();
        state.DiscardPile.Clear();
        state.PendingAction = null;
        state.PendingExplodingKitten = null;
        state.DefusingPlayerId = null;
        state.PeekPlayerId = null;
        state.PeekCards.Clear();
        state.WinnerPlayerId = null;
        state.TurnDirection = 1;
        state.ImplodingKittenFaceUp = false;
        if (enabledExpansions is not null)
        {
            state.EnabledExpansions = new HashSet<string>(enabledExpansions, StringComparer.OrdinalIgnoreCase);
        }

        var hasImploding = state.EnabledExpansions.Contains("ek-imploding");
        var hasStreaking = state.EnabledExpansions.Contains("ek-streaking");

        // Build base deck (without Exploding Kittens and Defuses)
        var baseDeck = new List<Card>();
        AddCards(state, baseDeck, CardType.Nope, 5);
        AddCards(state, baseDeck, CardType.Skip, 4);
        AddCards(state, baseDeck, CardType.Attack, 4);
        AddCards(state, baseDeck, CardType.Shuffle, 4);
        AddCards(state, baseDeck, CardType.SeeTheFuture, 5);
        AddCards(state, baseDeck, CardType.Favor, 4);
        AddCards(state, baseDeck, CardType.TacoCat, 4);
        AddCards(state, baseDeck, CardType.BeardCat, 4);
        AddCards(state, baseDeck, CardType.HairyPotatoCat, 4);
        AddCards(state, baseDeck, CardType.Cattermelon, 4);
        AddCards(state, baseDeck, CardType.RainbowRalphingCat, 4);

        if (hasImploding)
        {
            AddCards(state, baseDeck, CardType.Reverse, 4);
            AddCards(state, baseDeck, CardType.DrawFromTheBottom, 4);
            AddCards(state, baseDeck, CardType.FeralCat, 4);
        }

        if (hasStreaking)
        {
            AddCards(state, baseDeck, CardType.StreakingKitten, 1);
            AddCards(state, baseDeck, CardType.SuperSkip, 2);
            AddCards(state, baseDeck, CardType.SwapTopAndBottom, 3);
            AddCards(state, baseDeck, CardType.SeeTheFuture5x, 2);
        }

        ShuffleList(baseDeck);

        foreach (var player in state.Players)
        {
            player.IsAlive = true;
            player.Hand.Clear();
            player.Hand.Add(CreateCard(state, CardType.Defuse));

            for (var i = 0; i < InitialRandomCardsPerPlayer; i++)
            {
                player.Hand.Add(baseDeck[0]);
                baseDeck.RemoveAt(0);
            }
        }

        var extraDefuseCount = state.Players.Count <= 3 ? 2 : Math.Max(1, 6 - state.Players.Count);
        AddCards(state, baseDeck, CardType.Defuse, extraDefuseCount);
        var bombCount = (state.Players.Count - 1) + (hasStreaking ? 1 : 0);
        AddCards(state, baseDeck, CardType.ExplodingKitten, bombCount);
        if (hasImploding)
        {
            AddCards(state, baseDeck, CardType.ImplodingKitten, 1);
        }

        ShuffleList(baseDeck);
        state.DrawPile.AddRange(baseDeck);

        state.CurrentTurnPlayerIndex = 0;
        state.RemainingDrawsForCurrentTurn = 1;
        state.Phase = GamePhase.TurnActionWindow;

        AppendEvent(
            state,
            "GAME_STARTED",
            $"Ván Mèo Nổ bắt đầu với {state.Players.Count} người chơi! Lượt của {state.Players[0].DisplayName}.",
            requesterPlayerId);
        BumpVersion(state);
        return EngineResult.Ok();
    }

    public EngineResult PlayCards(
        GameState state,
        string playerId,
        IReadOnlyList<string> cardIds,
        string? targetPlayerId = null)
    {
        if (state.Phase != GamePhase.TurnActionWindow)
        {
            return EngineResult.Fail("Hiện không phải giai đoạn đánh bài trong lượt.");
        }

        var currentPlayer = GetCurrentPlayer(state);
        if (currentPlayer is null || currentPlayer.PlayerId != playerId || !currentPlayer.IsAlive)
        {
            return EngineResult.Fail("Chưa tới lượt của bạn.");
        }

        if (cardIds is null || cardIds.Count == 0)
        {
            return EngineResult.Fail("Vui lòng chọn ít nhất 1 lá bài.");
        }

        var distinctIds = cardIds.Distinct().ToList();
        if (distinctIds.Count != cardIds.Count)
        {
            return EngineResult.Fail("Danh sách lá bài bị trùng lặp.");
        }

        var selectedCards = new List<Card>();
        foreach (var id in distinctIds)
        {
            var card = currentPlayer.Hand.FirstOrDefault(c => c.Id == id);
            if (card is null)
            {
                return EngineResult.Fail("Lá bài không tồn tại trên tay bạn.");
            }
            selectedCards.Add(card);
        }

        PendingActionKind kind;
        if (selectedCards.Count == 1)
        {
            if (!IsPlayableSingleAction(selectedCards[0].Type))
            {
                return EngineResult.Fail($"Không thể đánh trực tiếp lá {CardCatalog.GetDisplayName(selectedCards[0].Type)}.");
            }

            kind = selectedCards[0].Type switch
            {
                CardType.Skip => PendingActionKind.Skip,
                CardType.Attack => PendingActionKind.Attack,
                CardType.Shuffle => PendingActionKind.Shuffle,
                CardType.SeeTheFuture => PendingActionKind.SeeTheFuture,
                CardType.Favor => PendingActionKind.Favor,
                CardType.Reverse => PendingActionKind.Reverse,
                CardType.DrawFromTheBottom => PendingActionKind.DrawFromTheBottom,
                CardType.SuperSkip => PendingActionKind.SuperSkip,
                CardType.SwapTopAndBottom => PendingActionKind.SwapTopAndBottom,
                CardType.SeeTheFuture5x => PendingActionKind.SeeTheFuture5x,
                _ => throw new InvalidOperationException("Unreachable.")
            };
        }
        else if (selectedCards.Count == 2)
        {
            if (selectedCards.Any(c => c.Type is CardType.ExplodingKitten or CardType.ImplodingKitten) ||
                !AreMatchingComboCards(selectedCards))
            {
                return EngineResult.Fail("Combo 2 lá phải là 2 lá giống nhau (hoặc ghép với Feral Cat).");
            }
            kind = PendingActionKind.TwoOfAKindSteal;
        }
        else if (selectedCards.Count == 3)
        {
            if (selectedCards.Any(c => c.Type is CardType.ExplodingKitten or CardType.ImplodingKitten) ||
                !AreMatchingComboCards(selectedCards))
            {
                return EngineResult.Fail("Combo 3 lá phải là 3 lá giống nhau (hoặc ghép với Feral Cat).");
            }
            kind = PendingActionKind.ThreeOfAKindDemand;
        }
        else if (selectedCards.Count == 5)
        {
            if (selectedCards.Any(c => c.Type is CardType.ExplodingKitten or CardType.ImplodingKitten) ||
                selectedCards.Select(c => c.Type).Distinct().Count() != 5)
            {
                return EngineResult.Fail("Combo 5 lá phải gồm 5 lá khác loại hoàn toàn.");
            }
            kind = PendingActionKind.FiveDifferentPickDiscard;
        }
        else
        {
            return EngineResult.Fail("Chỉ hỗ trợ đánh 1 lá hành động, combo 2 hoặc 3 lá giống nhau, hoặc combo 5 lá khác loại.");
        }

        string? validatedTargetId = null;
        if (kind is PendingActionKind.Favor or PendingActionKind.TwoOfAKindSteal)
        {
            if (!string.IsNullOrWhiteSpace(targetPlayerId))
            {
                var targetError = ValidateTarget(state, playerId, targetPlayerId);
                if (targetError is not null)
                {
                    return EngineResult.Fail(targetError);
                }
                validatedTargetId = targetPlayerId;
            }
        }

        // Commit cards from hand to discard pile
        foreach (var card in selectedCards)
        {
            currentPlayer.Hand.Remove(card);
            state.DiscardPile.Add(card);
        }

        ClearPeek(state);

        state.PendingAction = new PendingAction
        {
            Kind = kind,
            ActorPlayerId = playerId,
            LastReactionActorPlayerId = playerId,
            TargetPlayerId = validatedTargetId,
            PlayedCards = selectedCards,
            NopeCount = 0,
            PassedNopePlayerIds = [],
            ReactionDeadlineUtc = _utcNow().Add(ReactionWindowDuration),
            IsWaitingForTargetSelection = false,
            IsWaitingForFavorCard = false
        };

        state.Phase = GamePhase.ReactionWindowNope;

        var actionLabel = kind switch
        {
            PendingActionKind.TwoOfAKindSteal => $"combo 2 lá {CardCatalog.GetDisplayName(selectedCards[0].Type)}",
            PendingActionKind.ThreeOfAKindDemand => $"combo 3 lá {CardCatalog.GetDisplayName(selectedCards[0].Type)}",
            PendingActionKind.FiveDifferentPickDiscard => "combo 5 lá khác loại",
            _ => CardCatalog.GetDisplayName(selectedCards[0].Type)
        };

        AppendEvent(
            state,
            "CARD_PLAYED",
            $"{currentPlayer.DisplayName} đánh {actionLabel}. Đang mở cửa sổ Nope!",
            playerId);
        BumpVersion(state);
        return EngineResult.Ok(startOrResetReactionTimer: true);
    }

    public EngineResult PlayNope(GameState state, string playerId, string nopeCardId)
    {
        if (state.Phase != GamePhase.ReactionWindowNope || state.PendingAction is null)
        {
            return EngineResult.Fail("Hiện không có hành động nào đang mở cửa sổ Nope.");
        }

        var player = state.Players.FirstOrDefault(p => p.PlayerId == playerId && p.IsAlive);
        if (player is null)
        {
            return EngineResult.Fail("Chỉ người chơi còn sống mới có thể đánh Nope.");
        }

        if (state.PendingAction.LastReactionActorPlayerId == playerId)
        {
            return EngineResult.Fail("Bạn không thể tự đánh Nope lên hành động mình vừa thực hiện.");
        }

        var nopeCard = player.Hand.FirstOrDefault(c => c.Id == nopeCardId && c.Type == CardType.Nope);
        if (nopeCard is null)
        {
            return EngineResult.Fail("Bạn không có lá Nope hợp lệ này trên tay.");
        }

        player.Hand.Remove(nopeCard);
        state.DiscardPile.Add(nopeCard);

        state.PendingAction.NopeCount++;
        state.PendingAction.LastReactionActorPlayerId = playerId;
        state.PendingAction.PassedNopePlayerIds.Clear();
        state.PendingAction.ReactionDeadlineUtc = _utcNow().Add(ReactionWindowDuration);

        var effectHint = state.PendingAction.NopeCount % 2 == 1
            ? "hành động sẽ bị HỦY"
            : "YUP! hành động được khôi phục";

        AppendEvent(
            state,
            "NOPE_PLAYED",
            $"{player.DisplayName} đánh Nope! (Lần #{state.PendingAction.NopeCount} — {effectHint}).",
            playerId);
        BumpVersion(state);
        return EngineResult.Ok(startOrResetReactionTimer: true);
    }

    public EngineResult PassNope(GameState state, string playerId)
    {
        if (state.Phase != GamePhase.ReactionWindowNope || state.PendingAction is null)
        {
            return EngineResult.Fail("Hiện không trong cửa sổ Nope.");
        }

        var player = state.Players.FirstOrDefault(p => p.PlayerId == playerId && p.IsAlive);
        if (player is null)
        {
            return EngineResult.Fail("Người chơi không hợp lệ.");
        }

        if (state.PendingAction.LastReactionActorPlayerId == playerId)
        {
            return EngineResult.Fail("Bạn không cần bỏ qua cho hành động của chính mình.");
        }

        state.PendingAction.PassedNopePlayerIds.Add(playerId);

        var allEligiblePassed = state.Players
            .Where(p => p.IsAlive && p.PlayerId != state.PendingAction.LastReactionActorPlayerId)
            .All(p => state.PendingAction.PassedNopePlayerIds.Contains(p.PlayerId));

        if (allEligiblePassed)
        {
            return ResolveReactionWindow(state);
        }

        BumpVersion(state);
        return EngineResult.Ok();
    }

    public EngineResult ResolveReactionWindow(GameState state)
    {
        if (state.Phase != GamePhase.ReactionWindowNope || state.PendingAction is null)
        {
            return EngineResult.Fail("Không có cửa sổ Nope nào cần giải quyết.");
        }

        var pending = state.PendingAction;
        pending.ReactionDeadlineUtc = null;

        // Odd Nope count cancels the pending action
        if (pending.NopeCount % 2 == 1)
        {
            AppendEvent(
                state,
                "ACTION_NOPED",
                $"Hành động {pending.Kind} đã bị vô hiệu hóa bởi Nope!",
                pending.ActorPlayerId);
            state.PendingAction = null;
            state.Phase = GamePhase.TurnActionWindow;
            BumpVersion(state);
            return EngineResult.Ok(cancelReactionTimer: true);
        }

        var actor = state.Players.First(p => p.PlayerId == pending.ActorPlayerId);

        switch (pending.Kind)
        {
            case PendingActionKind.Skip:
                state.PendingAction = null;
                state.Phase = GamePhase.TurnActionWindow;
                AppendEvent(state, "SKIP_RESOLVED", $"{actor.DisplayName} đã bỏ qua 1 lượt rút bài.", actor.PlayerId);
                ConsumeDrawTurnOrAdvance(state);
                break;

            case PendingActionKind.Attack:
                state.PendingAction = null;
                state.Phase = GamePhase.TurnActionWindow;
                var nextDraws = state.RemainingDrawsForCurrentTurn > 1
                    ? state.RemainingDrawsForCurrentTurn + 2
                    : 2;
                AdvanceToNextAlivePlayer(state, nextDraws);
                var victim = GetCurrentPlayer(state)!;
                AppendEvent(
                    state,
                    "ATTACK_RESOLVED",
                    $"{actor.DisplayName} tấn công! {victim.DisplayName} phải đi {nextDraws} lượt liên tiếp.",
                    actor.PlayerId);
                break;

            case PendingActionKind.Shuffle:
                ShuffleList(state.DrawPile);
                state.PendingAction = null;
                state.Phase = GamePhase.TurnActionWindow;
                AppendEvent(state, "SHUFFLE_RESOLVED", $"{actor.DisplayName} đã xào lại bộ bài rút.", actor.PlayerId);
                break;

            case PendingActionKind.SeeTheFuture:
                state.PeekPlayerId = actor.PlayerId;
                state.PeekCards = state.DrawPile.Take(3).ToList();
                state.PendingAction = null;
                state.Phase = GamePhase.TurnActionWindow;
                AppendEvent(
                    state,
                    "SEE_THE_FUTURE_RESOLVED",
                    $"{actor.DisplayName} đã nhìn trộm {state.PeekCards.Count} lá bài đầu tiên.",
                    actor.PlayerId);
                break;

            case PendingActionKind.SeeTheFuture5x:
                state.PeekPlayerId = actor.PlayerId;
                state.PeekCards = state.DrawPile.Take(5).ToList();
                state.PendingAction = null;
                state.Phase = GamePhase.TurnActionWindow;
                AppendEvent(
                    state,
                    "SEE_THE_FUTURE_5X_RESOLVED",
                    $"{actor.DisplayName} đã soi trước {state.PeekCards.Count} lá bài đầu tiên (5x)!",
                    actor.PlayerId);
                break;

            case PendingActionKind.Reverse:
                state.PendingAction = null;
                state.Phase = GamePhase.TurnActionWindow;
                state.TurnDirection = -state.TurnDirection;
                AppendEvent(
                    state,
                    "REVERSE_RESOLVED",
                    $"{actor.DisplayName} đã Đảo Chiều vòng đánh và bỏ qua lượt rút!",
                    actor.PlayerId);
                ConsumeDrawTurnOrAdvance(state);
                break;

            case PendingActionKind.SuperSkip:
                state.PendingAction = null;
                state.Phase = GamePhase.TurnActionWindow;
                state.RemainingDrawsForCurrentTurn = 1;
                AppendEvent(
                    state,
                    "SUPER_SKIP_RESOLVED",
                    $"{actor.DisplayName} dùng Super Skip — kết thúc toàn bộ lượt rút ngay lập tức!",
                    actor.PlayerId);
                ConsumeDrawTurnOrAdvance(state);
                break;

            case PendingActionKind.SwapTopAndBottom:
                state.PendingAction = null;
                state.Phase = GamePhase.TurnActionWindow;
                if (state.DrawPile.Count >= 2)
                {
                    (state.DrawPile[0], state.DrawPile[^1]) = (state.DrawPile[^1], state.DrawPile[0]);
                }
                AppendEvent(
                    state,
                    "SWAP_TOP_BOTTOM_RESOLVED",
                    $"{actor.DisplayName} đã hoán đổi lá trên cùng và lá dưới cùng của bộ bài!",
                    actor.PlayerId);
                break;

            case PendingActionKind.DrawFromTheBottom:
                state.PendingAction = null;
                state.Phase = GamePhase.TurnActionWindow;
                if (state.DrawPile.Count > 0)
                {
                    ClearPeek(state);
                    var bottomCard = state.DrawPile[^1];
                    state.DrawPile.RemoveAt(state.DrawPile.Count - 1);
                    AppendEvent(
                        state,
                        "DRAW_BOTTOM_RESOLVED",
                        $"{actor.DisplayName} rút lá dưới cùng của bộ bài (Draw From The Bottom).",
                        actor.PlayerId);
                    ResolveDrawnCard(state, actor, bottomCard);
                }
                break;

            case PendingActionKind.Favor:
                if (string.IsNullOrWhiteSpace(pending.TargetPlayerId))
                {
                    pending.IsWaitingForTargetSelection = true;
                    pending.IsWaitingForFavorCard = false;
                    state.Phase = GamePhase.PendingChoiceTarget;
                    AppendEvent(
                        state,
                        "TARGET_REQUIRED",
                        $"{actor.DisplayName} cần chọn người chơi để xin bài (Favor).",
                        actor.PlayerId);
                }
                else
                {
                    BeginFavorCardSelection(state, actor, pending.TargetPlayerId);
                }
                break;

            case PendingActionKind.TwoOfAKindSteal:
                if (string.IsNullOrWhiteSpace(pending.TargetPlayerId))
                {
                    pending.IsWaitingForTargetSelection = true;
                    pending.IsWaitingForFavorCard = false;
                    state.Phase = GamePhase.PendingChoiceTarget;
                    AppendEvent(
                        state,
                        "TARGET_REQUIRED",
                        $"{actor.DisplayName} cần chọn mục tiêu để cướp bài ngẫu nhiên.",
                        actor.PlayerId);
                }
                else
                {
                    ExecuteRandomSteal(state, actor, pending.TargetPlayerId);
                }
                break;

            case PendingActionKind.ThreeOfAKindDemand:
                pending.IsWaitingForThreeOfAKindChoice = true;
                state.Phase = GamePhase.PendingChoiceTarget;
                AppendEvent(
                    state,
                    "THREE_OF_A_KIND_CHOICE",
                    $"{actor.DisplayName} đang chọn đối thủ và gọi tên lá bài muốn cướp (Combo 3 lá).",
                    actor.PlayerId);
                break;

            case PendingActionKind.FiveDifferentPickDiscard:
                var eligibleDiscard = GetEligibleDiscardCards(state, pending);
                if (eligibleDiscard.Count == 0)
                {
                    state.PendingAction = null;
                    state.Phase = GamePhase.TurnActionWindow;
                    AppendEvent(
                        state,
                        "FIVE_DIFFERENT_EMPTY",
                        $"Chồng bài bỏ không có lá bài hợp lệ nào để {actor.DisplayName} lấy.",
                        actor.PlayerId);
                }
                else
                {
                    pending.IsWaitingForDiscardPick = true;
                    state.Phase = GamePhase.PendingChoiceTarget;
                    AppendEvent(
                        state,
                        "DISCARD_PICK_REQUIRED",
                        $"{actor.DisplayName} đang chọn lấy 1 lá bài từ chồng bài bỏ (Combo 5 lá).",
                        actor.PlayerId);
                }
                break;
        }

        BumpVersion(state);
        return EngineResult.Ok(cancelReactionTimer: true);
    }

    public EngineResult SelectTarget(GameState state, string actorPlayerId, string targetPlayerId)
    {
        if (state.Phase != GamePhase.PendingChoiceTarget ||
            state.PendingAction is null ||
            !state.PendingAction.IsWaitingForTargetSelection)
        {
            return EngineResult.Fail("Hiện không phải bước chọn mục tiêu.");
        }

        if (state.PendingAction.ActorPlayerId != actorPlayerId)
        {
            return EngineResult.Fail("Bạn không phải người được chọn mục tiêu.");
        }

        var targetError = ValidateTarget(state, actorPlayerId, targetPlayerId);
        if (targetError is not null)
        {
            return EngineResult.Fail(targetError);
        }

        var actor = state.Players.First(p => p.PlayerId == actorPlayerId);
        state.PendingAction.TargetPlayerId = targetPlayerId;

        if (state.PendingAction.Kind == PendingActionKind.TwoOfAKindSteal)
        {
            ExecuteRandomSteal(state, actor, targetPlayerId);
        }
        else if (state.PendingAction.Kind == PendingActionKind.Favor)
        {
            BeginFavorCardSelection(state, actor, targetPlayerId);
        }

        BumpVersion(state);
        return EngineResult.Ok();
    }

    public EngineResult GiveFavorCard(GameState state, string targetPlayerId, string cardId)
    {
        if (state.Phase != GamePhase.PendingChoiceTarget ||
            state.PendingAction is null ||
            !state.PendingAction.IsWaitingForFavorCard)
        {
            return EngineResult.Fail("Hiện không có yêu cầu giao bài Favor.");
        }

        if (state.PendingAction.TargetPlayerId != targetPlayerId)
        {
            return EngineResult.Fail("Bạn không phải người bị yêu cầu đưa bài.");
        }

        var target = state.Players.First(p => p.PlayerId == targetPlayerId);
        var actor = state.Players.First(p => p.PlayerId == state.PendingAction.ActorPlayerId);

        var card = target.Hand.FirstOrDefault(c => c.Id == cardId);
        if (card is null)
        {
            return EngineResult.Fail("Lá bài không tồn tại trên tay bạn.");
        }

        target.Hand.Remove(card);
        actor.Hand.Add(card);

        state.PendingAction = null;
        state.Phase = GamePhase.TurnActionWindow;

        AppendEvent(
            state,
            "FAVOR_COMPLETED",
            $"{target.DisplayName} đã đưa 1 lá bài cho {actor.DisplayName}.",
            targetPlayerId);

        CheckHandBombTrigger(state, actor);
        if (state.Phase == GamePhase.TurnActionWindow)
        {
            CheckHandBombTrigger(state, target);
        }

        BumpVersion(state);
        return EngineResult.Ok();
    }

    public EngineResult ResolveThreeOfAKind(
        GameState state,
        string actorPlayerId,
        string targetPlayerId,
        CardType requestedCardType)
    {
        if (state.Phase != GamePhase.PendingChoiceTarget ||
            state.PendingAction is null ||
            !state.PendingAction.IsWaitingForThreeOfAKindChoice)
        {
            return EngineResult.Fail("Hiện không phải bước chọn bài cho Combo 3 lá.");
        }

        if (state.PendingAction.ActorPlayerId != actorPlayerId)
        {
            return EngineResult.Fail("Bạn không phải người thực hiện Combo 3 lá.");
        }

        if (requestedCardType == CardType.ExplodingKitten)
        {
            return EngineResult.Fail("Không thể yêu cầu lá Mèo Nổ.");
        }

        var targetError = ValidateTarget(state, actorPlayerId, targetPlayerId);
        if (targetError is not null)
        {
            return EngineResult.Fail(targetError);
        }

        var actor = state.Players.First(p => p.PlayerId == actorPlayerId);
        var target = state.Players.First(p => p.PlayerId == targetPlayerId);

        var matchedCard = target.Hand.FirstOrDefault(c => c.Type == requestedCardType);
        state.PendingAction = null;
        state.Phase = GamePhase.TurnActionWindow;

        var requestedName = CardCatalog.GetDisplayName(requestedCardType);
        if (matchedCard is not null)
        {
            target.Hand.Remove(matchedCard);
            actor.Hand.Add(matchedCard);
            AppendEvent(
                state,
                "THREE_OF_A_KIND_HIT",
                $"{actor.DisplayName} đoán đúng! Cướp được 1 lá {requestedName} từ tay {target.DisplayName}.",
                actorPlayerId);

            CheckHandBombTrigger(state, actor);
            if (state.Phase == GamePhase.TurnActionWindow)
            {
                CheckHandBombTrigger(state, target);
            }
        }
        else
        {
            AppendEvent(
                state,
                "THREE_OF_A_KIND_MISS",
                $"{target.DisplayName} không có lá {requestedName} nào. {actor.DisplayName} đoán hụt!",
                actorPlayerId);
        }

        BumpVersion(state);
        return EngineResult.Ok();
    }

    public EngineResult PickDiscardCard(GameState state, string actorPlayerId, string cardId)
    {
        if (state.Phase != GamePhase.PendingChoiceTarget ||
            state.PendingAction is null ||
            !state.PendingAction.IsWaitingForDiscardPick)
        {
            return EngineResult.Fail("Hiện không phải bước chọn bài từ chồng bài bỏ.");
        }

        if (state.PendingAction.ActorPlayerId != actorPlayerId)
        {
            return EngineResult.Fail("Bạn không phải người thực hiện Combo 5 lá.");
        }

        var eligible = GetEligibleDiscardCards(state, state.PendingAction);
        var chosen = eligible.FirstOrDefault(c => c.Id == cardId);
        if (chosen is null)
        {
            return EngineResult.Fail("Lá bài không hợp lệ hoặc không có trong chồng bài bỏ.");
        }

        var actor = state.Players.First(p => p.PlayerId == actorPlayerId);
        state.DiscardPile.Remove(chosen);
        actor.Hand.Add(chosen);

        state.PendingAction = null;
        state.Phase = GamePhase.TurnActionWindow;

        AppendEvent(
            state,
            "DISCARD_PICKED",
            $"{actor.DisplayName} đã lấy lại 1 lá {CardCatalog.GetDisplayName(chosen.Type)} từ chồng bài bỏ!",
            actorPlayerId);
        BumpVersion(state);
        return EngineResult.Ok();
    }

    public static List<Card> GetEligibleDiscardCards(GameState state, PendingAction pending)
    {
        var playedIds = pending.PlayedCards.Select(c => c.Id).ToHashSet();
        return state.DiscardPile
            .Where(c => c.Type != CardType.ExplodingKitten && !playedIds.Contains(c.Id))
            .ToList();
    }

    public EngineResult DrawCard(GameState state, string playerId)
    {
        if (state.Phase != GamePhase.TurnActionWindow)
        {
            return EngineResult.Fail("Hiện không thể rút bài.");
        }

        var currentPlayer = GetCurrentPlayer(state);
        if (currentPlayer is null || currentPlayer.PlayerId != playerId || !currentPlayer.IsAlive)
        {
            return EngineResult.Fail("Chưa tới lượt rút bài của bạn.");
        }

        if (state.DrawPile.Count == 0)
        {
            return EngineResult.Fail("Bộ bài rút đã hết.");
        }

        ClearPeek(state);

        var drawn = state.DrawPile[0];
        state.DrawPile.RemoveAt(0);

        ResolveDrawnCard(state, currentPlayer, drawn);
        BumpVersion(state);
        return EngineResult.Ok();
    }

    private void ResolveDrawnCard(GameState state, PlayerState currentPlayer, Card drawn)
    {
        if (drawn.Type == CardType.ImplodingKitten)
        {
            if (!state.ImplodingKittenFaceUp)
            {
                state.ImplodingKittenFaceUp = true;
                state.PendingExplodingKitten = drawn;
                state.DefusingPlayerId = currentPlayer.PlayerId;
                state.Phase = GamePhase.PendingChoiceDefuse;
                AppendEvent(
                    state,
                    "IMPLODING_FLIPPED",
                    $"☢️ {currentPlayer.DisplayName} rút trúng Imploding Kitten (úp) — lật ngửa lên và chọn vị trí nhét lại! Người rút sau sẽ NỔ KHÔNG THỂ GỠ!",
                    currentPlayer.PlayerId);
                return;
            }

            // Face-up Imploding Kitten: UNBLOCKABLE explosion!
            EliminatePlayer(
                state,
                currentPlayer,
                drawn,
                $"☢️ BÙM! {currentPlayer.DisplayName} rút trúng Imploding Kitten ĐANG NGỬA — không thể dùng Defuse, bị loại ngay lập tức!");
            return;
        }

        if (drawn.Type == CardType.ExplodingKitten)
        {
            // Streaking Kitten protects 1 Exploding Kitten safely in hand!
            var hasStreaking = currentPlayer.Hand.Any(c => c.Type == CardType.StreakingKitten);
            var alreadyHoldingBomb = currentPlayer.Hand.Any(c => c.Type == CardType.ExplodingKitten);
            if (hasStreaking && !alreadyHoldingBomb)
            {
                currentPlayer.Hand.Add(drawn);
                AppendEvent(
                    state,
                    "STREAKING_SAVED",
                    $"🏃‍♂️ {currentPlayer.DisplayName} rút trúng Mèo Nổ nhưng đang có Streaking Kitten nên bí mật cầm bom trên tay an toàn!",
                    currentPlayer.PlayerId);
                ConsumeDrawTurnOrAdvance(state);
                return;
            }

            var defuse = currentPlayer.Hand.FirstOrDefault(c => c.Type == CardType.Defuse);
            if (defuse is not null)
            {
                currentPlayer.Hand.Remove(defuse);
                state.DiscardPile.Add(defuse);
                state.PendingExplodingKitten = drawn;
                state.DefusingPlayerId = currentPlayer.PlayerId;
                state.Phase = GamePhase.PendingChoiceDefuse;

                AppendEvent(
                    state,
                    "EXPLODING_DEFUSED",
                    $"{currentPlayer.DisplayName} rút trúng Mèo Nổ nhưng đã dùng Defuse! Đang chọn vị trí đặt lại bom...",
                    currentPlayer.PlayerId);
                return;
            }

            EliminatePlayer(
                state,
                currentPlayer,
                drawn,
                $"BÙM! {currentPlayer.DisplayName} rút trúng Mèo Nổ và không có Defuse — đã bị loại!");
            return;
        }

        currentPlayer.Hand.Add(drawn);
        AppendEvent(
            state,
            "CARD_DRAWN",
            $"{currentPlayer.DisplayName} đã rút 1 lá bài an toàn.",
            currentPlayer.PlayerId);

        ConsumeDrawTurnOrAdvance(state);
    }

    private void EliminatePlayer(GameState state, PlayerState currentPlayer, Card bombCard, string message)
    {
        currentPlayer.IsAlive = false;
        state.DiscardPile.Add(bombCard);
        state.DiscardPile.AddRange(currentPlayer.Hand);
        currentPlayer.Hand.Clear();
        state.Phase = GamePhase.PlayerEliminated;

        AppendEvent(state, "PLAYER_ELIMINATED", message, currentPlayer.PlayerId);

        var alivePlayers = state.Players.Where(p => p.IsAlive).ToList();
        if (alivePlayers.Count <= 1)
        {
            state.WinnerPlayerId = alivePlayers.FirstOrDefault()?.PlayerId;
            state.Phase = GamePhase.GameOver;
            var winnerName = alivePlayers.FirstOrDefault()?.DisplayName ?? "Không xác định";
            AppendEvent(
                state,
                "GAME_OVER",
                $"Trò chơi kết thúc! Người chiến thắng là {winnerName}!",
                state.WinnerPlayerId);
        }
        else
        {
            AdvanceToNextAlivePlayer(state, 1);
            state.Phase = GamePhase.TurnActionWindow;
        }
    }

    public EngineResult ReinsertExplodingKitten(GameState state, string playerId, int insertIndex)
    {
        if (state.Phase != GamePhase.PendingChoiceDefuse || state.PendingExplodingKitten is null)
        {
            return EngineResult.Fail("Hiện không có Mèo Nổ nào cần đặt lại.");
        }

        if (state.DefusingPlayerId != playerId)
        {
            return EngineResult.Fail("Bạn không phải người đang gỡ bom.");
        }

        if (insertIndex < 0 || insertIndex > state.DrawPile.Count)
        {
            return EngineResult.Fail($"Vị trí đặt bom phải nằm trong khoảng 0 đến {state.DrawPile.Count}.");
        }

        state.DrawPile.Insert(insertIndex, state.PendingExplodingKitten);
        state.PendingExplodingKitten = null;
        state.DefusingPlayerId = null;
        state.Phase = GamePhase.TurnActionWindow;

        var player = state.Players.First(p => p.PlayerId == playerId);
        AppendEvent(
            state,
            "BOMB_REINSERTED",
            $"{player.DisplayName} đã bí mật nhét lại Mèo Nổ vào bộ bài.",
            playerId);

        ConsumeDrawTurnOrAdvance(state);
        BumpVersion(state);
        return EngineResult.Ok();
    }

    public EngineResult RestartGame(GameState state, string requesterPlayerId)
    {
        if (state.Phase != GamePhase.GameOver)
        {
            return EngineResult.Fail("Chỉ có thể khởi động lại khi ván chơi đã kết thúc.");
        }

        var host = state.Players.FirstOrDefault(p => p.PlayerId == requesterPlayerId);
        if (host is null || !host.IsHost)
        {
            return EngineResult.Fail("Chỉ chủ phòng mới có quyền tạo ván mới.");
        }

        state.DrawPile.Clear();
        state.DiscardPile.Clear();
        state.PendingAction = null;
        state.PendingExplodingKitten = null;
        state.DefusingPlayerId = null;
        state.PeekPlayerId = null;
        state.PeekCards.Clear();
        state.WinnerPlayerId = null;
        state.CurrentTurnPlayerIndex = 0;
        state.RemainingDrawsForCurrentTurn = 1;
        state.Phase = GamePhase.WaitingForPlayers;

        foreach (var player in state.Players)
        {
            player.IsAlive = true;
            player.Hand.Clear();
        }

        AppendEvent(state, "GAME_RESET", $"{host.DisplayName} đã đưa phòng về sảnh chờ cho ván mới.", requesterPlayerId);
        BumpVersion(state);
        return EngineResult.Ok();
    }

    private void BeginFavorCardSelection(GameState state, PlayerState actor, string targetPlayerId)
    {
        var target = state.Players.First(p => p.PlayerId == targetPlayerId);
        if (target.Hand.Count == 0)
        {
            state.PendingAction = null;
            state.Phase = GamePhase.TurnActionWindow;
            AppendEvent(
                state,
                "FAVOR_EMPTY",
                $"{target.DisplayName} không còn lá bài nào trên tay để đưa cho {actor.DisplayName}.",
                actor.PlayerId);
            return;
        }

        state.PendingAction!.IsWaitingForTargetSelection = false;
        state.PendingAction.IsWaitingForFavorCard = true;
        state.Phase = GamePhase.PendingChoiceTarget;

        AppendEvent(
            state,
            "FAVOR_WAITING_CARD",
            $"{target.DisplayName} đang chọn 1 lá bài để đưa cho {actor.DisplayName}.",
            target.PlayerId);
    }

    private void ExecuteRandomSteal(GameState state, PlayerState actor, string targetPlayerId)
    {
        var target = state.Players.First(p => p.PlayerId == targetPlayerId);
        state.PendingAction = null;
        state.Phase = GamePhase.TurnActionWindow;

        if (target.Hand.Count == 0)
        {
            AppendEvent(
                state,
                "STEAL_EMPTY",
                $"{target.DisplayName} không còn bài trên tay để {actor.DisplayName} cướp.",
                actor.PlayerId);
            return;
        }

        var stealIndex = _random.Next(target.Hand.Count);
        var stolenCard = target.Hand[stealIndex];
        target.Hand.RemoveAt(stealIndex);
        actor.Hand.Add(stolenCard);

        AppendEvent(
            state,
            "STEAL_COMPLETED",
            $"{actor.DisplayName} đã cướp ngẫu nhiên 1 lá bài từ tay {target.DisplayName}!",
            actor.PlayerId);

        CheckHandBombTrigger(state, actor);
        if (state.Phase == GamePhase.TurnActionWindow)
        {
            CheckHandBombTrigger(state, target);
        }
    }

    private void CheckHandBombTrigger(GameState state, PlayerState player)
    {
        if (!player.IsAlive) return;
        var bombCount = player.Hand.Count(c => c.Type == CardType.ExplodingKitten);
        if (bombCount == 0) return;

        var streakingCount = player.Hand.Count(c => c.Type == CardType.StreakingKitten);
        if (bombCount <= streakingCount) return;

        // Player holds an unprotected Exploding Kitten! Trigger Defuse or Elimination immediately.
        var bomb = player.Hand.First(c => c.Type == CardType.ExplodingKitten);
        player.Hand.Remove(bomb);

        var defuse = player.Hand.FirstOrDefault(c => c.Type == CardType.Defuse);
        if (defuse is not null)
        {
            player.Hand.Remove(defuse);
            state.DiscardPile.Add(defuse);
            state.PendingExplodingKitten = bomb;
            state.DefusingPlayerId = player.PlayerId;
            state.Phase = GamePhase.PendingChoiceDefuse;
            AppendEvent(
                state,
                "BOMB_DEFUSED",
                $"💣 {player.DisplayName} dính Mèo Nổ không có Streaking Kitten bảo vệ — tự động dùng Defuse gỡ bom! Chọn vị trí đặt lại vào bộ bài.",
                player.PlayerId);
        }
        else
        {
            EliminatePlayer(
                state,
                player,
                bomb,
                $"💥 BÙM! {player.DisplayName} cầm Mèo Nổ không có Streaking Kitten hay Defuse và đã phát nổ!");
        }
    }

    private void ConsumeDrawTurnOrAdvance(GameState state)
    {
        state.RemainingDrawsForCurrentTurn--;
        if (state.RemainingDrawsForCurrentTurn <= 0)
        {
            AdvanceToNextAlivePlayer(state, 1);
        }
    }

    private void AdvanceToNextAlivePlayer(GameState state, int drawsForNextPlayer)
    {
        var count = state.Players.Count;
        var dir = state.TurnDirection == -1 ? -1 : 1;
        for (var offset = 1; offset <= count; offset++)
        {
            var nextIndex = ((state.CurrentTurnPlayerIndex + offset * dir) % count + count) % count;
            if (state.Players[nextIndex].IsAlive)
            {
                state.CurrentTurnPlayerIndex = nextIndex;
                state.RemainingDrawsForCurrentTurn = drawsForNextPlayer;
                return;
            }
        }
    }

    private static PlayerState? GetCurrentPlayer(GameState state)
    {
        if (state.Players.Count == 0 ||
            state.CurrentTurnPlayerIndex < 0 ||
            state.CurrentTurnPlayerIndex >= state.Players.Count)
        {
            return null;
        }

        return state.Players[state.CurrentTurnPlayerIndex];
    }

    private static string? ValidateTarget(GameState state, string actorPlayerId, string targetPlayerId)
    {
        if (actorPlayerId == targetPlayerId)
        {
            return "Không thể tự chọn chính mình làm mục tiêu.";
        }

        var target = state.Players.FirstOrDefault(p => p.PlayerId == targetPlayerId);
        if (target is null || !target.IsAlive)
        {
            return "Mục tiêu không tồn tại hoặc đã bị loại.";
        }

        return null;
    }

    private static bool AreMatchingComboCards(List<Card> cards)
    {
        var nonFeralTypes = cards
            .Where(c => c.Type != CardType.FeralCat)
            .Select(c => c.Type)
            .Distinct()
            .ToList();
        return nonFeralTypes.Count <= 1;
    }

    private static bool IsPlayableSingleAction(CardType type) => type is
        CardType.Skip or
        CardType.Attack or
        CardType.Shuffle or
        CardType.SeeTheFuture or
        CardType.Favor or
        CardType.Reverse or
        CardType.DrawFromTheBottom or
        CardType.SuperSkip or
        CardType.SwapTopAndBottom or
        CardType.SeeTheFuture5x;

    private static void ClearPeek(GameState state)
    {
        state.PeekPlayerId = null;
        state.PeekCards.Clear();
    }

    private static Card CreateCard(GameState state, CardType type)
    {
        var id = $"c-{state.NextCardSeq++}";
        return new Card(id, type);
    }

    private static void AddCards(GameState state, List<Card> list, CardType type, int count)
    {
        for (var i = 0; i < count; i++)
        {
            list.Add(CreateCard(state, type));
        }
    }

    private void ShuffleList<T>(List<T> list)
    {
        for (var i = list.Count - 1; i > 0; i--)
        {
            var j = _random.Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    private void AppendEvent(GameState state, string type, string message, string? actorPlayerId = null)
    {
        state.EventLog.Add(new GameEvent(state.NextEventSeq++, _utcNow(), type, message, actorPlayerId));
        if (state.EventLog.Count > MaxEventLogEntries)
        {
            state.EventLog.RemoveRange(0, state.EventLog.Count - MaxEventLogEntries);
        }
    }

    private static void BumpVersion(GameState state)
    {
        state.StateVersion++;
    }

    private static string NormalizeDisplayName(string name)
    {
        var trimmed = (name ?? string.Empty).Trim();
        return trimmed.Length > 24 ? trimmed[..24] : trimmed;
    }
}

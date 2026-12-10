using BoardGame.Engine.Models;

namespace BoardGame.Engine.Nana;

public sealed class NanaEngine
{
    public const int MinPlayers = 3;
    public const int MaxPlayers = 6;
    public const int MaxEventLogEntries = 45;
    public static readonly TimeSpan MismatchRevealDuration = TimeSpan.FromMilliseconds(1800);

    private readonly IRandomProvider _random;
    private readonly Func<DateTimeOffset> _utcNow;

    public NanaEngine(
        IRandomProvider? random = null,
        Func<DateTimeOffset>? utcNow = null)
    {
        _random = random ?? new SystemRandomProvider();
        _utcNow = utcNow ?? (() => DateTimeOffset.UtcNow);
    }

    public NanaGameState CreateRoom(
        string roomCode,
        string hostPlayerId,
        string hostDisplayName,
        string reconnectToken)
    {
        var name = NormalizeName(hostDisplayName);
        var state = new NanaGameState
        {
            RoomCode = roomCode.Trim().ToUpperInvariant(),
            StateVersion = 1,
            Phase = NanaPhase.WaitingForPlayers,
            Players =
            [
                new NanaPlayerState
                {
                    PlayerId = hostPlayerId,
                    DisplayName = name,
                    ReconnectToken = reconnectToken,
                    IsHost = true,
                    IsConnected = true
                }
            ]
        };

        AppendEvent(state, "ROOM_CREATED", $"{name} đã tạo phòng Nana (Trio) {state.RoomCode}.", hostPlayerId);
        return state;
    }

    public EngineResult JoinRoom(
        NanaGameState state,
        string playerId,
        string displayName,
        string reconnectToken)
    {
        if (state.Phase != NanaPhase.WaitingForPlayers)
        {
            return EngineResult.Fail("Phòng Nana đã bắt đầu, không thể vào thêm.");
        }

        if (state.Players.Count >= MaxPlayers)
        {
            return EngineResult.Fail($"Phòng Nana tối đa {MaxPlayers} người chơi.");
        }

        var name = NormalizeName(displayName);
        if (string.IsNullOrWhiteSpace(name)) return EngineResult.Fail("Tên không được để trống.");
        if (state.Players.Any(p => p.PlayerId == playerId)) return EngineResult.Fail("Người chơi đã ở trong phòng.");

        state.Players.Add(new NanaPlayerState
        {
            PlayerId = playerId,
            DisplayName = name,
            ReconnectToken = reconnectToken,
            IsHost = false,
            IsConnected = true
        });

        AppendEvent(state, "PLAYER_JOINED", $"{name} đã vào phòng Nana.", playerId);
        BumpVersion(state);
        return EngineResult.Ok();
    }

    public EngineResult AddBot(NanaGameState state, string requesterPlayerId)
    {
        if (state.Phase != NanaPhase.WaitingForPlayers) return EngineResult.Fail("Chỉ thêm máy ở phòng chờ.");
        var host = state.Players.FirstOrDefault(p => p.PlayerId == requesterPlayerId);
        if (host is null || !host.IsHost) return EngineResult.Fail("Chỉ chủ phòng mới có quyền thêm máy.");
        if (state.Players.Count >= MaxPlayers) return EngineResult.Fail($"Phòng đã đủ tối đa {MaxPlayers} người chơi.");

        var num = 1;
        while (state.Players.Any(p => p.DisplayName == $"Nana Máy {num}")) num++;

        var botId = $"nabot-{Guid.NewGuid():N}"[..10];
        var botName = $"Nana Máy {num}";
        state.Players.Add(new NanaPlayerState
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

    public EngineResult RemoveBot(NanaGameState state, string requesterPlayerId, string botPlayerId)
    {
        if (state.Phase != NanaPhase.WaitingForPlayers) return EngineResult.Fail("Chỉ xóa máy ở phòng chờ.");
        var host = state.Players.FirstOrDefault(p => p.PlayerId == requesterPlayerId);
        if (host is null || !host.IsHost) return EngineResult.Fail("Chỉ chủ phòng mới có quyền xóa máy.");

        var bot = state.Players.FirstOrDefault(p => p.PlayerId == botPlayerId && p.IsBot);
        if (bot is null) return EngineResult.Fail("Không tìm thấy máy này.");

        state.Players.Remove(bot);
        AppendEvent(state, "BOT_REMOVED", $"Đã xóa {bot.DisplayName} khỏi phòng.", requesterPlayerId);
        BumpVersion(state);
        return EngineResult.Ok();
    }

    public EngineResult SetConnectionStatus(NanaGameState state, string playerId, bool isConnected)
    {
        var p = state.Players.FirstOrDefault(x => x.PlayerId == playerId);
        if (p is null) return EngineResult.Fail("Không tìm thấy người chơi.");
        if (p.IsConnected == isConnected) return EngineResult.Ok();
        p.IsConnected = isConnected;
        BumpVersion(state);
        return EngineResult.Ok();
    }

    public EngineResult StartGame(NanaGameState state, string requesterPlayerId)
    {
        if (state.Phase != NanaPhase.WaitingForPlayers) return EngineResult.Fail("Ván Nana đang diễn ra.");
        var host = state.Players.FirstOrDefault(p => p.PlayerId == requesterPlayerId);
        if (host is null || !host.IsHost) return EngineResult.Fail("Chỉ chủ phòng mới có quyền bắt đầu.");
        if (state.Players.Count < MinPlayers || state.Players.Count > MaxPlayers)
        {
            return EngineResult.Fail($"Nana (Trio) cần từ {MinPlayers} đến {MaxPlayers} người chơi.");
        }

        // Build 36-card deck: 1..12, 3 copies each
        var deck = new List<NanaCard>(36);
        for (var num = 1; num <= 12; num++)
        {
            for (var copy = 0; copy < 3; copy++)
            {
                deck.Add(new NanaCard($"na-{state.NextCardSeq++}", num));
            }
        }
        ShuffleList(deck);

        var cardsPerPlayer = state.Players.Count switch
        {
            3 => 9,
            4 => 7,
            5 => 6,
            _ => 5
        };

        var cursor = 0;
        foreach (var p in state.Players)
        {
            p.Hand = deck.Skip(cursor).Take(cardsPerPlayer).OrderBy(c => c.Number).ToList();
            p.CollectedTrios.Clear();
            cursor += cardsPerPlayer;
        }

        state.CenterSlots.Clear();
        var slotIdx = 0;
        while (cursor < deck.Count)
        {
            state.CenterSlots.Add(new NanaCenterSlot { SlotIndex = slotIdx++, Card = deck[cursor++] });
        }

        state.RevealedThisTurn.Clear();
        state.CurrentTurnPlayerIndex = 0;
        state.WinnerPlayerId = null;
        state.WinReason = null;
        state.Phase = NanaPhase.Playing;

        AppendEvent(
            state,
            "GAME_STARTED",
            $"🍀 Ván Nana bắt đầu với {state.Players.Count} người chơi ({cardsPerPlayer} lá/người, {state.CenterSlots.Count} lá úp giữa bàn)!",
            requesterPlayerId);
        BumpVersion(state);
        return EngineResult.Ok();
    }

    public EngineResult RevealCenter(NanaGameState state, string playerId, int slotIndex)
    {
        if (state.Phase != NanaPhase.Playing) return EngineResult.Fail("Hiện chưa thể lật bài.");
        var actor = GetCurrentPlayer(state);
        if (actor is null || actor.PlayerId != playerId) return EngineResult.Fail("Chưa tới lượt của bạn.");

        var slot = state.CenterSlots.FirstOrDefault(s => s.SlotIndex == slotIndex);
        if (slot is null || slot.Card is null) return EngineResult.Fail("Ô bài giữa bàn này đã trống.");

        if (state.RevealedThisTurn.Any(r => r.SourceType == "Center" && r.CenterSlotIndex == slotIndex))
        {
            return EngineResult.Fail("Lá bài này đã được lật trong lượt hiện tại.");
        }

        var revealed = new NanaRevealedCard
        {
            Card = slot.Card,
            SourceType = "Center",
            CenterSlotIndex = slotIndex
        };

        AppendEvent(state, "REVEAL_CENTER", $"{actor.DisplayName} lật ô #{slotIndex + 1} giữa bàn → số {slot.Card.Number}!", playerId);
        return ProcessRevealedCard(state, actor, revealed);
    }

    public EngineResult RevealPlayerExtreme(
        NanaGameState state,
        string playerId,
        string targetPlayerId,
        bool highest)
    {
        if (state.Phase != NanaPhase.Playing) return EngineResult.Fail("Hiện chưa thể lật bài.");
        var actor = GetCurrentPlayer(state);
        if (actor is null || actor.PlayerId != playerId) return EngineResult.Fail("Chưa tới lượt của bạn.");

        var target = state.Players.FirstOrDefault(p => p.PlayerId == targetPlayerId);
        if (target is null) return EngineResult.Fail("Không tìm thấy người chơi mục tiêu.");

        var revealedIds = state.RevealedThisTurn.Select(r => r.Card.Id).ToHashSet();
        var unrevealed = target.Hand.Where(c => !revealedIds.Contains(c.Id)).ToList();
        if (unrevealed.Count == 0)
        {
            return EngineResult.Fail($"{target.DisplayName} không còn lá bài úp nào trên tay.");
        }

        var card = highest ? unrevealed[^1] : unrevealed[0];
        var revealed = new NanaRevealedCard
        {
            Card = card,
            SourceType = "Player",
            SourcePlayerId = target.PlayerId,
            WasHighest = highest
        };

        var sideLabel = highest ? "lớn nhất" : "nhỏ nhất";
        var targetLabel = target.PlayerId == actor.PlayerId ? "của chính mình" : $"của {target.DisplayName}";
        AppendEvent(state, "REVEAL_PLAYER", $"{actor.DisplayName} lật lá {sideLabel} {targetLabel} → số {card.Number}!", playerId);
        return ProcessRevealedCard(state, actor, revealed);
    }

    public EngineResult ResolveMismatchPause(NanaGameState state)
    {
        if (state.Phase != NanaPhase.MismatchPause) return EngineResult.Fail("Không có trạng thái lệch số cần đóng.");

        state.RevealedThisTurn.Clear();
        state.Phase = NanaPhase.Playing;
        state.CurrentTurnPlayerIndex = (state.CurrentTurnPlayerIndex + 1) % state.Players.Count;
        BumpVersion(state);
        return EngineResult.Ok();
    }

    public EngineResult RestartGame(NanaGameState state, string requesterPlayerId)
    {
        if (state.Phase != NanaPhase.GameOver) return EngineResult.Fail("Ván đấu chưa kết thúc.");
        var host = state.Players.FirstOrDefault(p => p.PlayerId == requesterPlayerId);
        if (host is null || !host.IsHost) return EngineResult.Fail("Chỉ chủ phòng mới có quyền tạo ván mới.");

        state.Phase = NanaPhase.WaitingForPlayers;
        state.CenterSlots.Clear();
        state.RevealedThisTurn.Clear();
        state.WinnerPlayerId = null;
        state.WinReason = null;
        state.CurrentTurnPlayerIndex = 0;
        foreach (var p in state.Players)
        {
            p.Hand.Clear();
            p.CollectedTrios.Clear();
        }

        AppendEvent(state, "GAME_RESET", $"{host.DisplayName} đã đưa phòng Nana về sảnh chờ.", requesterPlayerId);
        BumpVersion(state);
        return EngineResult.Ok();
    }

    private EngineResult ProcessRevealedCard(NanaGameState state, NanaPlayerState actor, NanaRevealedCard revealed)
    {
        state.RevealedThisTurn.Add(revealed);

        if (state.RevealedThisTurn.Count == 1)
        {
            BumpVersion(state);
            return EngineResult.Ok();
        }

        var firstNumber = state.RevealedThisTurn[0].Card.Number;
        if (revealed.Card.Number != firstNumber)
        {
            // Mismatch! Hold cards face-up briefly so everyone can memorize before flipping back
            state.Phase = NanaPhase.MismatchPause;
            AppendEvent(
                state,
                "MISMATCH",
                $"❌ Không khớp ({firstNumber} ≠ {revealed.Card.Number})! Úp bài lại và chuyển lượt.",
                actor.PlayerId);
            BumpVersion(state);
            return EngineResult.Ok(startOrResetReactionTimer: true);
        }

        if (state.RevealedThisTurn.Count < 3)
        {
            AppendEvent(state, "PAIR_MATCH", $"✨ Khớp 2 lá số {firstNumber}! Tìm nốt lá thứ 3 nào!", actor.PlayerId);
            BumpVersion(state);
            return EngineResult.Ok();
        }

        // 3 matching cards -> TRIO SCORED!
        foreach (var rev in state.RevealedThisTurn)
        {
            if (rev.SourceType == "Center" && rev.CenterSlotIndex is { } idx)
            {
                var slot = state.CenterSlots.FirstOrDefault(s => s.SlotIndex == idx);
                if (slot is not null) slot.Card = null;
            }
            else if (rev.SourceType == "Player" && rev.SourcePlayerId is { } pid)
            {
                var owner = state.Players.FirstOrDefault(p => p.PlayerId == pid);
                owner?.Hand.RemoveAll(c => c.Id == rev.Card.Id);
            }
        }

        actor.CollectedTrios.Add(firstNumber);
        state.RevealedThisTurn.Clear();
        AppendEvent(state, "TRIO_SCORED", $"🎉 {actor.DisplayName} gom thành công bộ 3 số {firstNumber}!", actor.PlayerId);

        var winReason = CheckWinCondition(actor.CollectedTrios);
        if (winReason is not null)
        {
            state.WinnerPlayerId = actor.PlayerId;
            state.WinReason = winReason;
            state.Phase = NanaPhase.GameOver;
            AppendEvent(state, "GAME_OVER", $"🏆 {actor.DisplayName} CHIẾN THẮNG! ({winReason})", actor.PlayerId);
            BumpVersion(state);
            return EngineResult.Ok();
        }

        state.CurrentTurnPlayerIndex = (state.CurrentTurnPlayerIndex + 1) % state.Players.Count;
        BumpVersion(state);
        return EngineResult.Ok();
    }

    public static string? CheckWinCondition(IReadOnlyList<int> trios)
    {
        if (trios.Contains(7))
        {
            return "Gom được bộ 3 số 7 huyền thoại!";
        }

        if (trios.Count >= 3)
        {
            return $"Gom đủ 3 bộ Trio ({string.Join(", ", trios)})!";
        }

        // Official Nana rule: 2 Trios whose sum or difference equals 7!
        for (var i = 0; i < trios.Count; i++)
        {
            for (var j = i + 1; j < trios.Count; j++)
            {
                var a = trios[i];
                var b = trios[j];
                if (a + b == 7 || Math.Abs(a - b) == 7)
                {
                    return $"Gom được 2 bộ kết nối tạo thành số 7 ({a} & {b})!";
                }
            }
        }

        return null;
    }

    private static NanaPlayerState? GetCurrentPlayer(NanaGameState state)
    {
        if (state.Players.Count == 0 ||
            state.CurrentTurnPlayerIndex < 0 ||
            state.CurrentTurnPlayerIndex >= state.Players.Count)
        {
            return null;
        }
        return state.Players[state.CurrentTurnPlayerIndex];
    }

    private void ShuffleList<T>(List<T> list)
    {
        for (var i = list.Count - 1; i > 0; i--)
        {
            var j = _random.Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    private void AppendEvent(NanaGameState state, string type, string message, string? actorPlayerId = null)
    {
        state.EventLog.Add(new GameEvent(state.NextEventSeq++, _utcNow(), type, message, actorPlayerId));
        if (state.EventLog.Count > MaxEventLogEntries)
        {
            state.EventLog.RemoveRange(0, state.EventLog.Count - MaxEventLogEntries);
        }
    }

    private static void BumpVersion(NanaGameState state) => state.StateVersion++;

    private static string NormalizeName(string name)
    {
        var trimmed = (name ?? string.Empty).Trim();
        return trimmed.Length > 24 ? trimmed[..24] : trimmed;
    }
}

using System.Text.Json.Serialization;

namespace BoardGame.Engine;

public sealed record MrJackActionResult(bool IsOk, string? Error = null)
{
    public static MrJackActionResult Ok() => new(true);
    public static MrJackActionResult Fail(string error) => new(false, error);
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum MrJackPhase
{
    WaitingForPlayers,
    PlayingTurn,
    GameOver
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum MrJackSide
{
    Detective,
    MrJack
}

public sealed class MrJackCharacter
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Icon { get; set; } = string.Empty;
    public int MaxSteps { get; set; } = 3;
    public string AbilityDesc { get; set; } = string.Empty;
    public int Row { get; set; }
    public int Col { get; set; }
    public bool IsClearedInnocent { get; set; }
    public bool UsedThisRound { get; set; }
}

public sealed class MrJackPlayer
{
    public string Id { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public bool IsHost { get; set; }
    public bool IsBot { get; set; }
    public bool IsConnected { get; set; } = true;
    public MrJackSide Side { get; set; }
}

public sealed class MrJackRoomState
{
    public const int Rows = 7;
    public const int Cols = 9;
    public const int MaxRounds = 8;

    public string RoomCode { get; set; } = string.Empty;
    public MrJackPhase Phase { get; set; } = MrJackPhase.WaitingForPlayers;
    public List<MrJackPlayer> Players { get; set; } = [];
    public int RoundNumber { get; set; } = 1;
    public int TurnInRound { get; set; } // 0..3

    public HashSet<string> Buildings { get; set; } = [];
    public HashSet<string> Lamps { get; set; } = [];
    public HashSet<string> Subways { get; set; } = [];
    public HashSet<string> Piers { get; set; } = [];

    public List<MrJackCharacter> Characters { get; set; } = [];
    public List<string> RoundCharPool { get; set; } = [];
    public List<string> NextRoundCharPool { get; set; } = [];

    public string SecretJackCharacterId { get; set; } = string.Empty;
    public bool? LastWitnessSawJack { get; set; }
    public MrJackSide ActiveTurnSide { get; set; } = MrJackSide.Detective;
    public bool PendingLewisLampToggle { get; set; }

    public MrJackSide? WinningSide { get; set; }
    public string? WinReason { get; set; }
    public List<string> ActionLog { get; set; } = [];
}

public sealed record MrJackPlayerPublicDto(
    string Id,
    string DisplayName,
    bool IsHost,
    bool IsBot,
    bool IsConnected,
    MrJackSide Side);

public sealed record MrJackPlayerViewDto(
    string RoomCode,
    MrJackPhase Phase,
    string ViewerPlayerId,
    MrJackSide? MySide,
    string? SecretJackCharacterId, // Only visible to MrJack or GameOver!
    int RoundNumber,
    int MaxRounds,
    int TurnInRound,
    MrJackSide ActiveTurnSide,
    bool IsMyTurn,
    bool PendingLewisLampToggle,
    int Rows,
    int Cols,
    IReadOnlyList<string> Buildings,
    IReadOnlyList<string> Lamps,
    IReadOnlyList<string> Subways,
    IReadOnlyList<string> Piers,
    IReadOnlyList<MrJackCharacter> Characters,
    IReadOnlyList<string> AvailableCharIdsThisRound,
    bool? LastWitnessSawJack,
    IReadOnlyList<MrJackPlayerPublicDto> Players,
    MrJackSide? WinningSide,
    string? WinReason,
    IReadOnlyList<string> ActionLog);

public static class MrJackEngine
{
    public const int MinPlayers = 2;
    public const int MaxPlayers = 2;

    public static string Key(int r, int c) => $"{r},{c}";

    public static MrJackRoomState CreateRoom(string roomCode, string hostId, string hostName)
    {
        var state = new MrJackRoomState
        {
            RoomCode = roomCode.Trim().ToUpperInvariant(),
            Phase = MrJackPhase.WaitingForPlayers
        };
        state.Players.Add(new MrJackPlayer
        {
            Id = hostId,
            DisplayName = hostName.Trim(),
            IsHost = true,
            IsConnected = true,
            Side = MrJackSide.Detective
        });
        AppendLog(state, $"🕵️ {hostName.Trim()} đã tạo phòng Mr. Jack in New York ({state.RoomCode}).");
        return state;
    }

    public static MrJackActionResult AddPlayer(MrJackRoomState state, string playerId, string displayName)
    {
        if (state.Phase != MrJackPhase.WaitingForPlayers) return MrJackActionResult.Fail("Ván đấu đã bắt đầu.");
        if (state.Players.Count >= MaxPlayers) return MrJackActionResult.Fail("Mr. Jack in New York cần đúng 2 người chơi.");
        if (state.Players.Any(p => p.Id == playerId)) return MrJackActionResult.Ok();

        state.Players.Add(new MrJackPlayer
        {
            Id = playerId,
            DisplayName = displayName.Trim(),
            IsConnected = true,
            Side = MrJackSide.MrJack
        });
        AppendLog(state, $"🎩 {displayName.Trim()} đã tham gia phòng.");
        return MrJackActionResult.Ok();
    }

    public static MrJackActionResult AddBot(MrJackRoomState state, string requesterId)
    {
        var host = state.Players.FirstOrDefault(p => p.Id == requesterId);
        if (host is null || !host.IsHost) return MrJackActionResult.Fail("Chỉ chủ phòng mới có thể thêm máy.");
        if (state.Players.Count >= MaxPlayers) return MrJackActionResult.Fail("Phòng đã đủ 2 người.");

        state.Players.Add(new MrJackPlayer
        {
            Id = $"bot-{Guid.NewGuid():N}"[..12],
            DisplayName = "Bot Mr. Jack",
            IsBot = true,
            IsConnected = true,
            Side = MrJackSide.MrJack
        });
        AppendLog(state, "🤖 Bot Mr. Jack đã tham gia phòng.");
        return MrJackActionResult.Ok();
    }

    public static MrJackActionResult StartGame(MrJackRoomState state, string requesterId, Random? rng = null)
    {
        var host = state.Players.FirstOrDefault(p => p.Id == requesterId);
        if (host is null || !host.IsHost) return MrJackActionResult.Fail("Chỉ chủ phòng mới có thể bắt đầu.");
        if (state.Players.Count != 2) return MrJackActionResult.Fail("Mr. Jack in New York cần đúng 2 người chơi.");

        rng ??= Random.Shared;
        var flip = rng.Next(2) == 0;
        state.Players[0].Side = flip ? MrJackSide.Detective : MrJackSide.MrJack;
        state.Players[1].Side = flip ? MrJackSide.MrJack : MrJackSide.Detective;

        state.RoundNumber = 1;
        state.TurnInRound = 0;
        state.LastWitnessSawJack = null;
        state.PendingLewisLampToggle = false;
        state.WinningSide = null;
        state.WinReason = null;

        // Manhattan 7x9 grid features
        state.Piers = [Key(0, 0), Key(0, 8), Key(6, 0), Key(6, 8)];
        state.Subways = [Key(1, 2), Key(1, 6), Key(5, 2), Key(5, 6)];
        state.Lamps = [Key(1, 4), Key(3, 2), Key(3, 6), Key(5, 4)];
        state.Buildings = [Key(2, 3), Key(2, 5), Key(4, 3), Key(4, 5)];

        state.Characters =
        [
            new() { Id = "c1", Name = "Francis Tumblety", Icon = "🎩", MaxSteps = 3, AbilityDesc = "Đi 1–3 ô (hoặc tàu điện ngầm)", Row = 1, Col = 1 },
            new() { Id = "c2", Name = "Lewis", Icon = "💡", MaxSteps = 3, AbilityDesc = "Đi 1–3 ô · Kiểm soát ánh đèn", Row = 1, Col = 7 },
            new() { Id = "c3", Name = "Emma Goldman", Icon = "💃", MaxSteps = 3, AbilityDesc = "Đi 1–3 ô · Gây nhiễu nghi phạm", Row = 3, Col = 1 },
            new() { Id = "c4", Name = "Edward Smith", Icon = "⛵", MaxSteps = 4, AbilityDesc = "Thuyền trưởng · Đi tới 4 ô", Row = 3, Col = 7 },
            new() { Id = "c5", Name = "Cloud", Icon = "🌫️", MaxSteps = 3, AbilityDesc = "Bóng ma · Đi xuyên tòa nhà", Row = 2, Col = 4 },
            new() { Id = "c6", Name = "Monk Eastman", Icon = "🥊", MaxSteps = 3, AbilityDesc = "Đi 1–3 ô · Áp sát mục tiêu", Row = 4, Col = 4 },
            new() { Id = "c7", Name = "Madame", Icon = "👗", MaxSteps = 6, AbilityDesc = "Đi xa tới 6 ô (không dùng tàu ngầm)", Row = 5, Col = 1 },
            new() { Id = "c8", Name = "Informant", Icon = "📰", MaxSteps = 3, AbilityDesc = "Đi 1–3 ô · Rút thẻ Alibi", Row = 5, Col = 7 },
        ];

        state.SecretJackCharacterId = state.Characters[rng.Next(state.Characters.Count)].Id;
        DealRoundPools(state, rng);
        state.ActiveTurnSide = GetTurnSideForSlot(state.RoundNumber, 0);
        state.Phase = MrJackPhase.PlayingTurn;

        var det = state.Players.First(p => p.Side == MrJackSide.Detective);
        var jack = state.Players.First(p => p.Side == MrJackSide.MrJack);
        AppendLog(state, $"🕵️ Ván Mr. Jack in New York bắt đầu! {det.DisplayName} (Thám Tử) vs {jack.DisplayName} (Mr. Jack). Vòng 1/8!");
        return MrJackActionResult.Ok();
    }

    public static MrJackActionResult RestartGame(MrJackRoomState state, string requesterId, Random? rng = null)
    {
        state.Phase = MrJackPhase.WaitingForPlayers;
        return StartGame(state, requesterId, rng);
    }

    public static MrJackActionResult MoveCharacter(
        MrJackRoomState state,
        string playerId,
        string charId,
        int targetRow,
        int targetCol,
        Random? rng = null)
    {
        if (state.Phase != MrJackPhase.PlayingTurn) return MrJackActionResult.Fail("Ván đấu chưa bắt đầu hoặc đã kết thúc.");
        if (state.PendingLewisLampToggle) return MrJackActionResult.Fail("Hãy bật/tắt 1 đèn đường (kỹ năng Lewis) hoặc bấm Bỏ qua trước!");
        var actor = state.Players.FirstOrDefault(p => p.Id == playerId);
        if (actor is null || actor.Side != state.ActiveTurnSide)
            return MrJackActionResult.Fail("Chưa tới lượt của bạn.");

        if (!state.RoundCharPool.Contains(charId))
            return MrJackActionResult.Fail("Nhân vật này không nằm trong 4 thẻ của vòng này.");
        var ch = state.Characters.FirstOrDefault(c => c.Id == charId);
        if (ch is null || ch.UsedThisRound)
            return MrJackActionResult.Fail("Nhân vật này đã được sử dụng trong vòng này rồi.");

        if (targetRow < 0 || targetRow >= MrJackRoomState.Rows || targetCol < 0 || targetCol >= MrJackRoomState.Cols)
            return MrJackActionResult.Fail("Tọa độ ngoài bản đồ.");

        var destKey = Key(targetRow, targetCol);
        var canPassBuildings = ch.Id == "c5"; // Cloud
        if (!canPassBuildings && state.Buildings.Contains(destKey))
            return MrJackActionResult.Fail("Không thể đứng vào tòa nhà.");
        if (state.Characters.Any(c => c.Id != ch.Id && c.Row == targetRow && c.Col == targetCol))
            return MrJackActionResult.Fail("Ô đích đã có nhân vật khác đứng.");

        var manhattan = Math.Abs(ch.Row - targetRow) + Math.Abs(ch.Col - targetCol);
        var usingSubway = ch.Id != "c7" && state.Subways.Contains(Key(ch.Row, ch.Col)) && state.Subways.Contains(destKey);

        if (!usingSubway && (manhattan < 1 || manhattan > ch.MaxSteps))
            return MrJackActionResult.Fail($"{ch.Name} chỉ di chuyển được 1–{ch.MaxSteps} ô (hoặc đi tàu điện ngầm 🚇 → 🚇).");

        ch.Row = targetRow;
        ch.Col = targetCol;
        ch.UsedThisRound = true;

        AppendLog(state, $"👣 {(actor.Side == MrJackSide.Detective ? "🕵️ Thám Tử" : "🎩 Mr. Jack")} di chuyển {ch.Icon} {ch.Name} tới ({targetRow + 1},{targetCol + 1}).");

        // Mr. Jack Escape Check: if Mr. Jack player moves the true Jack onto a Pier while Invisible (after round 1)
        if (actor.Side == MrJackSide.MrJack &&
            ch.Id == state.SecretJackCharacterId &&
            state.Piers.Contains(destKey) &&
            state.RoundNumber >= 2 &&
            !IsCharacterVisible(state, ch))
        {
            state.Phase = MrJackPhase.GameOver;
            state.WinningSide = MrJackSide.MrJack;
            state.WinReason = $"⛵ MR. JACK ({ch.Name}) ĐÃ LÊN TÀU TRỐN THOÁT KHỎI NEW YORK TRONG BÓNG TỐI!";
            AppendLog(state, state.WinReason);
            return MrJackActionResult.Ok();
        }

        if (ch.Id == "c2")
        {
            state.PendingLewisLampToggle = true;
            AppendLog(state, $"💡 Kỹ năng Lewis: Hãy chạm 1 ô đèn đường (hoặc ô trống) để TẮT/BẬT đèn, hoặc bấm Bỏ qua!");
            return MrJackActionResult.Ok();
        }

        AdvanceTurnOrRound(state, rng ?? Random.Shared);
        return MrJackActionResult.Ok();
    }

    public static MrJackActionResult ToggleLamp(
        MrJackRoomState state,
        string playerId,
        int row,
        int col,
        Random? rng = null)
    {
        if (state.Phase != MrJackPhase.PlayingTurn || !state.PendingLewisLampToggle)
            return MrJackActionResult.Fail("Hiện không phải bước dùng kỹ năng đèn đường của Lewis.");
        var actor = state.Players.FirstOrDefault(p => p.Id == playerId);
        if (actor is null || actor.Side != state.ActiveTurnSide)
            return MrJackActionResult.Fail("Chưa tới lượt của bạn.");
        if (row < 0 || row >= MrJackRoomState.Rows || col < 0 || col >= MrJackRoomState.Cols)
            return MrJackActionResult.Fail("Tọa độ ngoài bản đồ.");

        var key = Key(row, col);
        if (state.Buildings.Contains(key) || state.Subways.Contains(key) || state.Piers.Contains(key))
            return MrJackActionResult.Fail("Không thể đặt/tắt đèn trên tòa nhà, tàu ngầm hoặc bến tàu.");

        if (state.Lamps.Remove(key))
        {
            AppendLog(state, $"🌑 Lewis đã TẮT đèn đường tại ({row + 1},{col + 1})!");
        }
        else
        {
            state.Lamps.Add(key);
            AppendLog(state, $"💡 Lewis đã BẬT đèn đường tại ({row + 1},{col + 1})!");
        }

        state.PendingLewisLampToggle = false;
        AdvanceTurnOrRound(state, rng ?? Random.Shared);
        return MrJackActionResult.Ok();
    }

    public static MrJackActionResult SkipLewisLamp(MrJackRoomState state, string playerId, Random? rng = null)
    {
        if (state.Phase != MrJackPhase.PlayingTurn || !state.PendingLewisLampToggle)
            return MrJackActionResult.Fail("Hiện không có kỹ năng Lewis nào cần bỏ qua.");
        var actor = state.Players.FirstOrDefault(p => p.Id == playerId);
        if (actor is null || actor.Side != state.ActiveTurnSide)
            return MrJackActionResult.Fail("Chưa tới lượt của bạn.");

        state.PendingLewisLampToggle = false;
        AppendLog(state, "💡 Lewis giữ nguyên hệ thống đèn đường.");
        AdvanceTurnOrRound(state, rng ?? Random.Shared);
        return MrJackActionResult.Ok();
    }

    public static MrJackActionResult AccuseCharacter(MrJackRoomState state, string playerId, string suspectCharId)
    {
        if (state.Phase != MrJackPhase.PlayingTurn) return MrJackActionResult.Fail("Không thể kết tội lúc này.");
        var actor = state.Players.FirstOrDefault(p => p.Id == playerId);
        if (actor is null || actor.Side != MrJackSide.Detective || state.ActiveTurnSide != MrJackSide.Detective)
            return MrJackActionResult.Fail("Chỉ Thám Tử trong lượt của mình mới được quyền Kết tội!");

        var suspect = state.Characters.FirstOrDefault(c => c.Id == suspectCharId);
        if (suspect is null) return MrJackActionResult.Fail("Nghi phạm không hợp lệ.");

        state.Phase = MrJackPhase.GameOver;
        var trueJack = state.Characters.First(c => c.Id == state.SecretJackCharacterId);
        if (suspect.Id == state.SecretJackCharacterId)
        {
            state.WinningSide = MrJackSide.Detective;
            state.WinReason = $"🕵️ CHÍNH XÁC! Thám Tử đã bắt gọn Mr. Jack là {trueJack.Icon} {trueJack.Name}!";
        }
        else
        {
            state.WinningSide = MrJackSide.MrJack;
            state.WinReason = $"🎩 KẾT TỘI NHẦM! {suspect.Name} vô tội — Mr. Jack thật sự là {trueJack.Icon} {trueJack.Name} đã tẩu thoát!";
        }
        AppendLog(state, state.WinReason);
        return MrJackActionResult.Ok();
    }

    private static void AdvanceTurnOrRound(MrJackRoomState state, Random rng)
    {
        state.TurnInRound++;
        if (state.TurnInRound < 4)
        {
            state.ActiveTurnSide = GetTurnSideForSlot(state.RoundNumber, state.TurnInRound);
            return;
        }

        // End of Round -> Witness Check!
        var jackChar = state.Characters.First(c => c.Id == state.SecretJackCharacterId);
        var jackVisible = IsCharacterVisible(state, jackChar);
        state.LastWitnessSawJack = jackVisible;

        var newlyCleared = 0;
        foreach (var ch in state.Characters)
        {
            if (ch.IsClearedInnocent) continue;
            var vis = IsCharacterVisible(state, ch);
            if (vis != jackVisible)
            {
                ch.IsClearedInnocent = true;
                newlyCleared++;
            }
        }

        AppendLog(
            state,
            jackVisible
                ? $"💡 Cuối Vòng {state.RoundNumber}: Nhân chứng NHÌN THẤY Mr. Jack! Đã loại trừ thêm {newlyCleared} người ở trong bóng tối."
                : $"🌑 Cuối Vòng {state.RoundNumber}: Mr. Jack ĐANG TRONG BÓNG TỐI! Đã loại trừ thêm {newlyCleared} người đang đứng nơi sáng.");

        if (state.RoundNumber >= MrJackRoomState.MaxRounds)
        {
            state.Phase = MrJackPhase.GameOver;
            state.WinningSide = MrJackSide.MrJack;
            state.WinReason = $"🎩 Hết 8 vòng! Mr. Jack ({jackChar.Icon} {jackChar.Name}) đã thoát khỏi vòng vây New York!";
            AppendLog(state, state.WinReason);
            return;
        }

        state.RoundNumber++;
        state.TurnInRound = 0;
        foreach (var ch in state.Characters) ch.UsedThisRound = false;

        if (state.RoundNumber % 2 == 0)
        {
            state.RoundCharPool = [.. state.NextRoundCharPool];
        }
        else
        {
            DealRoundPools(state, rng);
        }

        state.ActiveTurnSide = GetTurnSideForSlot(state.RoundNumber, 0);
    }

    public static bool IsCharacterVisible(MrJackRoomState state, MrJackCharacter ch)
    {
        // Visible if adjacent to ANY other character OR adjacent/on ANY streetlamp
        if (state.Characters.Any(other => other.Id != ch.Id && Math.Abs(other.Row - ch.Row) + Math.Abs(other.Col - ch.Col) <= 1))
            return true;

        foreach (var lampKey in state.Lamps)
        {
            var parts = lampKey.Split(',');
            int lr = int.Parse(parts[0]), lc = int.Parse(parts[1]);
            if (Math.Abs(lr - ch.Row) + Math.Abs(lc - ch.Col) <= 1) return true;
        }
        return false;
    }

    public static bool StepOneBotAction(MrJackRoomState state, Random? rng = null)
    {
        if (state.Phase != MrJackPhase.PlayingTurn) return false;
        rng ??= Random.Shared;
        var bot = state.Players.FirstOrDefault(p => p.IsBot && p.Side == state.ActiveTurnSide);
        if (bot is null) return false;

        if (state.PendingLewisLampToggle)
        {
            if (bot.Side == MrJackSide.MrJack && state.Lamps.Count > 0)
            {
                var lampParts = state.Lamps.First().Split(',');
                return ToggleLamp(state, bot.Id, int.Parse(lampParts[0]), int.Parse(lampParts[1]), rng).IsOk;
            }
            return SkipLewisLamp(state, bot.Id, rng).IsOk;
        }

        // If Detective Bot has narrowed down to 1 suspect, accuse immediately!
        if (bot.Side == MrJackSide.Detective)
        {
            var suspects = state.Characters.Where(c => !c.IsClearedInnocent).ToList();
            if (suspects.Count == 1)
                return AccuseCharacter(state, bot.Id, suspects[0].Id).IsOk;
        }

        var available = state.Characters.Where(c => state.RoundCharPool.Contains(c.Id) && !c.UsedThisRound).ToList();
        if (available.Count == 0) return false;
        var chosen = available[rng.Next(available.Count)];

        var validMoves = new List<(int r, int c)>();
        for (var r = 0; r < MrJackRoomState.Rows; r++)
        {
            for (var c = 0; c < MrJackRoomState.Cols; c++)
            {
                var dist = Math.Abs(chosen.Row - r) + Math.Abs(chosen.Col - c);
                if (dist < 1 || dist > chosen.MaxSteps) continue;
                var k = Key(r, c);
                if (chosen.Id != "c5" && state.Buildings.Contains(k)) continue;
                if (state.Characters.Any(o => o.Id != chosen.Id && o.Row == r && o.Col == c)) continue;
                validMoves.Add((r, c));
            }
        }
        if (validMoves.Count == 0) return false;
        var (tr, tc) = validMoves[rng.Next(validMoves.Count)];
        return MoveCharacter(state, bot.Id, chosen.Id, tr, tc, rng).IsOk;
    }

    public static MrJackPlayerViewDto ToPlayerView(MrJackRoomState state, string viewerId)
    {
        var viewer = state.Players.FirstOrDefault(p => p.Id == viewerId);
        var isStarted = state.Phase != MrJackPhase.WaitingForPlayers;
        var showSecret = state.Phase == MrJackPhase.GameOver || viewer?.Side == MrJackSide.MrJack;
        return new MrJackPlayerViewDto(
            state.RoomCode,
            state.Phase,
            viewerId,
            isStarted ? viewer?.Side : null,
            showSecret ? state.SecretJackCharacterId : null,
            state.RoundNumber,
            MrJackRoomState.MaxRounds,
            state.TurnInRound,
            state.ActiveTurnSide,
            state.Phase == MrJackPhase.PlayingTurn && viewer?.Side == state.ActiveTurnSide,
            state.PendingLewisLampToggle,
            MrJackRoomState.Rows,
            MrJackRoomState.Cols,
            state.Buildings.ToList(),
            state.Lamps.ToList(),
            state.Subways.ToList(),
            state.Piers.ToList(),
            state.Characters.ToList(),
            state.RoundCharPool.Where(id => !state.Characters.First(c => c.Id == id).UsedThisRound).ToList(),
            state.LastWitnessSawJack,
            state.Players.Select(p => new MrJackPlayerPublicDto(p.Id, p.DisplayName, p.IsHost, p.IsBot, p.IsConnected, p.Side)).ToList(),
            state.WinningSide,
            state.WinReason,
            state.ActionLog.TakeLast(40).ToList());
    }

    private static MrJackSide GetTurnSideForSlot(int round, int slot)
    {
        // Odd rounds: Det -> Jack -> Jack -> Det; Even rounds: Jack -> Det -> Det -> Jack
        var isOdd = round % 2 == 1;
        return slot switch
        {
            0 or 3 => isOdd ? MrJackSide.Detective : MrJackSide.MrJack,
            _ => isOdd ? MrJackSide.MrJack : MrJackSide.Detective
        };
    }

    private static void DealRoundPools(MrJackRoomState state, Random rng)
    {
        var ids = state.Characters.Select(c => c.Id).ToList();
        for (var i = ids.Count - 1; i > 0; i--)
        {
            var j = rng.Next(i + 1);
            (ids[i], ids[j]) = (ids[j], ids[i]);
        }
        state.RoundCharPool = ids.Take(4).ToList();
        state.NextRoundCharPool = ids.Skip(4).Take(4).ToList();
    }

    private static void AppendLog(MrJackRoomState state, string msg)
    {
        state.ActionLog.Add(msg);
        if (state.ActionLog.Count > 100) state.ActionLog.RemoveRange(0, state.ActionLog.Count - 100);
    }
}

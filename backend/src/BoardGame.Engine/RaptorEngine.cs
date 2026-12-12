using System.Text.Json.Serialization;

namespace BoardGame.Engine;

public sealed record RaptorActionResult(bool IsOk, string? Error = null)
{
    public static RaptorActionResult Ok() => new(true);
    public static RaptorActionResult Fail(string error) => new(false, error);
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum RaptorPhase
{
    WaitingForPlayers,
    ChoosingCards,
    ActionPhase,
    GameOver
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum RaptorSide
{
    Raptors,
    Scientists
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum RaptorUnitKind
{
    Mother,
    Baby,
    Scientist
}

public sealed class RaptorUnit
{
    public string Id { get; set; } = string.Empty;
    public RaptorUnitKind Kind { get; set; }
    public int Row { get; set; }
    public int Col { get; set; }
    public bool IsSleeping { get; set; }
}

public sealed class RaptorPlayer
{
    public string Id { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public bool IsHost { get; set; }
    public bool IsBot { get; set; }
    public bool IsConnected { get; set; } = true;
    public RaptorSide Side { get; set; }
    public List<int> Deck { get; set; } = [];
    public List<int> Hand { get; set; } = [];
    public List<int> Discard { get; set; } = [];
    public int? ChosenCard { get; set; }
}

public sealed class RaptorRoomState
{
    public const int Rows = 6;
    public const int Cols = 9;

    public string RoomCode { get; set; } = string.Empty;
    public RaptorPhase Phase { get; set; } = RaptorPhase.WaitingForPlayers;
    public List<RaptorPlayer> Players { get; set; } = [];
    public int RoundNumber { get; set; } = 1;

    public HashSet<string> Rocks { get; set; } = []; // "r,c"
    public HashSet<string> Fires { get; set; } = []; // "r,c"
    public List<RaptorUnit> Units { get; set; } = [];

    public int MotherSleepTokens { get; set; } // 5 = Scientists win
    public int BabiesEscaped { get; set; }     // 3 = Raptors win
    public int BabiesCaptured { get; set; }    // 3 = Scientists win
    public int ScientistsReserve { get; set; } = 6;

    public int? LastRaptorCard { get; set; }
    public int? LastScientistCard { get; set; }
    public string? ActiveActionPlayerId { get; set; }
    public int RemainingAp { get; set; }

    public RaptorSide? WinningSide { get; set; }
    public string? WinReason { get; set; }
    public List<string> ActionLog { get; set; } = [];
    public int NextUnitSeq { get; set; } = 1;
}

public sealed record RaptorPlayerPublicDto(
    string Id,
    string DisplayName,
    bool IsHost,
    bool IsBot,
    bool IsConnected,
    RaptorSide Side,
    int HandCount,
    bool HasChosenCard);

public sealed record RaptorPlayerViewDto(
    string RoomCode,
    RaptorPhase Phase,
    string ViewerPlayerId,
    RaptorSide? MySide,
    IReadOnlyList<int> MyHand,
    int? MyChosenCard,
    int RoundNumber,
    int Rows,
    int Cols,
    IReadOnlyList<string> Rocks,
    IReadOnlyList<string> Fires,
    IReadOnlyList<RaptorUnit> Units,
    int MotherSleepTokens,
    int BabiesEscaped,
    int BabiesCaptured,
    int ScientistsReserve,
    int? LastRaptorCard,
    int? LastScientistCard,
    string? ActiveActionPlayerId,
    bool IsMyActionTurn,
    int RemainingAp,
    IReadOnlyList<RaptorPlayerPublicDto> Players,
    RaptorSide? WinningSide,
    string? WinReason,
    IReadOnlyList<string> ActionLog);

public static class RaptorEngine
{
    public const int MinPlayers = 2;
    public const int MaxPlayers = 2;

    public static string Key(int r, int c) => $"{r},{c}";

    public static RaptorRoomState CreateRoom(string roomCode, string hostId, string hostName)
    {
        var state = new RaptorRoomState
        {
            RoomCode = roomCode.Trim().ToUpperInvariant(),
            Phase = RaptorPhase.WaitingForPlayers
        };
        state.Players.Add(new RaptorPlayer
        {
            Id = hostId,
            DisplayName = hostName.Trim(),
            IsHost = true,
            IsConnected = true,
            Side = RaptorSide.Raptors
        });
        AppendLog(state, $"🦖 {hostName.Trim()} đã tạo phòng Raptor ({state.RoomCode}).");
        return state;
    }

    public static RaptorActionResult AddPlayer(RaptorRoomState state, string playerId, string displayName)
    {
        if (state.Phase != RaptorPhase.WaitingForPlayers)
            return RaptorActionResult.Fail("Ván đấu đã bắt đầu.");
        if (state.Players.Count >= MaxPlayers)
            return RaptorActionResult.Fail("Raptor là game đối kháng đúng 2 người chơi.");
        if (state.Players.Any(p => p.Id == playerId))
            return RaptorActionResult.Ok();

        state.Players.Add(new RaptorPlayer
        {
            Id = playerId,
            DisplayName = displayName.Trim(),
            IsHost = false,
            IsConnected = true,
            Side = RaptorSide.Scientists
        });
        AppendLog(state, $"🔬 {displayName.Trim()} đã tham gia phòng.");
        return RaptorActionResult.Ok();
    }

    public static RaptorActionResult AddBot(RaptorRoomState state, string requesterId)
    {
        var host = state.Players.FirstOrDefault(p => p.Id == requesterId);
        if (host is null || !host.IsHost) return RaptorActionResult.Fail("Chỉ chủ phòng mới có thể thêm máy.");
        if (state.Players.Count >= MaxPlayers) return RaptorActionResult.Fail("Phòng đã đủ 2 người.");

        var botId = $"bot-{Guid.NewGuid():N}"[..12];
        state.Players.Add(new RaptorPlayer
        {
            Id = botId,
            DisplayName = "Bot Nhà Khoa Học",
            IsBot = true,
            IsConnected = true,
            Side = RaptorSide.Scientists
        });
        AppendLog(state, "🤖 Bot Nhà Khoa Học đã tham gia phòng.");
        return RaptorActionResult.Ok();
    }

    public static RaptorActionResult StartGame(RaptorRoomState state, string requesterId, Random? rng = null)
    {
        var host = state.Players.FirstOrDefault(p => p.Id == requesterId);
        if (host is null || !host.IsHost) return RaptorActionResult.Fail("Chỉ chủ phòng mới có thể bắt đầu.");
        if (state.Players.Count != 2) return RaptorActionResult.Fail("Raptor cần đúng 2 người chơi.");

        rng ??= Random.Shared;
        state.RoundNumber = 1;
        state.MotherSleepTokens = 0;
        state.BabiesEscaped = 0;
        state.BabiesCaptured = 0;
        state.ScientistsReserve = 6;
        state.LastRaptorCard = null;
        state.LastScientistCard = null;
        state.ActiveActionPlayerId = null;
        state.RemainingAp = 0;
        state.WinningSide = null;
        state.WinReason = null;
        state.Fires.Clear();

        // 6 symmetric rocks on the 6x9 jungle grid
        state.Rocks =
        [
            Key(1, 2), Key(4, 2),
            Key(1, 6), Key(4, 6),
            Key(2, 4), Key(3, 4)
        ];

        // Randomly assign sides
        var flip = rng.Next(2) == 0;
        state.Players[0].Side = flip ? RaptorSide.Raptors : RaptorSide.Scientists;
        state.Players[1].Side = flip ? RaptorSide.Scientists : RaptorSide.Raptors;

        foreach (var p in state.Players)
        {
            p.Deck = Enumerable.Range(1, 9).ToList();
            Shuffle(p.Deck, rng);
            p.Hand = [];
            p.Discard = [];
            p.ChosenCard = null;
            RefillHand(p, rng);
        }

        // Initial units: Mother + 5 Babies near center, 4 Scientists on edges
        state.Units =
        [
            new RaptorUnit { Id = "u-mom", Kind = RaptorUnitKind.Mother, Row = 2, Col = 5 },
            new RaptorUnit { Id = "u-b1", Kind = RaptorUnitKind.Baby, Row = 1, Col = 4 },
            new RaptorUnit { Id = "u-b2", Kind = RaptorUnitKind.Baby, Row = 4, Col = 4 },
            new RaptorUnit { Id = "u-b3", Kind = RaptorUnitKind.Baby, Row = 2, Col = 3 },
            new RaptorUnit { Id = "u-b4", Kind = RaptorUnitKind.Baby, Row = 3, Col = 5 },
            new RaptorUnit { Id = "u-b5", Kind = RaptorUnitKind.Baby, Row = 3, Col = 3 },
            new RaptorUnit { Id = "u-s1", Kind = RaptorUnitKind.Scientist, Row = 0, Col = 0 },
            new RaptorUnit { Id = "u-s2", Kind = RaptorUnitKind.Scientist, Row = 5, Col = 0 },
            new RaptorUnit { Id = "u-s3", Kind = RaptorUnitKind.Scientist, Row = 0, Col = 8 },
            new RaptorUnit { Id = "u-s4", Kind = RaptorUnitKind.Scientist, Row = 5, Col = 8 },
        ];
        state.NextUnitSeq = 10;
        state.Phase = RaptorPhase.ChoosingCards;

        var raptorPlayer = state.Players.First(p => p.Side == RaptorSide.Raptors);
        var sciPlayer = state.Players.First(p => p.Side == RaptorSide.Scientists);
        AppendLog(state, $"🦖 Ván Raptor bắt đầu! {raptorPlayer.DisplayName} cầm Khủng Long 🦖 · {sciPlayer.DisplayName} cầm Nhà Khoa Học 🔬.");
        return RaptorActionResult.Ok();
    }

    public static RaptorActionResult RestartGame(RaptorRoomState state, string requesterId, Random? rng = null)
    {
        state.Phase = RaptorPhase.WaitingForPlayers;
        return StartGame(state, requesterId, rng);
    }

    public static RaptorActionResult ChooseCard(RaptorRoomState state, string playerId, int cardNumber, Random? rng = null)
    {
        if (state.Phase != RaptorPhase.ChoosingCards)
            return RaptorActionResult.Fail("Hiện không ở giai đoạn chọn bài.");

        var player = state.Players.FirstOrDefault(p => p.Id == playerId);
        if (player is null) return RaptorActionResult.Fail("Không tìm thấy người chơi.");
        if (player.ChosenCard.HasValue) return RaptorActionResult.Fail("Bạn đã chọn bài cho vòng này rồi.");
        if (!player.Hand.Contains(cardNumber)) return RaptorActionResult.Fail("Lá bài không có trên tay bạn.");

        player.ChosenCard = cardNumber;
        rng ??= Random.Shared;

        if (!state.Players.All(p => p.ChosenCard.HasValue))
            return RaptorActionResult.Ok();

        // Both players chose -> Reveal!
        var raptorP = state.Players.First(p => p.Side == RaptorSide.Raptors);
        var sciP = state.Players.First(p => p.Side == RaptorSide.Scientists);
        var rCard = raptorP.ChosenCard!.Value;
        var sCard = sciP.ChosenCard!.Value;

        raptorP.Hand.Remove(rCard);
        raptorP.Discard.Add(rCard);
        raptorP.ChosenCard = null;
        RefillHand(raptorP, rng);

        sciP.Hand.Remove(sCard);
        sciP.Discard.Add(sCard);
        sciP.ChosenCard = null;
        RefillHand(sciP, rng);

        state.LastRaptorCard = rCard;
        state.LastScientistCard = sCard;

        if (rCard == sCard)
        {
            AppendLog(state, $"⚖️ Vòng {state.RoundNumber}: Cả hai cùng đánh số {rCard} — HÒA! Sang vòng kế tiếp.");
            state.RoundNumber++;
            return RaptorActionResult.Ok();
        }

        var diff = Math.Abs(rCard - sCard);
        if (rCard < sCard)
        {
            // Raptor gets Special Power, Scientist gets AP = diff!
            var powerMsg = ApplyRaptorPower(state, rCard);
            AppendLog(state, $"🃏 Vòng {state.RoundNumber}: 🦖 đánh #{rCard} vs 🔬 đánh #{sCard}. {powerMsg} → 🔬 nhận {diff} AP!");
            if (CheckVictory(state)) return RaptorActionResult.Ok();
            state.ActiveActionPlayerId = sciP.Id;
            state.RemainingAp = diff;
            state.Phase = RaptorPhase.ActionPhase;
        }
        else
        {
            // Scientist gets Special Power, Raptor gets AP = diff!
            var powerMsg = ApplyScientistPower(state, sCard);
            AppendLog(state, $"🃏 Vòng {state.RoundNumber}: 🦖 đánh #{rCard} vs 🔬 đánh #{sCard}. {powerMsg} → 🦖 nhận {diff} AP!");
            if (CheckVictory(state)) return RaptorActionResult.Ok();
            state.ActiveActionPlayerId = raptorP.Id;
            state.RemainingAp = diff;
            state.Phase = RaptorPhase.ActionPhase;
        }

        return RaptorActionResult.Ok();
    }

    public static RaptorActionResult PerformAction(
        RaptorRoomState state,
        string playerId,
        string actionType,
        string? unitId = null,
        int? targetRow = null,
        int? targetCol = null)
    {
        if (state.Phase != RaptorPhase.ActionPhase)
            return RaptorActionResult.Fail("Hiện không ở giai đoạn hành động.");
        if (state.ActiveActionPlayerId != playerId)
            return RaptorActionResult.Fail("Chưa tới lượt hành động của bạn.");
        if (state.RemainingAp <= 0)
            return RaptorActionResult.Fail("Bạn đã hết Điểm Hành Động (AP).");

        var actor = state.Players.First(p => p.Id == playerId);

        if (actionType == "Move")
        {
            var unit = state.Units.FirstOrDefault(u => u.Id == unitId);
            if (unit is null || !targetRow.HasValue || !targetCol.HasValue)
                return RaptorActionResult.Fail("Chọn quân và ô đích hợp lệ.");
            if (!BelongsToSide(unit, actor.Side))
                return RaptorActionResult.Fail("Quân này không thuộc phe bạn.");
            if (unit.IsSleeping)
                return RaptorActionResult.Fail("Quân đang ngủ không thể di chuyển!");

            int tr = targetRow.Value, tc = targetCol.Value;
            if (!InBounds(tr, tc) || IsBlocked(state, tr, tc, allowFire: false))
                return RaptorActionResult.Fail("Ô đích bị chặn bởi đá, lửa hoặc quân khác.");

            var dist = Math.Abs(unit.Row - tr) + Math.Abs(unit.Col - tc);
            if (unit.Kind == RaptorUnitKind.Mother)
            {
                if (!HasClearOrthogonalPath(state, unit.Row, unit.Col, tr, tc, blockFire: true))
                    return RaptorActionResult.Fail("Mẹ Khủng Long chỉ chạy thẳng hàng ngang/dọc không bị chặn!");
            }
            else
            {
                if (dist != 1)
                    return RaptorActionResult.Fail("Quân này chỉ đi được 1 ô kề cạnh (ngang/dọc).");
            }

            unit.Row = tr;
            unit.Col = tc;
            state.RemainingAp--;
            AppendLog(state, $"👣 {actor.DisplayName} di chuyển {UnitLabel(unit.Kind)} tới ({tr + 1},{tc + 1}).");
        }
        else if (actionType == "EscapeBaby" && actor.Side == RaptorSide.Raptors)
        {
            var baby = state.Units.FirstOrDefault(u => u.Id == unitId && u.Kind == RaptorUnitKind.Baby && !u.IsSleeping);
            if (baby is null) return RaptorActionResult.Fail("Chọn 1 Khủng Long Con đang thức.");
            if (baby.Col != 0 && baby.Col != RaptorRoomState.Cols - 1)
                return RaptorActionResult.Fail("Khủng Long Con phải đứng ở mép trái (cột 1) hoặc mép phải (cột 9) mới thoát được!");

            state.Units.Remove(baby);
            state.BabiesEscaped++;
            state.RemainingAp--;
            AppendLog(state, $"🏃‍♂️ 1 Khủng Long Con đã TRỐN THOÁT khỏi rừng! ({state.BabiesEscaped}/3)");
        }
        else if (actionType == "KillScientist" && actor.Side == RaptorSide.Raptors)
        {
            var mother = state.Units.FirstOrDefault(u => u.Kind == RaptorUnitKind.Mother);
            var sci = state.Units.FirstOrDefault(u => u.Id == unitId && u.Kind == RaptorUnitKind.Scientist);
            if (mother is null || sci is null || !IsAdjacent(mother.Row, mother.Col, sci.Row, sci.Col))
                return RaptorActionResult.Fail("Mẹ Khủng Long phải đứng sát cạnh Nhà Khoa Học để tấn công!");

            state.Units.Remove(sci);
            state.RemainingAp--;
            AppendLog(state, $"🦖 Mẹ Khủng Long đã hạ gục 1 Nhà Khoa Học!");
        }
        else if (actionType == "WakeBaby" && actor.Side == RaptorSide.Raptors)
        {
            var mother = state.Units.FirstOrDefault(u => u.Kind == RaptorUnitKind.Mother);
            var baby = state.Units.FirstOrDefault(u => u.Id == unitId && u.Kind == RaptorUnitKind.Baby && u.IsSleeping);
            if (mother is null || baby is null || !IsAdjacent(mother.Row, mother.Col, baby.Row, baby.Col))
                return RaptorActionResult.Fail("Mẹ Khủng Long phải đứng sát cạnh Khủng Long Con đang ngủ để đánh thức!");

            baby.IsSleeping = false;
            state.RemainingAp--;
            AppendLog(state, "💚 Mẹ Khủng Long đã đánh thức 1 Khủng Long Con!");
        }
        else if (actionType == "ExtinguishFire" && actor.Side == RaptorSide.Raptors)
        {
            var mother = state.Units.FirstOrDefault(u => u.Kind == RaptorUnitKind.Mother);
            if (mother is null || !targetRow.HasValue || !targetCol.HasValue)
                return RaptorActionResult.Fail("Chọn 1 ô Lửa cạnh Mẹ Khủng Long.");
            var k = Key(targetRow.Value, targetCol.Value);
            if (!state.Fires.Contains(k) || !IsAdjacent(mother.Row, mother.Col, targetRow.Value, targetCol.Value))
                return RaptorActionResult.Fail("Mẹ Khủng Long phải đứng cạnh ô Lửa để dập!");

            state.Fires.Remove(k);
            state.RemainingAp--;
            AppendLog(state, "💨 Mẹ Khủng Long đã dập tắt 1 đám lửa!");
        }
        else if (actionType == "ShootMother" && actor.Side == RaptorSide.Scientists)
        {
            var sci = state.Units.FirstOrDefault(u => u.Id == unitId && u.Kind == RaptorUnitKind.Scientist);
            var mother = state.Units.FirstOrDefault(u => u.Kind == RaptorUnitKind.Mother);
            if (sci is null || mother is null)
                return RaptorActionResult.Fail("Không tìm thấy Nhà Khoa Học hoặc Mẹ Khủng Long.");
            if (!HasClearLineOfSight(state, sci.Row, sci.Col, mother.Row, mother.Col))
                return RaptorActionResult.Fail("Nhà Khoa Học phải đứng thẳng hàng ngang/dọc và không bị vật cản che tầm ngắm Mẹ Khủng Long!");

            state.MotherSleepTokens++;
            state.RemainingAp--;
            AppendLog(state, $"💉 Nhà Khoa Học bắn trúng thuốc mê vào Mẹ Khủng Long! ({state.MotherSleepTokens}/5)");
        }
        else if (actionType == "SleepBaby" && actor.Side == RaptorSide.Scientists)
        {
            var baby = state.Units.FirstOrDefault(u => u.Id == unitId && u.Kind == RaptorUnitKind.Baby && !u.IsSleeping);
            if (baby is null || !state.Units.Any(s => s.Kind == RaptorUnitKind.Scientist && IsAdjacent(s.Row, s.Col, baby.Row, baby.Col)))
                return RaptorActionResult.Fail("Cần Nhà Khoa Học đứng sát cạnh Khủng Long Con đang thức để gây mê!");

            baby.IsSleeping = true;
            state.RemainingAp--;
            AppendLog(state, "💤 Nhà Khoa Học đã gây mê 1 Khủng Long Con!");
        }
        else if (actionType == "CaptureBaby" && actor.Side == RaptorSide.Scientists)
        {
            var baby = state.Units.FirstOrDefault(u => u.Id == unitId && u.Kind == RaptorUnitKind.Baby && u.IsSleeping);
            if (baby is null || !state.Units.Any(s => s.Kind == RaptorUnitKind.Scientist && IsAdjacent(s.Row, s.Col, baby.Row, baby.Col)))
                return RaptorActionResult.Fail("Cần Nhà Khoa Học đứng sát cạnh Khủng Long Con đang ngủ để bắt!");

            state.Units.Remove(baby);
            state.BabiesCaptured++;
            state.RemainingAp--;
            AppendLog(state, $"🕸️ Nhà Khoa Học đã BẮT GIỮ 1 Khủng Long Con! ({state.BabiesCaptured}/3)");
        }
        else
        {
            return RaptorActionResult.Fail("Hành động không hợp lệ.");
        }

        if (CheckVictory(state)) return RaptorActionResult.Ok();

        if (state.RemainingAp <= 0)
        {
            EndActionPhaseInternal(state);
        }

        return RaptorActionResult.Ok();
    }

    public static RaptorActionResult EndActions(RaptorRoomState state, string playerId)
    {
        if (state.Phase != RaptorPhase.ActionPhase || state.ActiveActionPlayerId != playerId)
            return RaptorActionResult.Fail("Không phải lượt hành động của bạn.");
        EndActionPhaseInternal(state);
        return RaptorActionResult.Ok();
    }

    private static void EndActionPhaseInternal(RaptorRoomState state)
    {
        state.RemainingAp = 0;
        state.ActiveActionPlayerId = null;
        state.RoundNumber++;
        state.Phase = RaptorPhase.ChoosingCards;
        AppendLog(state, $"🔄 Bước sang Vòng {state.RoundNumber} — Hai phe bí mật chọn lá bài mới!");
    }

    private static string ApplyRaptorPower(RaptorRoomState state, int card)
    {
        var mother = state.Units.FirstOrDefault(u => u.Kind == RaptorUnitKind.Mother);
        switch (card)
        {
            case 1 or 2: // Mother's Call: pull babies 1 step toward Mother
                if (mother is not null)
                {
                    foreach (var b in state.Units.Where(u => u.Kind == RaptorUnitKind.Baby && !u.IsSleeping))
                    {
                        var nr = b.Row + Math.Sign(mother.Row - b.Row);
                        var nc = b.Col + (nr == b.Row ? Math.Sign(mother.Col - b.Col) : 0);
                        if (InBounds(nr, nc) && !IsBlocked(state, nr, nc, allowFire: false))
                        {
                            b.Row = nr;
                            b.Col = nc;
                        }
                    }
                }
                return "🦖 Kỹ năng Gọi Con: các Khủng Long Con tiến gần về phía Mẹ";

            case 3 or 4: // Disappearance: Mother teleports to a safe empty square
                if (mother is not null)
                {
                    for (var r = 0; r < RaptorRoomState.Rows; r++)
                    {
                        for (var c = 2; c <= 6; c++)
                        {
                            if (!IsBlocked(state, r, c, allowFire: false) &&
                                !state.Units.Any(s => s.Kind == RaptorUnitKind.Scientist && IsAdjacent(s.Row, s.Col, r, c)))
                            {
                                mother.Row = r;
                                mother.Col = c;
                                return $"🦖 Kỹ năng Ẩn Nấp: Mẹ Khủng Long dịch chuyển sang ({r + 1},{c + 1})";
                            }
                        }
                    }
                }
                return "🦖 Kỹ năng Ẩn Nấp";

            case 5 or 6: // Fright: remove 1 adjacent fire or push scientists back
                state.Fires.Clear();
                return "🦖 Kỹ năng Gầm Rống: thổi tắt toàn bộ lửa trên bản đồ";

            case 7 or 8: // Recovery: remove up to 2 sleep tokens & wake all babies
                state.MotherSleepTokens = Math.Max(0, state.MotherSleepTokens - 2);
                foreach (var b in state.Units.Where(u => u.Kind == RaptorUnitKind.Baby)) b.IsSleeping = false;
                return "🦖 Kỹ năng Hồi Phục: gỡ 2 thuốc mê & đánh thức toàn bộ con";

            default:
                return "🦖 Bản năng săn mồi";
        }
    }

    private static string ApplyScientistPower(RaptorRoomState state, int card)
    {
        switch (card)
        {
            case 1 or 2: // Reinforcements: add up to 2 scientists on empty edges
                var added = 0;
                (int r, int c)[] spawns = [(0, 0), (5, 0), (0, 8), (5, 8), (2, 0), (3, 8), (1, 0), (4, 8)];
                foreach (var (r, c) in spawns)
                {
                    if (added >= 2 || state.ScientistsReserve <= 0) break;
                    if (!IsBlocked(state, r, c, allowFire: false))
                    {
                        state.Units.Add(new RaptorUnit { Id = $"u-s{state.NextUnitSeq++}", Kind = RaptorUnitKind.Scientist, Row = r, Col = c });
                        state.ScientistsReserve--;
                        added++;
                    }
                }
                return $"🔬 Kỹ năng Viện Binh: thả thêm {added} Nhà Khoa Học ở mép rừng";

            case 3 or 4: // Sleeping Gas: put 1 awake baby to sleep
                var awakeBaby = state.Units.FirstOrDefault(u => u.Kind == RaptorUnitKind.Baby && !u.IsSleeping);
                if (awakeBaby is not null)
                {
                    awakeBaby.IsSleeping = true;
                    return "🔬 Kỹ năng Khí Gây Mê: làm ngủ 1 Khủng Long Con";
                }
                return "🔬 Kỹ năng Khí Gây Mê (không còn con nào thức)";

            case 5 or 6: // Fire: place up to 2 fires adjacent to Mother
                var mom = state.Units.FirstOrDefault(u => u.Kind == RaptorUnitKind.Mother);
                var firesPlaced = 0;
                if (mom is not null)
                {
                    (int dr, int dc)[] dirs = [(-1, 0), (1, 0), (0, -1), (0, 1)];
                    foreach (var (dr, dc) in dirs)
                    {
                        if (firesPlaced >= 2) break;
                        int nr = mom.Row + dr, nc = mom.Col + dc;
                        if (InBounds(nr, nc) && !IsBlocked(state, nr, nc, allowFire: false))
                        {
                            state.Fires.Add(Key(nr, nc));
                            firesPlaced++;
                        }
                    }
                }
                return $"🔬 Kỹ năng Bắn Lửa: đốt {firesPlaced} ô lửa chặn Mẹ Khủng Long";

            case 7 or 8: // Heavy Tranq: +1 sleep token on Mother
                state.MotherSleepTokens++;
                return $"🔬 Kỹ năng Súng Gây Mê: Mẹ Khủng Long trúng +1 thuốc mê ({state.MotherSleepTokens}/5)";

            default:
                return "🔬 Kỹ năng Đặc Nhiệm";
        }
    }

    private static bool CheckVictory(RaptorRoomState state)
    {
        if (state.BabiesEscaped >= 3)
        {
            state.Phase = RaptorPhase.GameOver;
            state.WinningSide = RaptorSide.Raptors;
            state.WinReason = "🦖 PHE KHỦNG LONG CHIẾN THẮNG! 3 Khủng Long Con đã trốn thoát an toàn!";
            AppendLog(state, state.WinReason);
            return true;
        }
        if (!state.Units.Any(u => u.Kind == RaptorUnitKind.Scientist))
        {
            state.Phase = RaptorPhase.GameOver;
            state.WinningSide = RaptorSide.Raptors;
            state.WinReason = "🦖 PHE KHỦNG LONG CHIẾN THẮNG! Toàn bộ Nhà Khoa Học đã bị tiêu diệt!";
            AppendLog(state, state.WinReason);
            return true;
        }
        if (state.BabiesCaptured >= 3)
        {
            state.Phase = RaptorPhase.GameOver;
            state.WinningSide = RaptorSide.Scientists;
            state.WinReason = "🔬 PHE NHÀ KHOA HỌC CHIẾN THẮNG! Đã bắt giữ đủ 3 Khủng Long Con!";
            AppendLog(state, state.WinReason);
            return true;
        }
        if (state.MotherSleepTokens >= 5)
        {
            state.Phase = RaptorPhase.GameOver;
            state.WinningSide = RaptorSide.Scientists;
            state.WinReason = "🔬 PHE NHÀ KHOA HỌC CHIẾN THẮNG! Mẹ Khủng Long đã gục ngủ (5/5 thuốc mê)!";
            AppendLog(state, state.WinReason);
            return true;
        }
        return false;
    }

    public static bool StepOneBotAction(RaptorRoomState state, Random? rng = null)
    {
        rng ??= Random.Shared;
        if (state.Phase == RaptorPhase.ChoosingCards)
        {
            var bot = state.Players.FirstOrDefault(p => p.IsBot && !p.ChosenCard.HasValue);
            if (bot is null || bot.Hand.Count == 0) return false;
            var pick = bot.Hand[rng.Next(bot.Hand.Count)];
            return ChooseCard(state, bot.Id, pick, rng).IsOk;
        }

        if (state.Phase == RaptorPhase.ActionPhase && state.ActiveActionPlayerId is not null)
        {
            var bot = state.Players.FirstOrDefault(p => p.Id == state.ActiveActionPlayerId && p.IsBot);
            if (bot is null) return false;

            if (bot.Side == RaptorSide.Scientists)
            {
                // 1. Capture adjacent sleeping baby
                var sleepBaby = state.Units.FirstOrDefault(b =>
                    b.Kind == RaptorUnitKind.Baby && b.IsSleeping &&
                    state.Units.Any(s => s.Kind == RaptorUnitKind.Scientist && IsAdjacent(s.Row, s.Col, b.Row, b.Col)));
                if (sleepBaby is not null) return PerformAction(state, bot.Id, "CaptureBaby", sleepBaby.Id).IsOk;

                // 2. Sleep adjacent awake baby
                var awakeBaby = state.Units.FirstOrDefault(b =>
                    b.Kind == RaptorUnitKind.Baby && !b.IsSleeping &&
                    state.Units.Any(s => s.Kind == RaptorUnitKind.Scientist && IsAdjacent(s.Row, s.Col, b.Row, b.Col)));
                if (awakeBaby is not null) return PerformAction(state, bot.Id, "SleepBaby", awakeBaby.Id).IsOk;

                // 3. Shoot Mother if in clear LOS
                var mom = state.Units.FirstOrDefault(u => u.Kind == RaptorUnitKind.Mother);
                if (mom is not null)
                {
                    var shooter = state.Units.FirstOrDefault(s => s.Kind == RaptorUnitKind.Scientist && HasClearLineOfSight(state, s.Row, s.Col, mom.Row, mom.Col));
                    if (shooter is not null) return PerformAction(state, bot.Id, "ShootMother", shooter.Id).IsOk;
                }

                // 4. Move a scientist toward nearest baby
                var targetBaby = state.Units.FirstOrDefault(u => u.Kind == RaptorUnitKind.Baby);
                if (targetBaby is not null)
                {
                    foreach (var s in state.Units.Where(u => u.Kind == RaptorUnitKind.Scientist))
                    {
                        (int r, int c)[] steps = [(s.Row + Math.Sign(targetBaby.Row - s.Row), s.Col), (s.Row, s.Col + Math.Sign(targetBaby.Col - s.Col))];
                        foreach (var (nr, nc) in steps)
                        {
                            if ((nr != s.Row || nc != s.Col) && InBounds(nr, nc) && !IsBlocked(state, nr, nc, allowFire: false))
                                return PerformAction(state, bot.Id, "Move", s.Id, nr, nc).IsOk;
                        }
                    }
                }
            }
            else
            {
                // Raptor Bot: Escape baby on edge, kill adjacent scientist, or move baby toward edge
                var edgeBaby = state.Units.FirstOrDefault(b => b.Kind == RaptorUnitKind.Baby && !b.IsSleeping && (b.Col == 0 || b.Col == RaptorRoomState.Cols - 1));
                if (edgeBaby is not null) return PerformAction(state, bot.Id, "EscapeBaby", edgeBaby.Id).IsOk;

                var mom = state.Units.FirstOrDefault(u => u.Kind == RaptorUnitKind.Mother);
                if (mom is not null)
                {
                    var adjSci = state.Units.FirstOrDefault(s => s.Kind == RaptorUnitKind.Scientist && IsAdjacent(mom.Row, mom.Col, s.Row, s.Col));
                    if (adjSci is not null) return PerformAction(state, bot.Id, "KillScientist", adjSci.Id).IsOk;
                }

                var awakeBaby = state.Units.FirstOrDefault(b => b.Kind == RaptorUnitKind.Baby && !b.IsSleeping);
                if (awakeBaby is not null)
                {
                    var dc = awakeBaby.Col <= 4 ? -1 : 1;
                    if (InBounds(awakeBaby.Row, awakeBaby.Col + dc) && !IsBlocked(state, awakeBaby.Row, awakeBaby.Col + dc, allowFire: false))
                        return PerformAction(state, bot.Id, "Move", awakeBaby.Id, awakeBaby.Row, awakeBaby.Col + dc).IsOk;
                }
            }

            return EndActions(state, bot.Id).IsOk;
        }

        return false;
    }

    public static RaptorPlayerViewDto ToPlayerView(RaptorRoomState state, string viewerId)
    {
        var viewer = state.Players.FirstOrDefault(p => p.Id == viewerId);
        var isStarted = state.Phase != RaptorPhase.WaitingForPlayers;
        return new RaptorPlayerViewDto(
            state.RoomCode,
            state.Phase,
            viewerId,
            isStarted ? viewer?.Side : null,
            viewer?.Hand.OrderBy(x => x).ToList() ?? [],
            viewer?.ChosenCard,
            state.RoundNumber,
            RaptorRoomState.Rows,
            RaptorRoomState.Cols,
            state.Rocks.ToList(),
            state.Fires.ToList(),
            state.Units.ToList(),
            state.MotherSleepTokens,
            state.BabiesEscaped,
            state.BabiesCaptured,
            state.ScientistsReserve,
            state.LastRaptorCard,
            state.LastScientistCard,
            state.ActiveActionPlayerId,
            state.Phase == RaptorPhase.ActionPhase && state.ActiveActionPlayerId == viewerId,
            state.RemainingAp,
            state.Players.Select(p => new RaptorPlayerPublicDto(
                p.Id, p.DisplayName, p.IsHost, p.IsBot, p.IsConnected, p.Side, p.Hand.Count, p.ChosenCard.HasValue)).ToList(),
            state.WinningSide,
            state.WinReason,
            state.ActionLog.TakeLast(40).ToList());
    }

    private static bool BelongsToSide(RaptorUnit u, RaptorSide side) =>
        side == RaptorSide.Raptors
            ? u.Kind is RaptorUnitKind.Mother or RaptorUnitKind.Baby
            : u.Kind == RaptorUnitKind.Scientist;

    private static bool InBounds(int r, int c) =>
        r >= 0 && r < RaptorRoomState.Rows && c >= 0 && c < RaptorRoomState.Cols;

    private static bool IsAdjacent(int r1, int c1, int r2, int c2) =>
        Math.Abs(r1 - r2) + Math.Abs(c1 - c2) == 1;

    private static bool IsBlocked(RaptorRoomState state, int r, int c, bool allowFire)
    {
        var k = Key(r, c);
        if (state.Rocks.Contains(k)) return true;
        if (!allowFire && state.Fires.Contains(k)) return true;
        return state.Units.Any(u => u.Row == r && u.Col == c);
    }

    private static bool HasClearOrthogonalPath(RaptorRoomState state, int r1, int c1, int r2, int c2, bool blockFire)
    {
        if (r1 != r2 && c1 != c2) return false;
        if (r1 == r2 && c1 == c2) return false;
        int dr = Math.Sign(r2 - r1), dc = Math.Sign(c2 - c1);
        int r = r1 + dr, c = c1 + dc;
        while (r != r2 || c != c2)
        {
            if (IsBlocked(state, r, c, allowFire: !blockFire)) return false;
            r += dr;
            c += dc;
        }
        return !IsBlocked(state, r2, c2, allowFire: !blockFire);
    }

    private static bool HasClearLineOfSight(RaptorRoomState state, int r1, int c1, int r2, int c2)
    {
        if (r1 != r2 && c1 != c2) return false;
        int dr = Math.Sign(r2 - r1), dc = Math.Sign(c2 - c1);
        int r = r1 + dr, c = c1 + dc;
        while (r != r2 || c != c2)
        {
            if (IsBlocked(state, r, c, allowFire: true)) return false;
            r += dr;
            c += dc;
        }
        return true;
    }

    private static string UnitLabel(RaptorUnitKind k) => k switch
    {
        RaptorUnitKind.Mother => "Mẹ Khủng Long",
        RaptorUnitKind.Baby => "Khủng Long Con",
        _ => "Nhà Khoa Học"
    };

    private static void RefillHand(RaptorPlayer p, Random rng)
    {
        while (p.Hand.Count < 3)
        {
            if (p.Deck.Count == 0)
            {
                if (p.Discard.Count == 0) break;
                p.Deck.AddRange(p.Discard);
                p.Discard.Clear();
                Shuffle(p.Deck, rng);
            }
            p.Hand.Add(p.Deck[0]);
            p.Deck.RemoveAt(0);
        }
    }

    private static void Shuffle<T>(IList<T> list, Random rng)
    {
        for (var i = list.Count - 1; i > 0; i--)
        {
            var j = rng.Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    private static void AppendLog(RaptorRoomState state, string msg)
    {
        state.ActionLog.Add(msg);
        if (state.ActionLog.Count > 100) state.ActionLog.RemoveRange(0, state.ActionLog.Count - 100);
    }
}

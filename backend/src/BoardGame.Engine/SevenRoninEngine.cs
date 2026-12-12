using System.Text.Json.Serialization;

namespace BoardGame.Engine;

public sealed record SevenRoninActionResult(bool IsOk, string? Error = null)
{
    public static SevenRoninActionResult Ok() => new(true);
    public static SevenRoninActionResult Fail(string error) => new(false, error);
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum SevenRoninPhase
{
    WaitingForPlayers,
    Deploying,
    GameOver
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum SevenRoninSide
{
    Ronin,
    Ninja
}

public sealed class RoninWarrior
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Ability { get; set; } = string.Empty;
    public int Power { get; set; } = 2;
    public int Hp { get; set; } = 2;
    public int MaxHp { get; set; } = 2;
    public bool IsAlive => Hp > 0;
}

public sealed class VillageAreaState
{
    public int Index { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Icon { get; set; } = string.Empty;
    public string EffectDesc { get; set; } = string.Empty;
    public int Villagers { get; set; } = 2;
    public int LastRoninCount { get; set; }
    public int LastNinjaCount { get; set; }
    public string? LastBattleNote { get; set; }
}

public sealed class SevenRoninPlayer
{
    public string Id { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public bool IsHost { get; set; }
    public bool IsBot { get; set; }
    public bool IsConnected { get; set; } = true;
    public SevenRoninSide Side { get; set; }
    public bool HasSubmittedDeployment { get; set; }
    // For Ninja: areaIndex -> count; For Ronin: areaIndex -> count (or ronin assignments)
    public Dictionary<int, int> PendingNinjaCounts { get; set; } = [];
    public Dictionary<string, int> PendingRoninAreas { get; set; } = [];
}

public sealed class SevenRoninRoomState
{
    public const int MaxRounds = 8;
    public const int MaxNinjasPerRound = 7;

    public string RoomCode { get; set; } = string.Empty;
    public SevenRoninPhase Phase { get; set; } = SevenRoninPhase.WaitingForPlayers;
    public List<SevenRoninPlayer> Players { get; set; } = [];
    public int RoundNumber { get; set; } = 1;

    public List<RoninWarrior> Warriors { get; set; } = [];
    public List<VillageAreaState> Areas { get; set; } = [];
    public int NinjasRemaining { get; set; } = 40;

    public SevenRoninSide? WinningSide { get; set; }
    public string? WinReason { get; set; }
    public List<string> ActionLog { get; set; } = [];
}

public sealed record SevenRoninPlayerPublicDto(
    string Id,
    string DisplayName,
    bool IsHost,
    bool IsBot,
    bool IsConnected,
    SevenRoninSide Side,
    bool HasSubmittedDeployment);

public sealed record SevenRoninPlayerViewDto(
    string RoomCode,
    SevenRoninPhase Phase,
    string ViewerPlayerId,
    SevenRoninSide? MySide,
    bool MyHasSubmitted,
    int RoundNumber,
    int MaxRounds,
    int NinjasRemaining,
    int TotalVillagersAlive,
    int AliveRoninCount,
    IReadOnlyList<RoninWarrior> Warriors,
    IReadOnlyList<VillageAreaState> Areas,
    IReadOnlyList<SevenRoninPlayerPublicDto> Players,
    SevenRoninSide? WinningSide,
    string? WinReason,
    IReadOnlyList<string> ActionLog);

public static class SevenRoninEngine
{
    public const int MinPlayers = 2;
    public const int MaxPlayers = 2;

    public static SevenRoninRoomState CreateRoom(string roomCode, string hostId, string hostName)
    {
        var state = new SevenRoninRoomState
        {
            RoomCode = roomCode.Trim().ToUpperInvariant(),
            Phase = SevenRoninPhase.WaitingForPlayers
        };
        state.Players.Add(new SevenRoninPlayer
        {
            Id = hostId,
            DisplayName = hostName.Trim(),
            IsHost = true,
            IsConnected = true,
            Side = SevenRoninSide.Ronin
        });
        AppendLog(state, $"⚔️ {hostName.Trim()} đã tạo phòng 7 Ronin ({state.RoomCode}).");
        return state;
    }

    public static SevenRoninActionResult AddPlayer(SevenRoninRoomState state, string playerId, string displayName)
    {
        if (state.Phase != SevenRoninPhase.WaitingForPlayers) return SevenRoninActionResult.Fail("Ván đấu đã bắt đầu.");
        if (state.Players.Count >= MaxPlayers) return SevenRoninActionResult.Fail("7 Ronin cần đúng 2 người chơi.");
        if (state.Players.Any(p => p.Id == playerId)) return SevenRoninActionResult.Ok();

        state.Players.Add(new SevenRoninPlayer
        {
            Id = playerId,
            DisplayName = displayName.Trim(),
            IsConnected = true,
            Side = SevenRoninSide.Ninja
        });
        AppendLog(state, $"🥷 {displayName.Trim()} đã tham gia phòng.");
        return SevenRoninActionResult.Ok();
    }

    public static SevenRoninActionResult AddBot(SevenRoninRoomState state, string requesterId)
    {
        var host = state.Players.FirstOrDefault(p => p.Id == requesterId);
        if (host is null || !host.IsHost) return SevenRoninActionResult.Fail("Chỉ chủ phòng mới có thể thêm máy.");
        if (state.Players.Count >= MaxPlayers) return SevenRoninActionResult.Fail("Phòng đã đủ 2 người.");

        state.Players.Add(new SevenRoninPlayer
        {
            Id = $"bot-{Guid.NewGuid():N}"[..12],
            DisplayName = "Bot Tộc Ninja",
            IsBot = true,
            IsConnected = true,
            Side = SevenRoninSide.Ninja
        });
        AppendLog(state, "🤖 Bot Tộc Ninja đã tham gia phòng.");
        return SevenRoninActionResult.Ok();
    }

    public static SevenRoninActionResult StartGame(SevenRoninRoomState state, string requesterId, Random? rng = null)
    {
        var host = state.Players.FirstOrDefault(p => p.Id == requesterId);
        if (host is null || !host.IsHost) return SevenRoninActionResult.Fail("Chỉ chủ phòng mới có thể bắt đầu.");
        if (state.Players.Count != 2) return SevenRoninActionResult.Fail("7 Ronin cần đúng 2 người chơi.");

        rng ??= Random.Shared;
        var flip = rng.Next(2) == 0;
        state.Players[0].Side = flip ? SevenRoninSide.Ronin : SevenRoninSide.Ninja;
        state.Players[1].Side = flip ? SevenRoninSide.Ninja : SevenRoninSide.Ronin;
        foreach (var p in state.Players)
        {
            p.HasSubmittedDeployment = false;
            p.PendingNinjaCounts = [];
            p.PendingRoninAreas = [];
        }

        state.RoundNumber = 1;
        state.NinjasRemaining = 40;
        state.WinningSide = null;
        state.WinReason = null;

        state.Warriors =
        [
            new() { Id = "r1", Name = "Kambei (Thủ lĩnh)", Ability = "Sức mạnh 3 · Dẫn dắt phòng thủ", Power = 3, Hp = 2, MaxHp = 2 },
            new() { Id = "r2", Name = "Kyuzo (Kiếm thánh)", Ability = "Sức mạnh 3 · Chém gọn Ninja", Power = 3, Hp = 2, MaxHp = 2 },
            new() { Id = "r3", Name = "Kikuchiyo (Thiết giáp)", Ability = "3 HP · Cực kỳ bền bỉ", Power = 2, Hp = 3, MaxHp = 3 },
            new() { Id = "r4", Name = "Gorobei (Cung thủ)", Ability = "Sức mạnh 2 · Bắn hạ thêm Ninja", Power = 2, Hp = 2, MaxHp = 2 },
            new() { Id = "r5", Name = "Shichiroji (Thương thủ)", Ability = "Sức mạnh 2 · Giữ vững khu vực", Power = 2, Hp = 2, MaxHp = 2 },
            new() { Id = "r6", Name = "Heihachi (Tăng lữ)", Ability = "Sức mạnh 1 · Hồi phục tốt", Power = 1, Hp = 3, MaxHp = 3 },
            new() { Id = "r7", Name = "Katsushiro (Trinh sát)", Ability = "Sức mạnh 2 · Bảo vệ dân làng", Power = 2, Hp = 2, MaxHp = 2 },
        ];

        state.Areas =
        [
            new() { Index = 0, Name = "Cổng Làng", Icon = "🏯", EffectDesc = "+1 sức phòng thủ cho Ronin", Villagers = 2 },
            new() { Index = 1, Name = "Kho Thóc", Icon = "🌾", EffectDesc = "Mục tiêu ưu tiên của Ninja (2 dân)", Villagers = 2 },
            new() { Index = 2, Name = "Đền Thờ", Icon = "⛩️", EffectDesc = "Ronin đóng ở đây hồi +1 HP sau trận", Villagers = 2 },
            new() { Index = 3, Name = "Tháp Canh", Icon = "🗼", EffectDesc = "Ronin thắng tiêu diệt thêm 1 Ninja", Villagers = 2 },
            new() { Index = 4, Name = "Khu Dân Cư", Icon = "🏠", EffectDesc = "Chứa 3 dân làng cần bảo vệ", Villagers = 3 },
            new() { Index = 5, Name = "Lò Rèn", Icon = "⚒️", EffectDesc = "+1 sát thương của Ronin lên Ninja", Villagers = 1 },
        ];

        state.Phase = SevenRoninPhase.Deploying;
        var roninP = state.Players.First(p => p.Side == SevenRoninSide.Ronin);
        var ninjaP = state.Players.First(p => p.Side == SevenRoninSide.Ninja);
        AppendLog(state, $"⚔️ Ván 7 Ronin bắt đầu! {roninP.DisplayName} thủ làng (7 Ronin) vs {ninjaP.DisplayName} tấn công (40 Ninja). Vòng 1/8!");
        return SevenRoninActionResult.Ok();
    }

    public static SevenRoninActionResult RestartGame(SevenRoninRoomState state, string requesterId, Random? rng = null)
    {
        state.Phase = SevenRoninPhase.WaitingForPlayers;
        return StartGame(state, requesterId, rng);
    }

    public static SevenRoninActionResult SubmitRoninDeployment(
        SevenRoninRoomState state,
        string playerId,
        Dictionary<string, int> warriorToArea)
    {
        if (state.Phase != SevenRoninPhase.Deploying)
            return SevenRoninActionResult.Fail("Hiện không ở giai đoạn phân bổ quân.");
        var player = state.Players.FirstOrDefault(p => p.Id == playerId && p.Side == SevenRoninSide.Ronin);
        if (player is null) return SevenRoninActionResult.Fail("Bạn không phải phe Ronin.");
        if (player.HasSubmittedDeployment) return SevenRoninActionResult.Fail("Bạn đã nộp đội hình vòng này rồi.");

        var alive = state.Warriors.Where(w => w.IsAlive).ToList();
        var cleaned = new Dictionary<string, int>();
        foreach (var w in alive)
        {
            if (!warriorToArea.TryGetValue(w.Id, out var areaIdx) || areaIdx < 0 || areaIdx >= state.Areas.Count)
                return SevenRoninActionResult.Fail($"Hãy bố trí vị trí hợp lệ cho {w.Name}.");
            cleaned[w.Id] = areaIdx;
        }

        player.PendingRoninAreas = cleaned;
        player.HasSubmittedDeployment = true;
        TryResolveRound(state);
        return SevenRoninActionResult.Ok();
    }

    public static SevenRoninActionResult SubmitNinjaDeployment(
        SevenRoninRoomState state,
        string playerId,
        Dictionary<int, int> areaToNinjaCount)
    {
        if (state.Phase != SevenRoninPhase.Deploying)
            return SevenRoninActionResult.Fail("Hiện không ở giai đoạn phân bổ quân.");
        var player = state.Players.FirstOrDefault(p => p.Id == playerId && p.Side == SevenRoninSide.Ninja);
        if (player is null) return SevenRoninActionResult.Fail("Bạn không phải phe Ninja.");
        if (player.HasSubmittedDeployment) return SevenRoninActionResult.Fail("Bạn đã nộp đội hình vòng này rồi.");

        var maxAllowed = Math.Min(SevenRoninRoomState.MaxNinjasPerRound, state.NinjasRemaining);
        var total = 0;
        var cleaned = new Dictionary<int, int>();
        foreach (var kv in areaToNinjaCount)
        {
            if (kv.Key < 0 || kv.Key >= state.Areas.Count || kv.Value < 0)
                return SevenRoninActionResult.Fail("Khu vực hoặc số quân Ninja không hợp lệ.");
            cleaned[kv.Key] = kv.Value;
            total += kv.Value;
        }

        if (total <= 0 || total > maxAllowed)
            return SevenRoninActionResult.Fail($"Phải điều động từ 1 đến {maxAllowed} Ninja trong vòng này (đang chọn {total}).");

        player.PendingNinjaCounts = cleaned;
        player.HasSubmittedDeployment = true;
        TryResolveRound(state);
        return SevenRoninActionResult.Ok();
    }

    private static void TryResolveRound(SevenRoninRoomState state)
    {
        if (!state.Players.All(p => p.HasSubmittedDeployment)) return;

        var roninP = state.Players.First(p => p.Side == SevenRoninSide.Ronin);
        var ninjaP = state.Players.First(p => p.Side == SevenRoninSide.Ninja);

        var ninjasSpentThisRound = 0;
        var extraNinjaKills = 0;

        for (var i = 0; i < state.Areas.Count; i++)
        {
            var area = state.Areas[i];
            var areaRonins = state.Warriors
                .Where(w => w.IsAlive && roninP.PendingRoninAreas.TryGetValue(w.Id, out var a) && a == i)
                .ToList();
            var ninjaCount = ninjaP.PendingNinjaCounts.GetValueOrDefault(i, 0);
            ninjasSpentThisRound += ninjaCount;

            area.LastRoninCount = areaRonins.Count;
            area.LastNinjaCount = ninjaCount;

            if (ninjaCount == 0 && areaRonins.Count == 0)
            {
                area.LastBattleNote = "Yên bình";
                continue;
            }

            if (ninjaCount == 0)
            {
                // Shrine heals Ronin!
                if (i == 2)
                {
                    foreach (var r in areaRonins) r.Hp = Math.Min(r.MaxHp, r.Hp + 1);
                    area.LastBattleNote = "⛩️ Ronin nghỉ ngơi & hồi +1 HP";
                }
                else
                {
                    area.LastBattleNote = "🛡️ Ronin canh gác an toàn";
                }
                continue;
            }

            if (areaRonins.Count == 0)
            {
                // Uncontested Ninja raid kills villagers!
                var killed = Math.Min(area.Villagers, Math.Max(1, ninjaCount / 2));
                area.Villagers -= killed;
                area.LastBattleNote = killed > 0
                    ? $"🔥 {ninjaCount} Ninja càn quét — mất {killed} dân làng!"
                    : $"🥷 {ninjaCount} Ninja tập kích khu vực trống!";
                continue;
            }

            // Battle!
            var roninPower = areaRonins.Sum(r => r.Power) + (i == 0 ? 1 : 0) + (i == 5 ? 1 : 0);
            if (roninPower >= ninjaCount)
            {
                if (i == 3) extraNinjaKills++;
                if (i == 2) foreach (var r in areaRonins) r.Hp = Math.Min(r.MaxHp, r.Hp + 1);
                area.LastBattleNote = $"⚔️ Ronin ({roninPower}) đẩy lùi {ninjaCount} Ninja!";
            }
            else
            {
                // Ninjas overwhelm -> Ronin takes 1 HP damage & 1 villager lost if any
                var frontRonin = areaRonins.OrderBy(r => r.Hp).First();
                frontRonin.Hp = Math.Max(0, frontRonin.Hp - 1);
                var vLost = area.Villagers > 0 ? 1 : 0;
                area.Villagers -= vLost;
                area.LastBattleNote = $"💥 {ninjaCount} Ninja áp đảo! {frontRonin.Name} -1 HP" + (vLost > 0 ? " & mất 1 dân!" : "!");
            }
        }

        state.NinjasRemaining = Math.Max(0, state.NinjasRemaining - ninjasSpentThisRound - extraNinjaKills);
        AppendLog(state, $"⚔️ Kết thúc Vòng {state.RoundNumber}: Ninja đã tung {ninjasSpentThisRound} quân (còn {state.NinjasRemaining}), Dân làng còn {state.Areas.Sum(a => a.Villagers)}, Ronin sống {state.Warriors.Count(w => w.IsAlive)}/7.");

        // Reset deployment flags
        foreach (var p in state.Players)
        {
            p.HasSubmittedDeployment = false;
            p.PendingNinjaCounts = [];
            p.PendingRoninAreas = [];
        }

        // Check Victory Conditions
        var totalVillagers = state.Areas.Sum(a => a.Villagers);
        var aliveRonin = state.Warriors.Count(w => w.IsAlive);

        if (totalVillagers <= 0 || aliveRonin <= 0)
        {
            state.Phase = SevenRoninPhase.GameOver;
            state.WinningSide = SevenRoninSide.Ninja;
            state.WinReason = totalVillagers <= 0
                ? "🥷 PHE NINJA CHIẾN THẮNG! Ngôi làng đã thất thủ hoàn toàn!"
                : "🥷 PHE NINJA CHIẾN THẮNG! Toàn bộ 7 Ronin đã ngã xuống!";
            AppendLog(state, state.WinReason);
            return;
        }

        if (state.NinjasRemaining <= 0 || state.RoundNumber >= SevenRoninRoomState.MaxRounds)
        {
            state.Phase = SevenRoninPhase.GameOver;
            state.WinningSide = SevenRoninSide.Ronin;
            state.WinReason = $"⚔️ PHE 7 RONIN CHIẾN THẮNG! Bảo vệ thành công ngôi làng ({totalVillagers} dân sống sót)!";
            AppendLog(state, state.WinReason);
            return;
        }

        state.RoundNumber++;
    }

    public static bool StepOneBotAction(SevenRoninRoomState state, Random? rng = null)
    {
        if (state.Phase != SevenRoninPhase.Deploying) return false;
        rng ??= Random.Shared;

        var bot = state.Players.FirstOrDefault(p => p.IsBot && !p.HasSubmittedDeployment);
        if (bot is null) return false;

        if (bot.Side == SevenRoninSide.Ninja)
        {
            var budget = Math.Min(SevenRoninRoomState.MaxNinjasPerRound, state.NinjasRemaining);
            var counts = new Dictionary<int, int>();
            var targetAreas = state.Areas
                .OrderByDescending(a => a.Villagers)
                .ThenBy(_ => rng.Next())
                .Take(2)
                .Select(a => a.Index)
                .ToList();
            for (var i = 0; i < budget; i++)
            {
                var idx = targetAreas[i % targetAreas.Count];
                counts[idx] = counts.GetValueOrDefault(idx, 0) + 1;
            }
            return SubmitNinjaDeployment(state, bot.Id, counts).IsOk;
        }
        else
        {
            var assign = new Dictionary<string, int>();
            var alive = state.Warriors.Where(w => w.IsAlive).ToList();
            var prioritized = state.Areas.OrderByDescending(a => a.Villagers).Select(a => a.Index).ToList();
            for (var i = 0; i < alive.Count; i++)
            {
                assign[alive[i].Id] = prioritized[i % prioritized.Count];
            }
            return SubmitRoninDeployment(state, bot.Id, assign).IsOk;
        }
    }

    public static SevenRoninPlayerViewDto ToPlayerView(SevenRoninRoomState state, string viewerId)
    {
        var viewer = state.Players.FirstOrDefault(p => p.Id == viewerId);
        var isStarted = state.Phase != SevenRoninPhase.WaitingForPlayers;
        return new SevenRoninPlayerViewDto(
            state.RoomCode,
            state.Phase,
            viewerId,
            isStarted ? viewer?.Side : null,
            viewer?.HasSubmittedDeployment ?? false,
            state.RoundNumber,
            SevenRoninRoomState.MaxRounds,
            state.NinjasRemaining,
            state.Areas.Sum(a => a.Villagers),
            state.Warriors.Count(w => w.IsAlive),
            state.Warriors.ToList(),
            state.Areas.ToList(),
            state.Players.Select(p => new SevenRoninPlayerPublicDto(
                p.Id, p.DisplayName, p.IsHost, p.IsBot, p.IsConnected, p.Side, p.HasSubmittedDeployment)).ToList(),
            state.WinningSide,
            state.WinReason,
            state.ActionLog.TakeLast(40).ToList());
    }

    private static void AppendLog(SevenRoninRoomState state, string msg)
    {
        state.ActionLog.Add(msg);
        if (state.ActionLog.Count > 100) state.ActionLog.RemoveRange(0, state.ActionLog.Count - 100);
    }
}

using System.Text.Json.Serialization;

namespace BoardGame.Engine;

public sealed record WerewolfActionResult(bool IsOk, string? Error = null)
{
    public static WerewolfActionResult Ok() => new(true);
    public static WerewolfActionResult Fail(string error) => new(false, error);
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum WerewolfPhase
{
    WaitingForPlayers,
    NightActions,   // Cupid (N1), Bodyguard, Wolves, Seer, WolfSeer act in parallel
    NightWitch,     // Witch sees wolf victim(s) and decides Heal / Poison
    HunterRevenge,  // Dead Hunter picks 1 player to shoot
    DayDiscussion,  // Players discuss via Mic/Chat
    DayVoting,      // Alive players vote to lynch or skip
    GameOver
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum WerewolfFaction
{
    Villager,
    Werewolf,
    Neutral
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum WerewolfRole
{
    // Werewolf Faction (4)
    Werewolf,       // Ma Sói
    AlphaWolf,      // Sói Nguyền (1x turn victim into Werewolf)
    WolfCub,        // Sói Con (when killed, wolves bite 2 next night)
    WolfSeer,       // Sói Tiên Tri (sees exact role of 1 player/night)

    // Villager Faction (9)
    Villager,       // Dân Làng
    Seer,           // Tiên Tri (sees Faction: Wolf vs Villager)
    Bodyguard,      // Bảo Vệ (protects 1/night, no back-to-back)
    Witch,          // Phù Thủy (1 Heal + 1 Poison)
    Hunter,         // Thợ Săn (shoots 1 on death)
    Elder,          // Già Làng (survives 1st wolf bite)
    Knight,         // Hiệp Sĩ (if bitten & killed by wolves, drags 1 wolf down)
    Cupid,          // Thần Tình Yêu (Night 1 links 2 Lovers)
    Mayor,          // Thị Trưởng (day vote counts as 2)

    // Neutral Faction (1)
    Jester          // Chán Đời (wins immediately if lynched!)
}

public sealed class WerewolfPlayer
{
    public string Id { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public int SeatIndex { get; set; }
    public bool IsHost { get; set; }
    public bool IsBot { get; set; }
    public bool IsConnected { get; set; } = true;

    public WerewolfRole Role { get; set; } = WerewolfRole.Villager;
    public WerewolfFaction Faction { get; set; } = WerewolfFaction.Villager;
    public bool IsAlive { get; set; } = true;

    // Role-specific persistent states
    public bool ElderShieldUsed { get; set; }
    public bool AlphaCurseUsed { get; set; }
    public bool WitchHealUsed { get; set; }
    public bool WitchPoisonUsed { get; set; }
    public string? LastProtectedPlayerId { get; set; }
    public string? LoverPartnerId { get; set; }
}

public sealed class WerewolfRoomState
{
    public string RoomCode { get; set; } = string.Empty;
    public WerewolfPhase Phase { get; set; } = WerewolfPhase.WaitingForPlayers;
    public List<WerewolfPlayer> Players { get; set; } = [];
    public List<WerewolfRole> ConfiguredRoles { get; set; } = [];

    public int DayNumber { get; set; } = 1;
    public int WolvesBitesAllowedTonight { get; set; } = 1;
    public bool WolfCubDiedLastCycle { get; set; }

    // Night 1 / Night Actions
    public bool CupidLinked { get; set; }
    public Dictionary<string, string> WolfTargetVotes { get; set; } = []; // wolfId -> targetId
    public string? WolfSecondTargetId { get; set; } // when WolfCub died -> 2nd bite
    public bool AlphaWantsCurseTonight { get; set; }
    public string? ProtectedTonightId { get; set; }
    public bool BodyguardActed { get; set; }
    public bool SeerActed { get; set; }
    public bool WolfSeerActed { get; set; }
    public Dictionary<string, List<string>> PrivateIntel { get; set; } = []; // playerId -> secret messages

    // Night Witch
    public List<string> PendingWolfVictimIds { get; set; } = [];
    public bool WitchActed { get; set; }
    public string? WitchSavedId { get; set; }
    public string? WitchPoisonedId { get; set; }

    // Hunter Revenge
    public Queue<string> PendingHunterIds { get; set; } = new();
    public WerewolfPhase PhaseAfterHunter { get; set; } = WerewolfPhase.DayDiscussion;

    // Day Voting
    public Dictionary<string, string?> DayVotes { get; set; } = []; // voterId -> targetId (null = skip)
    public string? LastNightAnnouncement { get; set; }
    public string? LastDayAnnouncement { get; set; }

    public WerewolfFaction? WinningFaction { get; set; }
    public string? WinnerPlayerId { get; set; } // for Jester win
    public string? WinSummary { get; set; }
    public List<string> ActionLog { get; set; } = [];
}

public sealed record WerewolfPlayerPublicDto(
    string Id,
    string DisplayName,
    int SeatIndex,
    bool IsHost,
    bool IsBot,
    bool IsConnected,
    bool IsAlive,
    bool IsWolfTeammate,
    bool IsMyLover,
    bool HasVotedDay,
    int VotesReceived,
    WerewolfRole? RevealedRole,
    WerewolfFaction? RevealedFaction);

public sealed record WerewolfPlayerViewDto(
    string RoomCode,
    WerewolfPhase Phase,
    string ViewerPlayerId,
    int DayNumber,
    WerewolfRole? MyRole,
    WerewolfFaction? MyFaction,
    bool MyIsAlive,
    string? MyLoverName,
    IReadOnlyList<string> MyPrivateIntel,
    IReadOnlyList<WerewolfRole> ConfiguredRoles,
    // Action flags for viewer
    bool NeedsCupidAction,
    bool NeedsBodyguardAction,
    string? LastProtectedPlayerId,
    bool NeedsWolfAction,
    bool CanUseAlphaCurse,
    bool AlphaWantsCurseTonight,
    int WolvesBitesAllowedTonight,
    Dictionary<string, string> WolfTargetVotes, // only populated for wolves!
    bool NeedsSeerAction,
    bool NeedsWolfSeerAction,
    bool NeedsWitchAction,
    bool WitchCanHeal,
    bool WitchCanPoison,
    IReadOnlyList<string> WitchSeesVictimIds,
    bool NeedsHunterAction,
    bool MyHasVotedDay,
    string? MyDayVoteTargetId,
    string? LastNightAnnouncement,
    string? LastDayAnnouncement,
    IReadOnlyList<WerewolfPlayerPublicDto> Players,
    WerewolfFaction? WinningFaction,
    string? WinSummary,
    IReadOnlyList<string> ActionLog);

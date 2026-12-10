using BoardGame.Engine.Models;

namespace BoardGame.Engine.Ninja;

public sealed record NinjaIntelEntry(
    string TargetPlayerId,
    NinjaHouse House,
    int Rank,
    string? SeenCardTitle = null);

public sealed class NinjaPlayerState
{
    public string PlayerId { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string ReconnectToken { get; set; } = string.Empty;
    public bool IsHost { get; set; }
    public bool IsBot { get; set; }
    public bool IsConnected { get; set; } = true;
    public bool IsAlive { get; set; } = true;
    public int HonorPoints { get; set; }
    public HouseCard HouseCard { get; set; } = new(NinjaHouse.Lotus, 1);
    public bool IsHousePubliclyRevealed { get; set; }
    public List<NinjaCard> DraftPack { get; set; } = [];
    public List<NinjaCard> Hand { get; set; } = [];
    public bool HasSubmittedDraft { get; set; }
    public bool HasActedThisNightStep { get; set; }
    public List<NinjaIntelEntry> KnownIntel { get; set; } = [];
}

public sealed class ShinobiPendingState
{
    public string ActorPlayerId { get; set; } = string.Empty;
    public string TargetPlayerId { get; set; } = string.Empty;
    public HouseCard TargetHouse { get; set; } = new(NinjaHouse.Lotus, 1);
}

public sealed class NinjaGameState
{
    public string RoomCode { get; set; } = string.Empty;
    public int StateVersion { get; set; }
    public int RoundNumber { get; set; }
    public NinjaPhase Phase { get; set; } = NinjaPhase.WaitingForPlayers;
    public NinjaNightStep CurrentNightStep { get; set; } = NinjaNightStep.Spy;
    public string? ActiveNightPlayerId { get; set; }
    public List<NinjaPlayerState> Players { get; set; } = [];
    public List<NinjaCard> Deck { get; set; } = [];
    public List<NinjaCard> DiscardPile { get; set; } = [];
    public ShinobiPendingState? ShinobiPending { get; set; }
    public string? LastRoundSummary { get; set; }
    public List<string> WinnerPlayerIds { get; set; } = [];
    public List<GameEvent> EventLog { get; set; } = [];
    public int NextCardSeq { get; set; } = 1;
    public long NextEventSeq { get; set; } = 1;
}

public sealed record NinjaPlayerPublicView(
    string PlayerId,
    string DisplayName,
    bool IsHost,
    bool IsBot,
    bool IsConnected,
    bool IsAlive,
    int HonorPoints,
    HouseCard? RevealedHouse,
    NinjaIntelEntry? MyIntelOnPlayer,
    int HandCount,
    bool HasSubmittedDraft,
    bool IsActiveNightActor);

public sealed record ShinobiDecisionView(
    string ActorPlayerId,
    string TargetPlayerId,
    HouseCard? TargetHouse);

public sealed record NinjaPlayerViewState(
    string RoomCode,
    int StateVersion,
    int RoundNumber,
    string Phase,
    string CurrentNightStep,
    string? ActiveNightPlayerId,
    string ViewerPlayerId,
    HouseCard? MyHouseCard,
    IReadOnlyList<NinjaPlayerPublicView> Players,
    IReadOnlyList<NinjaCard> MyDraftPack,
    IReadOnlyList<NinjaCard> MyHand,
    bool HasViewerSubmittedDraft,
    ShinobiDecisionView? ShinobiDecision,
    string? LastRoundSummary,
    IReadOnlyList<string> WinnerPlayerIds,
    IReadOnlyList<GameEvent> EventLog);

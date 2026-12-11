using BoardGame.Engine.Models;

namespace BoardGame.Engine.Bang;

public sealed class BangPlayerState
{
    public string PlayerId { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string ReconnectToken { get; set; } = string.Empty;
    public bool IsHost { get; set; }
    public bool IsBot { get; set; }
    public bool IsConnected { get; set; } = true;
    public bool IsAlive { get; set; } = true;
    public BangRole Role { get; set; } = BangRole.Outlaw;
    public BangCharacterId Character { get; set; } = BangCharacterId.WillyTheKid;
    public List<BangCharacterId> CharacterChoices { get; set; } = [];
    public bool HasChosenCharacter { get; set; }
    public int Hp { get; set; } = 4;
    public int MaxHp { get; set; } = 4;
    public List<BangCard> Hand { get; set; } = [];
    public BangCard? Weapon { get; set; }
    public List<BangCard> Equipment { get; set; } = [];
}

public enum BangResponseKind
{
    BangAttack,
    GatlingAttack,
    IndiansAttack,
    DuelChallenge
}

public sealed class BangPendingResponse
{
    public BangResponseKind Kind { get; set; }
    public string SourcePlayerId { get; set; } = string.Empty;
    public string TargetPlayerId { get; set; } = string.Empty;
    public int RequiredMissedCount { get; set; } = 1;
    public int MissedPlayedSoFar { get; set; }
    public int BarrelChecksUsed { get; set; }
    public List<string> RemainingTargetPlayerIds { get; set; } = [];
    public string? DuelOtherPlayerId { get; set; }
}

public sealed class BangGeneralStoreState
{
    public List<BangCard> OfferedCards { get; set; } = [];
    public List<string> PickingOrderPlayerIds { get; set; } = [];
}

public sealed class BangGameState
{
    public string RoomCode { get; set; } = string.Empty;
    public int StateVersion { get; set; }
    public BangPhase Phase { get; set; } = BangPhase.WaitingForPlayers;
    public List<BangPlayerState> Players { get; set; } = [];

    /// <summary>
    /// Index 0 is the TOP of the draw pile.
    /// </summary>
    public List<BangCard> DrawPile { get; set; } = [];

    /// <summary>
    /// Last element is the most recently discarded card.
    /// </summary>
    public List<BangCard> DiscardPile { get; set; } = [];

    public int CurrentTurnPlayerIndex { get; set; }
    public int BangsPlayedThisTurn { get; set; }
    public HashSet<string> EnabledExpansions { get; set; } = [];
    public BangPendingResponse? PendingResponse { get; set; }
    public BangGeneralStoreState? GeneralStore { get; set; }
    public string? WinningTeam { get; set; }
    public List<GameEvent> EventLog { get; set; } = [];
    public int NextCardSeq { get; set; } = 1;
    public long NextEventSeq { get; set; } = 1;
}

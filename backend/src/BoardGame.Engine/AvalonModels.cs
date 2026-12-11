using System.Text.Json.Serialization;

namespace BoardGame.Engine;

public sealed record AvalonActionResult(bool IsOk, string? Error = null)
{
    public static AvalonActionResult Ok() => new(true);
    public static AvalonActionResult Fail(string error) => new(false, error);
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum AvalonPhase
{
    WaitingForPlayers,
    TeamBuilding,
    TeamVoting,
    QuestExecution,
    LadyOfTheLake,
    Assassination,
    GameOver
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum AvalonAlignment
{
    Good,
    Evil
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum AvalonRole
{
    Merlin,
    Percival,
    LoyalServant,
    Assassin,
    Morgana,
    Mordred,
    Oberon,
    Minion
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum AvalonQuestOutcome
{
    Pending,
    Succeeded,
    Failed
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum AvalonKnownTag
{
    Evil,
    MerlinOrMorgana,
    EvilTeammate,
    LadyCheckedGood,
    LadyCheckedEvil
}

public sealed record AvalonLadyCheckRecord(
    string InspectorPlayerId,
    string TargetPlayerId,
    AvalonAlignment TargetAlignment);

public sealed class AvalonPlayer
{
    public string Id { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public int SeatIndex { get; set; }
    public bool IsHost { get; set; }
    public bool IsBot { get; set; }
    public bool IsConnected { get; set; } = true;
    public AvalonRole Role { get; set; } = AvalonRole.LoyalServant;
    public AvalonAlignment Alignment { get; set; } = AvalonAlignment.Good;
}

public sealed class AvalonQuestRecord
{
    public int QuestNumber { get; set; } // 1..5
    public int RequiredTeamSize { get; set; }
    public int RequiredFails { get; set; } = 1;
    public AvalonQuestOutcome Outcome { get; set; } = AvalonQuestOutcome.Pending;
    public List<string> TeamPlayerIds { get; set; } = [];
    public int SuccessVotes { get; set; }
    public int FailVotes { get; set; }
}

public sealed class AvalonVoteRoundRecord
{
    public int QuestNumber { get; set; }
    public int ProposalNumber { get; set; } // 1..5
    public string LeaderPlayerId { get; set; } = string.Empty;
    public List<string> ProposedTeamIds { get; set; } = [];
    public int ApproveCount { get; set; }
    public int RejectCount { get; set; }
    public Dictionary<string, bool> Votes { get; set; } = [];
    public bool Approved { get; set; }
}

public sealed class AvalonRoomState
{
    public string RoomCode { get; set; } = string.Empty;
    public AvalonPhase Phase { get; set; } = AvalonPhase.WaitingForPlayers;
    public List<AvalonPlayer> Players { get; set; } = [];

    public int LeaderIndex { get; set; }
    public int CurrentQuestIndex { get; set; } // 0..4
    public int RejectedProposalsCount { get; set; } // 0..5

    public List<AvalonQuestRecord> Quests { get; set; } = [];
    public List<string> ProposedTeamIds { get; set; } = [];
    public Dictionary<string, bool> CurrentTeamVotes { get; set; } = []; // playerId -> approve
    public Dictionary<string, bool> CurrentQuestCards { get; set; } = []; // playerId -> success (true) / fail (false)

    public List<AvalonVoteRoundRecord> VoteHistory { get; set; } = [];
    public HashSet<string> EnabledExpansions { get; set; } = [];
    public bool LadyOfTheLakeEnabled => EnabledExpansions.Contains("avalon-lady");
    public string? LadyHolderPlayerId { get; set; }
    public List<string> LadyPreviousHolderIds { get; set; } = [];
    public List<AvalonLadyCheckRecord> LadyChecks { get; set; } = [];
    public string? AssassinatedPlayerId { get; set; }
    public AvalonAlignment? WinningAlignment { get; set; }
    public string? WinReason { get; set; }

    public List<string> ActionLog { get; set; } = [];
}

public sealed record AvalonKnownIntelDto(
    string PlayerId,
    string DisplayName,
    AvalonKnownTag Tag);

public sealed record AvalonPlayerPublicDto(
    string Id,
    string DisplayName,
    int SeatIndex,
    bool IsHost,
    bool IsBot,
    bool IsConnected,
    bool IsLeader,
    bool IsOnProposedTeam,
    bool HasVoted,
    bool? LastVote,
    bool HasSubmittedQuestCard,
    AvalonRole? RevealedRole,
    AvalonAlignment? RevealedAlignment,
    AvalonKnownTag? KnownTag,
    bool HasLadyToken,
    bool WasLadyHolder);

public sealed record AvalonPlayerViewDto(
    string RoomCode,
    AvalonPhase Phase,
    string ViewerPlayerId,
    AvalonRole? MyRole,
    AvalonAlignment? MyAlignment,
    IReadOnlyList<AvalonKnownIntelDto> KnownIntel,
    int LeaderIndex,
    string? LeaderPlayerId,
    int CurrentQuestIndex,
    int RejectedProposalsCount,
    int GoodScore,
    int EvilScore,
    IReadOnlyList<AvalonQuestRecord> Quests,
    IReadOnlyList<string> ProposedTeamIds,
    bool MyHasVoted,
    bool? MyVote,
    bool MyOnMission,
    bool MyHasSubmittedQuestCard,
    bool CanPlayFail,
    bool CanAssassinate,
    bool LadyOfTheLakeEnabled,
    string? LadyHolderPlayerId,
    bool CanUseLadyOfTheLake,
    IReadOnlyList<AvalonPlayerPublicDto> Players,
    AvalonVoteRoundRecord? LastVoteRound,
    IReadOnlyList<AvalonVoteRoundRecord> VoteHistory,
    string? AssassinatedPlayerId,
    AvalonAlignment? WinningAlignment,
    string? WinReason,
    IReadOnlyList<string> ActionLog);

using BoardGame.Engine.Models;

namespace BoardGame.Engine.Bang;

public sealed record BangPlayerPublicView(
    string PlayerId,
    string DisplayName,
    bool IsHost,
    bool IsBot,
    bool IsConnected,
    bool IsAlive,
    string? RevealedRole,
    string CharacterId,
    string CharacterName,
    string CharacterAbility,
    int Hp,
    int MaxHp,
    int HandCount,
    BangCard? Weapon,
    IReadOnlyList<BangCard> Equipment,
    bool IsCurrentTurn,
    int? DistanceFromViewer);

public sealed record BangPendingResponseView(
    string Kind,
    string SourcePlayerId,
    string TargetPlayerId,
    int RequiredMissedCount,
    int MissedPlayedSoFar,
    bool CanUseBarrel);

public sealed record BangCharacterOptionView(
    string CharacterId,
    string Name,
    int BaseHp,
    string AbilityText);

public sealed record BangGeneralStoreView(
    IReadOnlyList<BangCard> OfferedCards,
    string? CurrentPickerPlayerId);

public sealed record BangPlayerViewState(
    string RoomCode,
    int StateVersion,
    string Phase,
    string ViewerPlayerId,
    string? MyRole,
    IReadOnlyList<BangCharacterOptionView>? MyCharacterChoices,
    int WaitingForCharacterPickCount,
    IReadOnlyList<BangPlayerPublicView> Players,
    IReadOnlyList<BangCard> MyHand,
    int ViewerWeaponRange,
    int BangsPlayedThisTurn,
    bool CanPlayUnlimitedBangs,
    int DrawPileCount,
    BangCard? TopDiscardCard,
    int DiscardPileCount,
    string? CurrentTurnPlayerId,
    BangPendingResponseView? PendingResponse,
    BangGeneralStoreView? GeneralStore,
    string? WinningTeam,
    IReadOnlyList<GameEvent> EventLog);

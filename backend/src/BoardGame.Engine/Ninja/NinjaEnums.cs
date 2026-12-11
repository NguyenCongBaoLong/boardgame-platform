namespace BoardGame.Engine.Ninja;

public enum NinjaPhase
{
    WaitingForPlayers,
    DraftStep1,
    DraftStep2,
    NightPhase,
    ShinobiDecision,
    RoundReveal,
    GameOver
}

public enum NinjaNightStep
{
    Spy = 1,
    Mystic = 2,
    Trickster = 3,
    BlindAssassin = 4,
    Shinobi = 5
}

public enum NinjaHouse
{
    Lotus,
    Crane,
    Ronin
}

public enum NinjaCardType
{
    Spy,
    Mystic,
    TricksterSwap,
    TricksterReveal,
    BlindAssassin,
    Shinobi,
    MirrorMonk,
    Martyr,
    Mastermind
}

public sealed record HouseCard(NinjaHouse House, int Rank);

public sealed record NinjaCard(string Id, NinjaCardType Type, int Priority = 0);

public static class NinjaCatalog
{
    public static NinjaNightStep? GetNightStep(NinjaCardType type) => type switch
    {
        NinjaCardType.Spy => NinjaNightStep.Spy,
        NinjaCardType.Mystic => NinjaNightStep.Mystic,
        NinjaCardType.TricksterSwap or NinjaCardType.TricksterReveal => NinjaNightStep.Trickster,
        NinjaCardType.BlindAssassin => NinjaNightStep.BlindAssassin,
        NinjaCardType.Shinobi => NinjaNightStep.Shinobi,
        _ => null
    };

    public static string GetHouseName(NinjaHouse house) => house switch
    {
        NinjaHouse.Lotus => "Gia tộc Sen (Lotus)",
        NinjaHouse.Crane => "Gia tộc Hạc (Crane)",
        NinjaHouse.Ronin => "Lãng khách (Ronin)",
        _ => house.ToString()
    };

    public static string GetCardName(NinjaCardType type) => type switch
    {
        NinjaCardType.Spy => "Spy (Điệp viên)",
        NinjaCardType.Mystic => "Mystic (Tiên tri)",
        NinjaCardType.TricksterSwap => "Shapeshifter (Tráo gia tộc)",
        NinjaCardType.TricksterReveal => "Troublemaker (Lật gia tộc)",
        NinjaCardType.BlindAssassin => "Blind Assassin (Sát thủ mù)",
        NinjaCardType.Shinobi => "Shinobi (Thượng nhẫn)",
        NinjaCardType.MirrorMonk => "Mirror Monk (Phản sát)",
        NinjaCardType.Martyr => "Martyr (Tử vì đạo)",
        NinjaCardType.Mastermind => "Mastermind (Chủ mưu)",
        _ => type.ToString()
    };
}

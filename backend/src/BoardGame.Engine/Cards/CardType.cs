namespace BoardGame.Engine.Cards;

public enum CardType
{
    ExplodingKitten,
    Defuse,
    Nope,
    Skip,
    Attack,
    Shuffle,
    SeeTheFuture,
    Favor,
    TacoCat,
    BeardCat,
    HairyPotatoCat,
    Cattermelon,
    RainbowRalphingCat,
    // Imploding Kittens Expansion
    ImplodingKitten,
    Reverse,
    DrawFromTheBottom,
    FeralCat,
    // Streaking Kittens Expansion
    StreakingKitten,
    SuperSkip,
    SwapTopAndBottom,
    SeeTheFuture5x
}

public static class CardCatalog
{
    public static bool IsCatCard(CardType type) => type is
        CardType.TacoCat or
        CardType.BeardCat or
        CardType.HairyPotatoCat or
        CardType.Cattermelon or
        CardType.RainbowRalphingCat or
        CardType.FeralCat;

    public static string GetDisplayName(CardType type) => type switch
    {
        CardType.ExplodingKitten => "Exploding Kitten",
        CardType.Defuse => "Defuse",
        CardType.Nope => "Nope",
        CardType.Skip => "Skip",
        CardType.Attack => "Attack",
        CardType.Shuffle => "Shuffle",
        CardType.SeeTheFuture => "See The Future",
        CardType.Favor => "Favor",
        CardType.TacoCat => "Taco Cat",
        CardType.BeardCat => "Beard Cat",
        CardType.HairyPotatoCat => "Hairy Potato Cat",
        CardType.Cattermelon => "Cattermelon",
        CardType.RainbowRalphingCat => "Rainbow Ralphing Cat",
        CardType.ImplodingKitten => "Imploding Kitten",
        CardType.Reverse => "Reverse",
        CardType.DrawFromTheBottom => "Draw From The Bottom",
        CardType.FeralCat => "Feral Cat",
        CardType.StreakingKitten => "Streaking Kitten",
        CardType.SuperSkip => "Super Skip",
        CardType.SwapTopAndBottom => "Swap Top & Bottom",
        CardType.SeeTheFuture5x => "See The Future (5x)",
        _ => type.ToString()
    };
}

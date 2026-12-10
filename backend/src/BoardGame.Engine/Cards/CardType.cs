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
    RainbowRalphingCat
}

public static class CardCatalog
{
    public static bool IsCatCard(CardType type) => type is
        CardType.TacoCat or
        CardType.BeardCat or
        CardType.HairyPotatoCat or
        CardType.Cattermelon or
        CardType.RainbowRalphingCat;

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
        _ => type.ToString()
    };
}

namespace BoardGame.Engine.Bang;

public sealed record BangCard(
    string Id,
    BangCardType Type,
    BangSuit Suit,
    int Rank)
{
    public string RankLabel => Rank switch
    {
        11 => "J",
        12 => "Q",
        13 => "K",
        14 => "A",
        _ => Rank.ToString()
    };
}

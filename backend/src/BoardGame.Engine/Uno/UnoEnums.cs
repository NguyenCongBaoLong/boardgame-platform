namespace BoardGame.Engine.Uno;

public enum UnoPhase
{
    WaitingForPlayers,
    Playing,
    GameOver
}

public enum UnoColor
{
    Red,
    Yellow,
    Green,
    Blue,
    Wild
}

public enum UnoCardValue
{
    Zero,
    One,
    Two,
    Three,
    Four,
    Five,
    Six,
    Seven,
    Eight,
    Nine,
    Skip,
    Reverse,
    DrawTwo,
    Wild,
    WildDrawFour,
    // UNO No Mercy Expansion
    WildDrawSix,
    WildDrawTen
}

public sealed record UnoCard(string Id, UnoColor Color, UnoCardValue Value);

public static class UnoCatalog
{
    public static string GetColorName(UnoColor color) => color switch
    {
        UnoColor.Red => "Đỏ",
        UnoColor.Yellow => "Vàng",
        UnoColor.Green => "Xanh lá",
        UnoColor.Blue => "Xanh dương",
        UnoColor.Wild => "Đổi màu",
        _ => color.ToString()
    };

    public static string GetValueLabel(UnoCardValue value) => value switch
    {
        UnoCardValue.Zero => "0",
        UnoCardValue.One => "1",
        UnoCardValue.Two => "2",
        UnoCardValue.Three => "3",
        UnoCardValue.Four => "4",
        UnoCardValue.Five => "5",
        UnoCardValue.Six => "6",
        UnoCardValue.Seven => "7",
        UnoCardValue.Eight => "8",
        UnoCardValue.Nine => "9",
        UnoCardValue.Skip => "Cấm lượt",
        UnoCardValue.Reverse => "Đảo chiều",
        UnoCardValue.DrawTwo => "+2",
        UnoCardValue.Wild => "Đổi màu",
        UnoCardValue.WildDrawFour => "+4",
        UnoCardValue.WildDrawSix => "+6",
        UnoCardValue.WildDrawTen => "+10",
        _ => value.ToString()
    };
}

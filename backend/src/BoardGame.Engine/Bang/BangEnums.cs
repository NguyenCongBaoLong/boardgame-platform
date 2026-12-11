namespace BoardGame.Engine.Bang;

public enum BangPhase
{
    WaitingForPlayers,
    TurnPlay,
    PendingResponse,
    PendingGeneralStore,
    TurnDiscard,
    GameOver
}

public enum BangRole
{
    Sheriff,
    Deputy,
    Outlaw,
    Renegade
}

public enum BangSuit
{
    Spades,
    Hearts,
    Diamonds,
    Clubs
}

public enum BangCardType
{
    // Brown (Instant)
    Bang,
    Missed,
    Beer,
    Saloon,
    Stagecoach,
    WellsFargo,
    Panic,
    CatBalou,
    Gatling,
    Indians,
    Duel,
    GeneralStore,

    // Blue (Equipment / Delayed)
    Volcanic,
    Schofield,
    Remington,
    RevCarabine,
    Winchester,
    Barrel,
    Mustang,
    Scope,
    Jail,
    Dynamite,

    // Dodge City Expansion Cards
    Dodge,
    Punch,
    Springfield,
    Tequila,
    Whisky,
    Brawl,
    PonyExpress
}

public enum BangCharacterId
{
    WillyTheKid,
    CalamityJanet,
    PaulRegret,
    RoseDoolan,
    BartCassidy,
    ElGringo,
    SuzyLafayette,
    SlabTheKiller,
    // Dodge City Characters
    ApacheKid,
    BillNoface,
    ElenaFuente,
    MollyStark
}

public sealed record BangCharacterInfo(
    BangCharacterId Id,
    string Name,
    int BaseHp,
    string AbilityText);

public static class BangCatalog
{
    public static readonly IReadOnlyDictionary<BangCharacterId, BangCharacterInfo> Characters =
        new Dictionary<BangCharacterId, BangCharacterInfo>
        {
            [BangCharacterId.WillyTheKid] = new(
                BangCharacterId.WillyTheKid,
                "Willy the Kid",
                4,
                "Được bắn không giới hạn số lá BANG! trong lượt."),
            [BangCharacterId.CalamityJanet] = new(
                BangCharacterId.CalamityJanet,
                "Calamity Janet",
                4,
                "Có thể dùng lá BANG! thay cho Missed! và ngược lại."),
            [BangCharacterId.PaulRegret] = new(
                BangCharacterId.PaulRegret,
                "Paul Regret",
                3,
                "Người khác luôn nhìn thấy bạn ở khoảng cách +1."),
            [BangCharacterId.RoseDoolan] = new(
                BangCharacterId.RoseDoolan,
                "Rose Doolan",
                4,
                "Bạn luôn nhìn thấy mọi người khác ở khoảng cách -1."),
            [BangCharacterId.BartCassidy] = new(
                BangCharacterId.BartCassidy,
                "Bart Cassidy",
                4,
                "Mỗi khi mất 1 máu, lập tức rút 1 lá bài."),
            [BangCharacterId.ElGringo] = new(
                BangCharacterId.ElGringo,
                "El Gringo",
                3,
                "Mỗi khi bị người khác làm mất 1 máu, rút ngẫu nhiên 1 lá từ tay họ."),
            [BangCharacterId.SuzyLafayette] = new(
                BangCharacterId.SuzyLafayette,
                "Suzy Lafayette",
                4,
                "Ngay khi hết bài trên tay, lập tức rút 1 lá bài mới."),
            [BangCharacterId.SlabTheKiller] = new(
                BangCharacterId.SlabTheKiller,
                "Slab the Killer",
                4,
                "Đối thủ cần tới 2 lá Missed! để né lá BANG! của bạn."),
            [BangCharacterId.ApacheKid] = new(
                BangCharacterId.ApacheKid,
                "Apache Kid",
                3,
                "[Dodge City] Miễn nhiễm với các lá bài chất ♦ Rô của đối thủ!"),
            [BangCharacterId.BillNoface] = new(
                BangCharacterId.BillNoface,
                "Bill Noface",
                4,
                "[Dodge City] Đầu lượt rút 1 + số máu đã mất lá bài (càng ít máu rút càng nhiều)!"),
            [BangCharacterId.ElenaFuente] = new(
                BangCharacterId.ElenaFuente,
                "Elena Fuente",
                3,
                "[Dodge City] Có thể dùng BẤT KỲ lá bài nào trên tay làm lá Missed! để né đạn!"),
            [BangCharacterId.MollyStark] = new(
                BangCharacterId.MollyStark,
                "Molly Stark",
                4,
                "[Dodge City] Mỗi khi đánh lá bài phòng thủ (Missed!/Dodge/BANG!) ngoài lượt, lập tức rút 1 lá!")
        };

    public static bool IsWeapon(BangCardType type) => type is
        BangCardType.Volcanic or
        BangCardType.Schofield or
        BangCardType.Remington or
        BangCardType.RevCarabine or
        BangCardType.Winchester;

    public static bool IsBlueCard(BangCardType type) =>
        IsWeapon(type) || type is
            BangCardType.Barrel or
            BangCardType.Mustang or
            BangCardType.Scope or
            BangCardType.Jail or
            BangCardType.Dynamite;

    public static int GetWeaponRange(BangCardType? weaponType) => weaponType switch
    {
        BangCardType.Volcanic => 1,
        BangCardType.Schofield => 2,
        BangCardType.Remington => 3,
        BangCardType.RevCarabine => 4,
        BangCardType.Winchester => 5,
        _ => 1 // Default Colt .45
    };

    public static string GetCardName(BangCardType type) => type switch
    {
        BangCardType.Bang => "BANG!",
        BangCardType.Missed => "Missed!",
        BangCardType.Beer => "Beer",
        BangCardType.Saloon => "Saloon",
        BangCardType.Stagecoach => "Stagecoach",
        BangCardType.WellsFargo => "Wells Fargo",
        BangCardType.Panic => "Panic!",
        BangCardType.CatBalou => "Cat Balou",
        BangCardType.Gatling => "Gatling",
        BangCardType.Indians => "Indians!",
        BangCardType.Duel => "Duel",
        BangCardType.Dodge => "Dodge (Né & Rút)",
        BangCardType.Punch => "Punch (Đấm)",
        BangCardType.Springfield => "Springfield",
        BangCardType.Tequila => "Tequila",
        BangCardType.Whisky => "Whisky",
        BangCardType.Brawl => "Brawl (Ẩu Đả)",
        BangCardType.PonyExpress => "Pony Express",
        BangCardType.GeneralStore => "General Store",
        BangCardType.Volcanic => "Volcanic",
        BangCardType.Schofield => "Schofield",
        BangCardType.Remington => "Remington",
        BangCardType.RevCarabine => "Rev. Carabine",
        BangCardType.Winchester => "Winchester",
        BangCardType.Barrel => "Barrel",
        BangCardType.Mustang => "Mustang",
        BangCardType.Scope => "Scope",
        BangCardType.Jail => "Jail",
        BangCardType.Dynamite => "Dynamite",
        _ => type.ToString()
    };

    public static string GetRoleName(BangRole role) => role switch
    {
        BangRole.Sheriff => "Cảnh sát trưởng (Sheriff)",
        BangRole.Deputy => "Phó cảnh sát (Deputy)",
        BangRole.Outlaw => "Tướng cướp (Outlaw)",
        BangRole.Renegade => "Kẻ phản bội (Renegade)",
        _ => role.ToString()
    };
}

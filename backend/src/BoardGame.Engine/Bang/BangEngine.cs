using BoardGame.Engine.Models;

namespace BoardGame.Engine.Bang;

public sealed class BangEngine
{
    public const int MinPlayers = 4;
    public const int MaxPlayers = 7;
    public const int MaxEventLogEntries = 50;

    private readonly IRandomProvider _random;
    private readonly Func<DateTimeOffset> _utcNow;

    public BangEngine(
        IRandomProvider? random = null,
        Func<DateTimeOffset>? utcNow = null)
    {
        _random = random ?? new SystemRandomProvider();
        _utcNow = utcNow ?? (() => DateTimeOffset.UtcNow);
    }

    public BangGameState CreateRoom(
        string roomCode,
        string hostPlayerId,
        string hostDisplayName,
        string reconnectToken)
    {
        var name = NormalizeDisplayName(hostDisplayName);
        var state = new BangGameState
        {
            RoomCode = roomCode.Trim().ToUpperInvariant(),
            StateVersion = 1,
            Phase = BangPhase.WaitingForPlayers,
            Players =
            [
                new BangPlayerState
                {
                    PlayerId = hostPlayerId,
                    DisplayName = name,
                    ReconnectToken = reconnectToken,
                    IsHost = true,
                    IsConnected = true,
                    IsAlive = true
                }
            ]
        };

        AppendEvent(state, "ROOM_CREATED", $"{name} đã tạo phòng BANG! {state.RoomCode}.", hostPlayerId);
        return state;
    }

    public EngineResult JoinRoom(
        BangGameState state,
        string playerId,
        string displayName,
        string reconnectToken)
    {
        if (state.Phase != BangPhase.WaitingForPlayers)
        {
            return EngineResult.Fail("Phòng đã bắt đầu ván BANG!, không thể vào thêm.");
        }

        if (state.Players.Count >= MaxPlayers)
        {
            return EngineResult.Fail($"Phòng BANG! tối đa {MaxPlayers} người chơi.");
        }

        var name = NormalizeDisplayName(displayName);
        if (string.IsNullOrWhiteSpace(name))
        {
            return EngineResult.Fail("Tên người chơi không được để trống.");
        }

        if (state.Players.Any(p => p.PlayerId == playerId))
        {
            return EngineResult.Fail("Người chơi đã ở trong phòng.");
        }

        state.Players.Add(new BangPlayerState
        {
            PlayerId = playerId,
            DisplayName = name,
            ReconnectToken = reconnectToken,
            IsHost = false,
            IsConnected = true,
            IsAlive = true
        });

        AppendEvent(state, "PLAYER_JOINED", $"{name} đã gia nhập thị trấn.", playerId);
        BumpVersion(state);
        return EngineResult.Ok();
    }

    public EngineResult AddBot(BangGameState state, string requesterPlayerId)
    {
        if (state.Phase != BangPhase.WaitingForPlayers)
        {
            return EngineResult.Fail("Chỉ có thể thêm máy khi đang ở phòng chờ.");
        }

        var host = state.Players.FirstOrDefault(p => p.PlayerId == requesterPlayerId);
        if (host is null || !host.IsHost)
        {
            return EngineResult.Fail("Chỉ chủ phòng mới có quyền thêm máy.");
        }

        if (state.Players.Count >= MaxPlayers)
        {
            return EngineResult.Fail($"Phòng BANG! đã đủ tối đa {MaxPlayers} người chơi.");
        }

        var botNumber = 1;
        while (state.Players.Any(p => p.DisplayName == $"Cao Bồi Máy {botNumber}"))
        {
            botNumber++;
        }

        var botId = $"bbot-{Guid.NewGuid():N}"[..10];
        var botName = $"Cao Bồi Máy {botNumber}";
        state.Players.Add(new BangPlayerState
        {
            PlayerId = botId,
            DisplayName = botName,
            ReconnectToken = string.Empty,
            IsHost = false,
            IsBot = true,
            IsConnected = true,
            IsAlive = true
        });

        AppendEvent(state, "BOT_ADDED", $"🤖 {botName} đã gia nhập thị trấn.", botId);
        BumpVersion(state);
        return EngineResult.Ok();
    }

    public EngineResult RemoveBot(BangGameState state, string requesterPlayerId, string botPlayerId)
    {
        if (state.Phase != BangPhase.WaitingForPlayers)
        {
            return EngineResult.Fail("Chỉ có thể xóa máy khi đang ở phòng chờ.");
        }

        var host = state.Players.FirstOrDefault(p => p.PlayerId == requesterPlayerId);
        if (host is null || !host.IsHost)
        {
            return EngineResult.Fail("Chỉ chủ phòng mới có quyền xóa máy.");
        }

        var bot = state.Players.FirstOrDefault(p => p.PlayerId == botPlayerId && p.IsBot);
        if (bot is null)
        {
            return EngineResult.Fail("Không tìm thấy máy này trong phòng.");
        }

        state.Players.Remove(bot);
        AppendEvent(state, "BOT_REMOVED", $"Đã xóa {bot.DisplayName} khỏi thị trấn.", requesterPlayerId);
        BumpVersion(state);
        return EngineResult.Ok();
    }

    public EngineResult SetConnectionStatus(BangGameState state, string playerId, bool isConnected)
    {
        var player = state.Players.FirstOrDefault(p => p.PlayerId == playerId);
        if (player is null) return EngineResult.Fail("Không tìm thấy người chơi.");
        if (player.IsConnected == isConnected) return EngineResult.Ok();

        player.IsConnected = isConnected;
        BumpVersion(state);
        return EngineResult.Ok();
    }

    public EngineResult StartGame(
        BangGameState state,
        string requesterPlayerId,
        IReadOnlyCollection<string>? enabledExpansions = null)
    {
        if (state.Phase != BangPhase.WaitingForPlayers)
        {
            return EngineResult.Fail("Ván BANG! đang diễn ra hoặc đã kết thúc.");
        }

        var host = state.Players.FirstOrDefault(p => p.PlayerId == requesterPlayerId);
        if (host is null || !host.IsHost)
        {
            return EngineResult.Fail("Chỉ chủ phòng mới có quyền bắt đầu ván chơi.");
        }

        if (state.Players.Count < MinPlayers || state.Players.Count > MaxPlayers)
        {
            return EngineResult.Fail($"BANG! bản chuẩn cần từ {MinPlayers} đến {MaxPlayers} người chơi.");
        }

        state.DrawPile.Clear();
        state.DiscardPile.Clear();
        state.PendingResponse = null;
        state.GeneralStore = null;
        state.WinningTeam = null;
        state.BangsPlayedThisTurn = 0;
        if (enabledExpansions is not null)
        {
            state.EnabledExpansions = new HashSet<string>(enabledExpansions, StringComparer.OrdinalIgnoreCase);
        }

        var hasDodgeCity = state.EnabledExpansions.Contains("bang-dodge");

        // 1. Assign Roles (official 4-7 player distribution)
        var roles = BuildRolePool(state.Players.Count);
        ShuffleList(roles);

        // 2. Assign unique Characters (8 base, or 12 with Dodge City!)
        var characters = hasDodgeCity
            ? Enum.GetValues<BangCharacterId>().ToList()
            : Enum.GetValues<BangCharacterId>()
                .Where(c => c is not (BangCharacterId.ApacheKid or BangCharacterId.BillNoface or BangCharacterId.ElenaFuente or BangCharacterId.MollyStark))
                .ToList();
        ShuffleList(characters);

        // 3. Build & shuffle deck (80 base + Dodge City cards if enabled)
        state.DrawPile.AddRange(BuildStandardDeck(state));
        if (hasDodgeCity)
        {
            state.DrawPile.AddRange(BuildDodgeCityDeck(state));
        }
        ShuffleList(state.DrawPile);

        var sheriffIndex = 0;
        for (var i = 0; i < state.Players.Count; i++)
        {
            var p = state.Players[i];
            p.IsAlive = true;
            p.Role = roles[i];
            p.Character = characters[i];
            var charInfo = BangCatalog.Characters[p.Character];
            p.MaxHp = charInfo.BaseHp + (p.Role == BangRole.Sheriff ? 1 : 0);
            p.Hp = p.MaxHp;
            p.Hand.Clear();
            p.Weapon = null;
            p.Equipment.Clear();

            DrawCardsToHand(state, p, p.Hp);

            if (p.Role == BangRole.Sheriff)
            {
                sheriffIndex = i;
            }
        }

        state.CurrentTurnPlayerIndex = sheriffIndex;
        var sheriff = state.Players[sheriffIndex];
        AppendEvent(
            state,
            "GAME_STARTED",
            $"Ván BANG! bắt đầu với {state.Players.Count} cao bồi! {sheriff.DisplayName} là Cảnh sát trưởng (Sheriff) đi trước.",
            sheriff.PlayerId);

        BeginTurnForCurrentPlayer(state);
        BumpVersion(state);
        return EngineResult.Ok();
    }

    public EngineResult PlayCard(
        BangGameState state,
        string playerId,
        string cardId,
        string? targetPlayerId = null,
        string? targetEquipmentCardId = null)
    {
        if (state.Phase != BangPhase.TurnPlay)
        {
            return EngineResult.Fail("Hiện không phải giai đoạn đánh bài trong lượt.");
        }

        var actor = GetCurrentPlayer(state);
        if (actor is null || actor.PlayerId != playerId || !actor.IsAlive)
        {
            return EngineResult.Fail("Chưa tới lượt của bạn.");
        }

        var card = actor.Hand.FirstOrDefault(c => c.Id == cardId);
        if (card is null)
        {
            return EngineResult.Fail("Lá bài không có trên tay bạn.");
        }

        // Determine effective card action (Calamity Janet can play Missed as BANG!)
        var effectiveType = card.Type;
        if (card.Type == BangCardType.Missed)
        {
            if (actor.Character == BangCharacterId.CalamityJanet)
            {
                effectiveType = BangCardType.Bang;
            }
            else
            {
                return EngineResult.Fail("Chỉ dùng Missed! khi bị bắn (trừ Calamity Janet).");
            }
        }

        switch (effectiveType)
        {
            case BangCardType.Bang:
            {
                var unlimited = actor.Character == BangCharacterId.WillyTheKid ||
                                actor.Weapon?.Type == BangCardType.Volcanic;
                if (!unlimited && state.BangsPlayedThisTurn >= 1)
                {
                    return EngineResult.Fail("Mỗi lượt chỉ được bắn 1 lá BANG! (trừ khi cầm Volcanic hoặc là Willy the Kid).");
                }

                var targetErr = ValidateAliveTarget(state, actor.PlayerId, targetPlayerId);
                if (targetErr is not null) return EngineResult.Fail(targetErr);

                var distance = CalculateDistance(state, actor.PlayerId, targetPlayerId!);
                var range = BangCatalog.GetWeaponRange(actor.Weapon?.Type);
                if (distance > range)
                {
                    return EngineResult.Fail($"Mục tiêu ở khoảng cách {distance}, vượt quá tầm bắn {range} của bạn.");
                }

                RemoveCardFromHandAndDiscard(state, actor, card);
                state.BangsPlayedThisTurn++;

                var target = state.Players.First(p => p.PlayerId == targetPlayerId);
                if (target.Character == BangCharacterId.ApacheKid && card.Suit == BangSuit.Diamonds)
                {
                    AppendEvent(
                        state,
                        "APACHE_IMMUNE",
                        $"🛡️ {target.DisplayName} (Apache Kid) miễn nhiễm với lá BANG! chất ♦ từ {actor.DisplayName}!",
                        target.PlayerId);
                    CheckSuzyLafayette(state, actor);
                    return EngineResult.Ok();
                }

                var requiredMissed = actor.Character == BangCharacterId.SlabTheKiller ? 2 : 1;

                state.PendingResponse = new BangPendingResponse
                {
                    Kind = BangResponseKind.BangAttack,
                    SourcePlayerId = actor.PlayerId,
                    TargetPlayerId = target.PlayerId,
                    RequiredMissedCount = requiredMissed,
                    MissedPlayedSoFar = 0,
                    BarrelChecked = false
                };
                state.Phase = BangPhase.PendingResponse;

                var extraNote = requiredMissed == 2 ? " (Slab the Killer: cần 2 Missed!)" : string.Empty;
                AppendEvent(
                    state,
                    "BANG_PLAYED",
                    $"{actor.DisplayName} bắn BANG! vào {target.DisplayName}{extraNote}!",
                    actor.PlayerId);
                break;
            }

            case BangCardType.Beer:
            {
                var aliveCount = state.Players.Count(p => p.IsAlive);
                if (aliveCount <= 2)
                {
                    return EngineResult.Fail("Beer không có tác dụng khi chỉ còn 2 người sống sót.");
                }

                if (actor.Hp >= actor.MaxHp)
                {
                    return EngineResult.Fail("Máu của bạn đã đầy.");
                }

                RemoveCardFromHandAndDiscard(state, actor, card);
                actor.Hp = Math.Min(actor.MaxHp, actor.Hp + 1);
                AppendEvent(state, "BEER_PLAYED", $"{actor.DisplayName} uống Beer, hồi +1 HP ({actor.Hp}/{actor.MaxHp}).", actor.PlayerId);
                break;
            }

            case BangCardType.Saloon:
            {
                RemoveCardFromHandAndDiscard(state, actor, card);
                foreach (var p in state.Players.Where(p => p.IsAlive && p.Hp < p.MaxHp))
                {
                    p.Hp++;
                }
                AppendEvent(state, "SALOON_PLAYED", $"{actor.DisplayName} mở Saloon! Tất cả người còn sống hồi +1 HP.", actor.PlayerId);
                break;
            }

            case BangCardType.Stagecoach:
            {
                RemoveCardFromHandAndDiscard(state, actor, card);
                DrawCardsToHand(state, actor, 2);
                AppendEvent(state, "STAGECOACH_PLAYED", $"{actor.DisplayName} dùng Stagecoach, rút 2 lá bài.", actor.PlayerId);
                break;
            }

            case BangCardType.WellsFargo:
            {
                RemoveCardFromHandAndDiscard(state, actor, card);
                DrawCardsToHand(state, actor, 3);
                AppendEvent(state, "WELLSFARGO_PLAYED", $"{actor.DisplayName} dùng Wells Fargo, rút 3 lá bài.", actor.PlayerId);
                break;
            }

            case BangCardType.Panic:
            {
                var targetErr = ValidateAliveTarget(state, actor.PlayerId, targetPlayerId);
                if (targetErr is not null) return EngineResult.Fail(targetErr);

                var distance = CalculateDistance(state, actor.PlayerId, targetPlayerId!);
                if (distance > 1)
                {
                    return EngineResult.Fail($"Panic! chỉ dùng được ở khoảng cách 1 (hiện tại là {distance}).");
                }

                var target = state.Players.First(p => p.PlayerId == targetPlayerId);
                var stolen = ExtractTargetCard(target, targetEquipmentCardId, out var err);
                if (err is not null || stolen is null) return EngineResult.Fail(err ?? "Mục tiêu không có bài để cướp.");

                RemoveCardFromHandAndDiscard(state, actor, card);
                actor.Hand.Add(stolen);
                CheckSuzyLafayette(state, target);

                AppendEvent(
                    state,
                    "PANIC_PLAYED",
                    $"{actor.DisplayName} dùng Panic! cướp 1 lá bài từ {target.DisplayName}.",
                    actor.PlayerId);
                break;
            }

            case BangCardType.CatBalou:
            {
                var targetErr = ValidateAliveTarget(state, actor.PlayerId, targetPlayerId);
                if (targetErr is not null) return EngineResult.Fail(targetErr);

                var target = state.Players.First(p => p.PlayerId == targetPlayerId);
                var stripped = ExtractTargetCard(target, targetEquipmentCardId, out var err);
                if (err is not null || stripped is null) return EngineResult.Fail(err ?? "Mục tiêu không có bài để hủy.");

                RemoveCardFromHandAndDiscard(state, actor, card);
                state.DiscardPile.Add(stripped);
                CheckSuzyLafayette(state, target);

                AppendEvent(
                    state,
                    "CATBALOU_PLAYED",
                    $"{actor.DisplayName} dùng Cat Balou hủy lá {BangCatalog.GetCardName(stripped.Type)} của {target.DisplayName}!",
                    actor.PlayerId);
                break;
            }

            case BangCardType.Gatling:
            {
                var targets = GetClockwiseAliveOthers(state, actor.PlayerId);
                if (targets.Count == 0) return EngineResult.Fail("Không có mục tiêu nào.");

                RemoveCardFromHandAndDiscard(state, actor, card);
                state.PendingResponse = new BangPendingResponse
                {
                    Kind = BangResponseKind.GatlingAttack,
                    SourcePlayerId = actor.PlayerId,
                    TargetPlayerId = targets[0],
                    RequiredMissedCount = 1,
                    MissedPlayedSoFar = 0,
                    BarrelChecked = false,
                    RemainingTargetPlayerIds = targets.Skip(1).ToList()
                };
                state.Phase = BangPhase.PendingResponse;

                AppendEvent(state, "GATLING_PLAYED", $"{actor.DisplayName} xả súng máy Gatling vào toàn bộ thị trấn!", actor.PlayerId);
                break;
            }

            case BangCardType.Indians:
            {
                var targets = GetClockwiseAliveOthers(state, actor.PlayerId);
                if (targets.Count == 0) return EngineResult.Fail("Không có mục tiêu nào.");

                RemoveCardFromHandAndDiscard(state, actor, card);
                state.PendingResponse = new BangPendingResponse
                {
                    Kind = BangResponseKind.IndiansAttack,
                    SourcePlayerId = actor.PlayerId,
                    TargetPlayerId = targets[0],
                    RequiredMissedCount = 1,
                    RemainingTargetPlayerIds = targets.Skip(1).ToList()
                };
                state.Phase = BangPhase.PendingResponse;

                AppendEvent(state, "INDIANS_PLAYED", $"{actor.DisplayName} gọi bộ lạc Indians! tấn công mọi người!", actor.PlayerId);
                break;
            }

            case BangCardType.Duel:
            {
                var targetErr = ValidateAliveTarget(state, actor.PlayerId, targetPlayerId);
                if (targetErr is not null) return EngineResult.Fail(targetErr);

                var target = state.Players.First(p => p.PlayerId == targetPlayerId);
                RemoveCardFromHandAndDiscard(state, actor, card);

                state.PendingResponse = new BangPendingResponse
                {
                    Kind = BangResponseKind.DuelChallenge,
                    SourcePlayerId = actor.PlayerId,
                    TargetPlayerId = target.PlayerId,
                    DuelOtherPlayerId = actor.PlayerId
                };
                state.Phase = BangPhase.PendingResponse;

                AppendEvent(state, "DUEL_PLAYED", $"{actor.DisplayName} thách đấu tay đôi (Duel) với {target.DisplayName}!", actor.PlayerId);
                break;
            }

            case BangCardType.GeneralStore:
            {
                RemoveCardFromHandAndDiscard(state, actor, card);
                var pickOrder = GetClockwiseAliveStartingFrom(state, actor.PlayerId);
                var offered = new List<BangCard>();
                for (var i = 0; i < pickOrder.Count; i++)
                {
                    var drawn = DrawOneFromDeck(state);
                    if (drawn is not null) offered.Add(drawn);
                }

                if (offered.Count == 0)
                {
                    AppendEvent(state, "GENERAL_STORE_EMPTY", "Cửa hàng General Store không còn bài.", actor.PlayerId);
                    break;
                }

                state.GeneralStore = new BangGeneralStoreState
                {
                    OfferedCards = offered,
                    PickingOrderPlayerIds = pickOrder
                };
                state.Phase = BangPhase.PendingGeneralStore;

                AppendEvent(state, "GENERAL_STORE_PLAYED", $"{actor.DisplayName} mở General Store ({offered.Count} lá bài)!", actor.PlayerId);
                break;
            }

            case BangCardType.Volcanic:
            case BangCardType.Schofield:
            case BangCardType.Remington:
            case BangCardType.RevCarabine:
            case BangCardType.Winchester:
            {
                actor.Hand.Remove(card);
                if (actor.Weapon is not null)
                {
                    state.DiscardPile.Add(actor.Weapon);
                }
                actor.Weapon = card;
                CheckSuzyLafayette(state, actor);

                AppendEvent(
                    state,
                    "WEAPON_EQUIPPED",
                    $"{actor.DisplayName} trang bị súng {BangCatalog.GetCardName(card.Type)} (tầm {BangCatalog.GetWeaponRange(card.Type)}).",
                    actor.PlayerId);
                break;
            }

            case BangCardType.Barrel:
            case BangCardType.Mustang:
            case BangCardType.Scope:
            case BangCardType.Dynamite:
            {
                if (actor.Equipment.Any(e => e.Type == card.Type))
                {
                    return EngineResult.Fail($"Bạn đã trang bị sẵn {BangCatalog.GetCardName(card.Type)} rồi.");
                }

                actor.Hand.Remove(card);
                actor.Equipment.Add(card);
                CheckSuzyLafayette(state, actor);

                AppendEvent(
                    state,
                    "EQUIPMENT_EQUIPPED",
                    $"{actor.DisplayName} đặt trang bị {BangCatalog.GetCardName(card.Type)} trước mặt.",
                    actor.PlayerId);
                break;
            }

            case BangCardType.Jail:
            {
                var targetErr = ValidateAliveTarget(state, actor.PlayerId, targetPlayerId);
                if (targetErr is not null) return EngineResult.Fail(targetErr);

                var target = state.Players.First(p => p.PlayerId == targetPlayerId);
                if (target.Role == BangRole.Sheriff)
                {
                    return EngineResult.Fail("Không thể bỏ tù Cảnh sát trưởng (Sheriff)!");
                }
                if (target.Equipment.Any(e => e.Type == BangCardType.Jail))
                {
                    return EngineResult.Fail($"{target.DisplayName} đã bị bỏ tù sẵn rồi.");
                }

                actor.Hand.Remove(card);
                target.Equipment.Add(card);
                CheckSuzyLafayette(state, actor);

                AppendEvent(
                    state,
                    "JAIL_PLAYED",
                    $"{actor.DisplayName} tống {target.DisplayName} vào tù (Jail)!",
                    actor.PlayerId);
                break;
            }

            // ===== DODGE CITY EXPANSION CARDS =====
            case BangCardType.Punch:
            case BangCardType.Springfield:
            {
                var targetErr = ValidateAliveTarget(state, actor.PlayerId, targetPlayerId);
                if (targetErr is not null) return EngineResult.Fail(targetErr);

                var target = state.Players.First(p => p.PlayerId == targetPlayerId);
                if (card.Type == BangCardType.Punch && CalculateDistance(state, actor.PlayerId, target.PlayerId) > 1)
                {
                    return EngineResult.Fail("Punch (Đấm) chỉ dùng được với mục tiêu ở khoảng cách 1.");
                }

                RemoveCardFromHandAndDiscard(state, actor, card);

                // Apache Kid immunity to Diamonds
                if (target.Character == BangCharacterId.ApacheKid && card.Suit == BangSuit.Diamonds)
                {
                    AppendEvent(
                        state,
                        "APACHE_IMMUNE",
                        $"🪶 {target.DisplayName} (Apache Kid) miễn nhiễm với lá ♦ Rô ({BangCatalog.GetCardName(card.Type)})!",
                        target.PlayerId);
                    break;
                }

                state.PendingResponse = new BangPendingResponse
                {
                    Kind = BangResponseKind.BangAttack,
                    SourcePlayerId = actor.PlayerId,
                    TargetPlayerId = target.PlayerId,
                    RequiredMissedCount = 1,
                    MissedPlayedSoFar = 0
                };
                state.Phase = BangPhase.PendingResponse;

                AppendEvent(
                    state,
                    "DODGE_CITY_ATTACK",
                    $"🤠 {actor.DisplayName} đánh {BangCatalog.GetCardName(card.Type)} vào {target.DisplayName}!",
                    actor.PlayerId);
                break;
            }

            case BangCardType.Tequila:
            {
                var target = !string.IsNullOrWhiteSpace(targetPlayerId)
                    ? state.Players.FirstOrDefault(p => p.PlayerId == targetPlayerId && p.IsAlive) ?? actor
                    : actor;

                if (target.Hp >= target.MaxHp)
                {
                    return EngineResult.Fail($"{target.DisplayName} đã đầy máu.");
                }

                RemoveCardFromHandAndDiscard(state, actor, card);
                target.Hp = Math.Min(target.MaxHp, target.Hp + 1);
                AppendEvent(
                    state,
                    "TEQUILA_PLAYED",
                    $"🥃 {actor.DisplayName} dùng Tequila hồi +1 HP cho {target.DisplayName} ({target.Hp}/{target.MaxHp})!",
                    actor.PlayerId);
                break;
            }

            case BangCardType.Whisky:
            {
                if (actor.Hp >= actor.MaxHp)
                {
                    return EngineResult.Fail("Bạn đã đầy máu.");
                }

                RemoveCardFromHandAndDiscard(state, actor, card);
                actor.Hp = Math.Min(actor.MaxHp, actor.Hp + 2);
                AppendEvent(
                    state,
                    "WHISKY_PLAYED",
                    $"🥃 {actor.DisplayName} uống Whisky hồi +2 HP ({actor.Hp}/{actor.MaxHp})!",
                    actor.PlayerId);
                break;
            }

            case BangCardType.PonyExpress:
            {
                RemoveCardFromHandAndDiscard(state, actor, card);
                DrawCardsToHand(state, actor, 3);
                AppendEvent(
                    state,
                    "PONY_EXPRESS_PLAYED",
                    $"🐎 {actor.DisplayName} dùng Pony Express rút ngay 3 lá bài!",
                    actor.PlayerId);
                break;
            }

            case BangCardType.Brawl:
            {
                RemoveCardFromHandAndDiscard(state, actor, card);
                var victims = GetClockwiseAliveOthers(state, actor.PlayerId);
                var droppedCount = 0;
                foreach (var vid in victims)
                {
                    var v = state.Players.First(p => p.PlayerId == vid);
                    if (v.Character == BangCharacterId.ApacheKid && card.Suit == BangSuit.Diamonds) continue;
                    if (v.Hand.Count > 0)
                    {
                        var drop = v.Hand[_random.Next(v.Hand.Count)];
                        RemoveCardFromHandAndDiscard(state, v, drop);
                        droppedCount++;
                    }
                    else if (v.Equipment.Count > 0)
                    {
                        var eq = v.Equipment[0];
                        v.Equipment.RemoveAt(0);
                        state.DiscardPile.Add(eq);
                        droppedCount++;
                    }
                }
                AppendEvent(
                    state,
                    "BRAWL_PLAYED",
                    $"💥 {actor.DisplayName} phát động Ẩu Đả (Brawl)! {droppedCount} đối thủ phải bỏ 1 lá bài!",
                    actor.PlayerId);
                break;
            }

            default:
                return EngineResult.Fail("Lá bài không thể sử dụng lúc này.");
        }

        BumpVersion(state);
        return EngineResult.Ok();
    }

    public EngineResult RespondUseBarrel(BangGameState state, string playerId)
    {
        if (state.Phase != BangPhase.PendingResponse || state.PendingResponse is null)
        {
            return EngineResult.Fail("Hiện không có đòn tấn công nào cần phản hồi.");
        }

        var pr = state.PendingResponse;
        if (pr.TargetPlayerId != playerId)
        {
            return EngineResult.Fail("Không phải lượt phản hồi của bạn.");
        }

        if (pr.Kind is not (BangResponseKind.BangAttack or BangResponseKind.GatlingAttack))
        {
            return EngineResult.Fail("Barrel chỉ dùng được khi bị bắn BANG! hoặc Gatling.");
        }

        if (pr.BarrelChecked)
        {
            return EngineResult.Fail("Bạn đã rút kiểm tra Barrel cho phát bắn này rồi.");
        }

        var target = state.Players.First(p => p.PlayerId == playerId);
        if (!target.Equipment.Any(e => e.Type == BangCardType.Barrel))
        {
            return EngineResult.Fail("Bạn không có trang bị Barrel.");
        }

        pr.BarrelChecked = true;
        var drawCheck = DrawOneFromDeck(state);
        if (drawCheck is not null)
        {
            state.DiscardPile.Add(drawCheck);
            if (drawCheck.Suit == BangSuit.Hearts)
            {
                pr.MissedPlayedSoFar++;
                AppendEvent(
                    state,
                    "BARREL_SUCCESS",
                    $"{target.DisplayName} rút Barrel ra {drawCheck.RankLabel}♥ — né được 1 phát đạn!",
                    playerId);

                if (pr.MissedPlayedSoFar >= pr.RequiredMissedCount)
                {
                    AdvancePendingResponseQueue(state);
                }
            }
            else
            {
                AppendEvent(
                    state,
                    "BARREL_FAIL",
                    $"{target.DisplayName} rút Barrel ra {drawCheck.RankLabel} {drawCheck.Suit} — trượt!",
                    playerId);
            }
        }

        BumpVersion(state);
        return EngineResult.Ok();
    }

    public EngineResult RespondPlayCard(BangGameState state, string playerId, string cardId)
    {
        if (state.Phase != BangPhase.PendingResponse || state.PendingResponse is null)
        {
            return EngineResult.Fail("Hiện không có yêu cầu phản hồi.");
        }

        var pr = state.PendingResponse;
        if (pr.TargetPlayerId != playerId)
        {
            return EngineResult.Fail("Không phải lượt phản hồi của bạn.");
        }

        var target = state.Players.First(p => p.PlayerId == playerId);
        var card = target.Hand.FirstOrDefault(c => c.Id == cardId);
        if (card is null)
        {
            return EngineResult.Fail("Lá bài không có trên tay bạn.");
        }

        var isCalamity = target.Character == BangCharacterId.CalamityJanet;
        var isElena = target.Character == BangCharacterId.ElenaFuente;
        var isMolly = target.Character == BangCharacterId.MollyStark;

        if (pr.Kind is BangResponseKind.BangAttack or BangResponseKind.GatlingAttack)
        {
            var validMissed =
                card.Type == BangCardType.Missed ||
                card.Type == BangCardType.Dodge ||
                isElena ||
                (isCalamity && card.Type == BangCardType.Bang);
            if (!validMissed)
            {
                return EngineResult.Fail("Cần đánh lá Missed! (hoặc Dodge) để né đạn.");
            }

            RemoveCardFromHandAndDiscard(state, target, card);
            if (card.Type == BangCardType.Dodge)
            {
                DrawCardsToHand(state, target, 1);
            }
            if (isMolly)
            {
                DrawCardsToHand(state, target, 1);
            }
            pr.MissedPlayedSoFar++;

            AppendEvent(
                state,
                "MISSED_PLAYED",
                $"{target.DisplayName} đánh {BangCatalog.GetCardName(card.Type)} để né đạn ({pr.MissedPlayedSoFar}/{pr.RequiredMissedCount}).",
                playerId);

            if (pr.MissedPlayedSoFar >= pr.RequiredMissedCount)
            {
                AdvancePendingResponseQueue(state);
            }
        }
        else if (pr.Kind == BangResponseKind.IndiansAttack)
        {
            var validBang = card.Type == BangCardType.Bang || (isCalamity && card.Type == BangCardType.Missed);
            if (!validBang)
            {
                return EngineResult.Fail("Cần bỏ 1 lá BANG! để chống lại Indians!.");
            }

            RemoveCardFromHandAndDiscard(state, target, card);
            if (isMolly) DrawCardsToHand(state, target, 1);
            AppendEvent(
                state,
                "INDIANS_DEFENDED",
                $"{target.DisplayName} bỏ {BangCatalog.GetCardName(card.Type)} đẩy lùi Indians!.",
                playerId);
            AdvancePendingResponseQueue(state);
        }
        else if (pr.Kind == BangResponseKind.DuelChallenge)
        {
            var validBang = card.Type == BangCardType.Bang || (isCalamity && card.Type == BangCardType.Missed);
            if (!validBang)
            {
                return EngineResult.Fail("Cần bỏ 1 lá BANG! để tiếp tục Duel.");
            }

            RemoveCardFromHandAndDiscard(state, target, card);
            if (isMolly) DrawCardsToHand(state, target, 1);
            var otherId = pr.DuelOtherPlayerId!;
            pr.DuelOtherPlayerId = target.PlayerId;
            pr.TargetPlayerId = otherId;
            pr.SourcePlayerId = target.PlayerId;

            var other = state.Players.First(p => p.PlayerId == otherId);
            AppendEvent(
                state,
                "DUEL_COUNTERED",
                $"{target.DisplayName} đáp trả BANG! trong Duel! Tới lượt {other.DisplayName}.",
                playerId);
        }

        BumpVersion(state);
        return EngineResult.Ok();
    }

    public EngineResult RespondTakeHit(BangGameState state, string playerId)
    {
        if (state.Phase != BangPhase.PendingResponse || state.PendingResponse is null)
        {
            return EngineResult.Fail("Hiện không có yêu cầu phản hồi.");
        }

        var pr = state.PendingResponse;
        if (pr.TargetPlayerId != playerId)
        {
            return EngineResult.Fail("Không phải lượt phản hồi của bạn.");
        }

        var victim = state.Players.First(p => p.PlayerId == playerId);
        var source = state.Players.FirstOrDefault(p => p.PlayerId == pr.SourcePlayerId);

        ApplyDamage(state, victim, 1, source);

        if (state.Phase != BangPhase.GameOver)
        {
            AdvancePendingResponseQueue(state);
        }

        BumpVersion(state);
        return EngineResult.Ok();
    }

    public EngineResult PickGeneralStoreCard(BangGameState state, string playerId, string cardId)
    {
        if (state.Phase != BangPhase.PendingGeneralStore || state.GeneralStore is null)
        {
            return EngineResult.Fail("Hiện không mở cửa hàng General Store.");
        }

        var gs = state.GeneralStore;
        if (gs.PickingOrderPlayerIds.Count == 0 || gs.PickingOrderPlayerIds[0] != playerId)
        {
            return EngineResult.Fail("Chưa tới lượt chọn bài của bạn trong General Store.");
        }

        var chosen = gs.OfferedCards.FirstOrDefault(c => c.Id == cardId);
        if (chosen is null)
        {
            return EngineResult.Fail("Lá bài không có trong danh sách General Store.");
        }

        var picker = state.Players.First(p => p.PlayerId == playerId);
        gs.OfferedCards.Remove(chosen);
        gs.PickingOrderPlayerIds.RemoveAt(0);
        picker.Hand.Add(chosen);

        AppendEvent(
            state,
            "GENERAL_STORE_PICKED",
            $"{picker.DisplayName} chọn lá {BangCatalog.GetCardName(chosen.Type)} từ General Store.",
            playerId);

        if (gs.OfferedCards.Count == 0 || gs.PickingOrderPlayerIds.Count == 0)
        {
            state.DiscardPile.AddRange(gs.OfferedCards);
            state.GeneralStore = null;
            state.Phase = BangPhase.TurnPlay;
        }

        BumpVersion(state);
        return EngineResult.Ok();
    }

    public EngineResult EndTurn(BangGameState state, string playerId)
    {
        if (state.Phase != BangPhase.TurnPlay)
        {
            return EngineResult.Fail("Hiện không thể kết thúc lượt.");
        }

        var current = GetCurrentPlayer(state);
        if (current is null || current.PlayerId != playerId || !current.IsAlive)
        {
            return EngineResult.Fail("Chưa tới lượt của bạn.");
        }

        if (current.Hand.Count > current.Hp)
        {
            state.Phase = BangPhase.TurnDiscard;
            AppendEvent(
                state,
                "DISCARD_REQUIRED",
                $"{current.DisplayName} cần bỏ bớt {current.Hand.Count - current.Hp} lá bài trước khi kết thúc lượt.",
                playerId);
            BumpVersion(state);
            return EngineResult.Ok();
        }

        AdvanceToNextAlivePlayerTurn(state);
        BumpVersion(state);
        return EngineResult.Ok();
    }

    public EngineResult DiscardCard(BangGameState state, string playerId, string cardId)
    {
        if (state.Phase != BangPhase.TurnDiscard)
        {
            return EngineResult.Fail("Hiện không phải giai đoạn bỏ bài cuối lượt.");
        }

        var current = GetCurrentPlayer(state);
        if (current is null || current.PlayerId != playerId)
        {
            return EngineResult.Fail("Không phải lượt bỏ bài của bạn.");
        }

        var card = current.Hand.FirstOrDefault(c => c.Id == cardId);
        if (card is null)
        {
            return EngineResult.Fail("Lá bài không có trên tay bạn.");
        }

        current.Hand.Remove(card);
        state.DiscardPile.Add(card);

        AppendEvent(
            state,
            "CARD_DISCARDED",
            $"{current.DisplayName} bỏ lá {BangCatalog.GetCardName(card.Type)}.",
            playerId);

        if (current.Hand.Count <= current.Hp)
        {
            AdvanceToNextAlivePlayerTurn(state);
        }

        BumpVersion(state);
        return EngineResult.Ok();
    }

    public EngineResult RestartGame(BangGameState state, string requesterPlayerId)
    {
        if (state.Phase != BangPhase.GameOver)
        {
            return EngineResult.Fail("Chỉ có thể tạo ván mới khi ván chơi đã kết thúc.");
        }

        var host = state.Players.FirstOrDefault(p => p.PlayerId == requesterPlayerId);
        if (host is null || !host.IsHost)
        {
            return EngineResult.Fail("Chỉ chủ phòng mới có quyền đưa về phòng chờ.");
        }

        state.DrawPile.Clear();
        state.DiscardPile.Clear();
        state.PendingResponse = null;
        state.GeneralStore = null;
        state.WinningTeam = null;
        state.BangsPlayedThisTurn = 0;
        state.Phase = BangPhase.WaitingForPlayers;

        foreach (var p in state.Players)
        {
            p.IsAlive = true;
            p.Hand.Clear();
            p.Weapon = null;
            p.Equipment.Clear();
        }

        AppendEvent(state, "GAME_RESET", $"{host.DisplayName} đã đưa phòng BANG! về sảnh chờ.", requesterPlayerId);
        BumpVersion(state);
        return EngineResult.Ok();
    }

    public static int CalculateDistance(BangGameState state, string fromPlayerId, string toPlayerId)
    {
        if (fromPlayerId == toPlayerId) return 0;

        var alive = state.Players.Where(p => p.IsAlive).ToList();
        var fromIdx = alive.FindIndex(p => p.PlayerId == fromPlayerId);
        var toIdx = alive.FindIndex(p => p.PlayerId == toPlayerId);
        if (fromIdx < 0 || toIdx < 0) return 99;

        var clockwise = (toIdx - fromIdx + alive.Count) % alive.Count;
        var counterClockwise = (fromIdx - toIdx + alive.Count) % alive.Count;
        var dist = Math.Min(clockwise, counterClockwise);

        var from = alive[fromIdx];
        var to = alive[toIdx];

        if (to.Equipment.Any(e => e.Type == BangCardType.Mustang)) dist++;
        if (to.Character == BangCharacterId.PaulRegret) dist++;
        if (from.Equipment.Any(e => e.Type == BangCardType.Scope)) dist--;
        if (from.Character == BangCharacterId.RoseDoolan) dist--;

        return Math.Max(1, dist);
    }

    private void BeginTurnForCurrentPlayer(BangGameState state)
    {
        for (var guard = 0; guard < state.Players.Count + 2; guard++)
        {
            if (state.Phase == BangPhase.GameOver) return;

            var current = GetCurrentPlayer(state);
            if (current is null || !current.IsAlive)
            {
                MoveIndexToNextAlive(state);
                continue;
            }

            // 1. Dynamite check
            var dynamite = current.Equipment.FirstOrDefault(e => e.Type == BangCardType.Dynamite);
            if (dynamite is not null)
            {
                var drawCheck = DrawOneFromDeck(state);
                if (drawCheck is not null) state.DiscardPile.Add(drawCheck);

                if (drawCheck is not null &&
                    drawCheck.Suit == BangSuit.Spades &&
                    drawCheck.Rank >= 2 &&
                    drawCheck.Rank <= 9)
                {
                    current.Equipment.Remove(dynamite);
                    state.DiscardPile.Add(dynamite);
                    AppendEvent(
                        state,
                        "DYNAMITE_EXPLODED",
                        $"💥 BÙM! Dynamite nổ ngay trước mặt {current.DisplayName} ({drawCheck.RankLabel}♠) — mất 3 HP!",
                        current.PlayerId);
                    ApplyDamage(state, current, 3, source: null);
                    if (state.Phase == BangPhase.GameOver) return;
                    if (!current.IsAlive)
                    {
                        MoveIndexToNextAlive(state);
                        continue;
                    }
                }
                else
                {
                    // Pass Dynamite clockwise to next alive player
                    current.Equipment.Remove(dynamite);
                    var nextTargetId = GetClockwiseAliveOthers(state, current.PlayerId).FirstOrDefault();
                    if (nextTargetId is not null)
                    {
                        var nextTarget = state.Players.First(p => p.PlayerId == nextTargetId);
                        nextTarget.Equipment.Add(dynamite);
                        AppendEvent(
                            state,
                            "DYNAMITE_PASSED",
                            $"Dynamite an toàn! {current.DisplayName} chuyền Dynamite sang {nextTarget.DisplayName}.",
                            current.PlayerId);
                    }
                    else
                    {
                        current.Equipment.Add(dynamite);
                    }
                }
            }

            // 2. Jail check
            var jail = current.Equipment.FirstOrDefault(e => e.Type == BangCardType.Jail);
            if (jail is not null)
            {
                current.Equipment.Remove(jail);
                state.DiscardPile.Add(jail);
                var drawCheck = DrawOneFromDeck(state);
                if (drawCheck is not null) state.DiscardPile.Add(drawCheck);

                if (drawCheck is not null && drawCheck.Suit == BangSuit.Hearts)
                {
                    AppendEvent(
                        state,
                        "JAIL_ESCAPED",
                        $"{current.DisplayName} rút {drawCheck.RankLabel}♥ — vượt ngục thành công!",
                        current.PlayerId);
                }
                else
                {
                    AppendEvent(
                        state,
                        "JAIL_SKIPPED",
                        $"{current.DisplayName} bị giữ trong tù, mất lượt!",
                        current.PlayerId);
                    MoveIndexToNextAlive(state);
                    continue;
                }
            }

            // 3. Normal draw 2 cards (Bill Noface draws 1 + missing HP!)
            state.BangsPlayedThisTurn = 0;
            var drawCount = current.Character == BangCharacterId.BillNoface
                ? Math.Max(1, 1 + (current.MaxHp - current.Hp))
                : 2;
            DrawCardsToHand(state, current, drawCount);
            state.Phase = BangPhase.TurnPlay;
            AppendEvent(
                state,
                "TURN_STARTED",
                $"Lượt của {current.DisplayName} — đã rút {drawCount} lá bài.",
                current.PlayerId);
            return;
        }
    }

    private void AdvanceToNextAlivePlayerTurn(BangGameState state)
    {
        MoveIndexToNextAlive(state);
        BeginTurnForCurrentPlayer(state);
    }

    private void MoveIndexToNextAlive(BangGameState state)
    {
        var count = state.Players.Count;
        for (var offset = 1; offset <= count; offset++)
        {
            var nextIdx = (state.CurrentTurnPlayerIndex + offset) % count;
            if (state.Players[nextIdx].IsAlive)
            {
                state.CurrentTurnPlayerIndex = nextIdx;
                return;
            }
        }
    }

    private void AdvancePendingResponseQueue(BangGameState state)
    {
        var pr = state.PendingResponse;
        if (pr is null)
        {
            state.Phase = BangPhase.TurnPlay;
            return;
        }

        while (pr.RemainingTargetPlayerIds.Count > 0)
        {
            var nextId = pr.RemainingTargetPlayerIds[0];
            pr.RemainingTargetPlayerIds.RemoveAt(0);
            var nextPlayer = state.Players.FirstOrDefault(p => p.PlayerId == nextId && p.IsAlive);
            if (nextPlayer is not null)
            {
                pr.TargetPlayerId = nextPlayer.PlayerId;
                pr.MissedPlayedSoFar = 0;
                pr.BarrelChecked = false;
                state.Phase = BangPhase.PendingResponse;
                return;
            }
        }

        state.PendingResponse = null;

        // If current turn player died (e.g. lost their own Duel), move to next alive player
        var current = GetCurrentPlayer(state);
        if (current is null || !current.IsAlive)
        {
            AdvanceToNextAlivePlayerTurn(state);
        }
        else
        {
            state.Phase = BangPhase.TurnPlay;
        }
    }

    private void ApplyDamage(BangGameState state, BangPlayerState victim, int amount, BangPlayerState? source)
    {
        var actualHpLost = 0;
        for (var i = 0; i < amount; i++)
        {
            victim.Hp--;
            actualHpLost++;

            // Auto-save with Beer when dropping to 0 HP (only when > 2 players alive)
            if (victim.Hp <= 0 && state.Players.Count(p => p.IsAlive) > 2)
            {
                var beer = victim.Hand.FirstOrDefault(c => c.Type == BangCardType.Beer);
                if (beer is not null)
                {
                    RemoveCardFromHandAndDiscard(state, victim, beer);
                    victim.Hp = 1;
                    AppendEvent(
                        state,
                        "BEER_AUTOSAVE",
                        $"🍺 {victim.DisplayName} tự cứu mạng bằng Beer ở 0 HP!",
                        victim.PlayerId);
                }
            }
        }

        if (victim.Hp <= 0)
        {
            victim.Hp = 0;
            victim.IsAlive = false;
            state.DiscardPile.AddRange(victim.Hand);
            victim.Hand.Clear();
            if (victim.Weapon is not null)
            {
                state.DiscardPile.Add(victim.Weapon);
                victim.Weapon = null;
            }
            state.DiscardPile.AddRange(victim.Equipment);
            victim.Equipment.Clear();

            AppendEvent(
                state,
                "PLAYER_ELIMINATED",
                $"💀 {victim.DisplayName} đã bị hạ gục! Vai trò bị lật: {BangCatalog.GetRoleName(victim.Role)}.",
                victim.PlayerId);

            if (CheckVictoryConditions(state))
            {
                return;
            }

            // Apply Outlaw bounty (+3 cards) or Sheriff-killed-Deputy penalty
            if (source is not null && source.IsAlive && source.PlayerId != victim.PlayerId)
            {
                if (victim.Role == BangRole.Outlaw)
                {
                    DrawCardsToHand(state, source, 3);
                    AppendEvent(
                        state,
                        "OUTLAW_BOUNTY",
                        $"💰 {source.DisplayName} hạ gục Outlaw — được thưởng rút 3 lá bài!",
                        source.PlayerId);
                }
                else if (source.Role == BangRole.Sheriff && victim.Role == BangRole.Deputy)
                {
                    state.DiscardPile.AddRange(source.Hand);
                    source.Hand.Clear();
                    if (source.Weapon is not null)
                    {
                        state.DiscardPile.Add(source.Weapon);
                        source.Weapon = null;
                    }
                    state.DiscardPile.AddRange(source.Equipment);
                    source.Equipment.Clear();
                    AppendEvent(
                        state,
                        "SHERIFF_PENALTY",
                        $"⚠️ Cảnh sát trưởng {source.DisplayName} bắn nhầm Phó cảnh sát! Phải bỏ toàn bộ bài và trang bị!",
                        source.PlayerId);
                }
            }

            return;
        }

        AppendEvent(
            state,
            "DAMAGE_TAKEN",
            $"💢 {victim.DisplayName} trúng đạn, còn {victim.Hp}/{victim.MaxHp} HP.",
            victim.PlayerId);

        // Trigger damage-reactive Character skills
        if (victim.Character == BangCharacterId.BartCassidy)
        {
            DrawCardsToHand(state, victim, actualHpLost);
            AppendEvent(
                state,
                "CHARACTER_SKILL",
                $"🃏 Bart Cassidy ({victim.DisplayName}) mất {actualHpLost} HP → rút {actualHpLost} lá bài!",
                victim.PlayerId);
        }
        else if (victim.Character == BangCharacterId.ElGringo &&
                 source is not null &&
                 source.PlayerId != victim.PlayerId &&
                 source.IsAlive)
        {
            var stolenCount = 0;
            for (var i = 0; i < actualHpLost && source.Hand.Count > 0; i++)
            {
                var idx = _random.Next(source.Hand.Count);
                var stolen = source.Hand[idx];
                source.Hand.RemoveAt(idx);
                victim.Hand.Add(stolen);
                stolenCount++;
                CheckSuzyLafayette(state, source);
            }

            if (stolenCount > 0)
            {
                AppendEvent(
                    state,
                    "CHARACTER_SKILL",
                    $"🤠 El Gringo ({victim.DisplayName}) rút {stolenCount} lá từ tay {source.DisplayName}!",
                    victim.PlayerId);
            }
        }
    }

    private bool CheckVictoryConditions(BangGameState state)
    {
        var alive = state.Players.Where(p => p.IsAlive).ToList();
        var sheriffAlive = alive.Any(p => p.Role == BangRole.Sheriff);
        var outlawsAlive = alive.Any(p => p.Role == BangRole.Outlaw);
        var renegadesAlive = alive.Any(p => p.Role == BangRole.Renegade);

        if (!sheriffAlive)
        {
            if (alive.Count == 1 && alive[0].Role == BangRole.Renegade)
            {
                state.WinningTeam = "Renegade";
                AppendEvent(state, "GAME_OVER", $"🏆 Kẻ phản bội {alive[0].DisplayName} sống sót duy nhất và CHIẾN THẮNG!");
            }
            else
            {
                state.WinningTeam = "Outlaws";
                AppendEvent(state, "GAME_OVER", "🏆 Cảnh sát trưởng đã ngã xuống! Phe TƯỚNG CƯỚP (Outlaws) CHIẾN THẮNG!");
            }

            state.PendingResponse = null;
            state.GeneralStore = null;
            state.Phase = BangPhase.GameOver;
            return true;
        }

        if (!outlawsAlive && !renegadesAlive)
        {
            state.WinningTeam = "Sheriff & Deputy";
            AppendEvent(state, "GAME_OVER", "🏆 Toàn bộ Outlaw & Renegade đã bị tiêu diệt! Phe CẢNH SÁT TRƯỞNG CHIẾN THẮNG!");
            state.PendingResponse = null;
            state.GeneralStore = null;
            state.Phase = BangPhase.GameOver;
            return true;
        }

        return false;
    }

    private void RemoveCardFromHandAndDiscard(BangGameState state, BangPlayerState player, BangCard card)
    {
        player.Hand.Remove(card);
        state.DiscardPile.Add(card);
        CheckSuzyLafayette(state, player);
    }

    private void CheckSuzyLafayette(BangGameState state, BangPlayerState player)
    {
        if (player.IsAlive &&
            player.Character == BangCharacterId.SuzyLafayette &&
            player.Hand.Count == 0)
        {
            DrawCardsToHand(state, player, 1);
            AppendEvent(
                state,
                "CHARACTER_SKILL",
                $"✨ Suzy Lafayette ({player.DisplayName}) hết bài trên tay → lập tức rút 1 lá mới!",
                player.PlayerId);
        }
    }

    private BangCard? ExtractTargetCard(BangPlayerState target, string? equipmentCardId, out string? error)
    {
        error = null;
        if (!string.IsNullOrWhiteSpace(equipmentCardId))
        {
            if (target.Weapon is not null && target.Weapon.Id == equipmentCardId)
            {
                var w = target.Weapon;
                target.Weapon = null;
                return w;
            }

            var eq = target.Equipment.FirstOrDefault(e => e.Id == equipmentCardId);
            if (eq is not null)
            {
                target.Equipment.Remove(eq);
                return eq;
            }

            error = "Không tìm thấy trang bị đã chọn trên người mục tiêu.";
            return null;
        }

        if (target.Hand.Count == 0)
        {
            error = $"{target.DisplayName} không có bài trên tay (hãy chọn trực tiếp trang bị trước mặt họ nếu có).";
            return null;
        }

        var idx = _random.Next(target.Hand.Count);
        var card = target.Hand[idx];
        target.Hand.RemoveAt(idx);
        return card;
    }

    private void DrawCardsToHand(BangGameState state, BangPlayerState player, int count)
    {
        for (var i = 0; i < count; i++)
        {
            var card = DrawOneFromDeck(state);
            if (card is not null)
            {
                player.Hand.Add(card);
            }
        }
    }

    private BangCard? DrawOneFromDeck(BangGameState state)
    {
        if (state.DrawPile.Count == 0)
        {
            if (state.DiscardPile.Count == 0) return null;
            state.DrawPile.AddRange(state.DiscardPile);
            state.DiscardPile.Clear();
            ShuffleList(state.DrawPile);
            AppendEvent(state, "DECK_RESHUFFLED", "Bộ bài rút hết — đã xào lại chồng bài bỏ!");
        }

        var top = state.DrawPile[0];
        state.DrawPile.RemoveAt(0);
        return top;
    }

    private static List<BangRole> BuildRolePool(int playerCount) => playerCount switch
    {
        4 => [BangRole.Sheriff, BangRole.Renegade, BangRole.Outlaw, BangRole.Outlaw],
        5 => [BangRole.Sheriff, BangRole.Renegade, BangRole.Outlaw, BangRole.Outlaw, BangRole.Deputy],
        6 => [BangRole.Sheriff, BangRole.Renegade, BangRole.Outlaw, BangRole.Outlaw, BangRole.Outlaw, BangRole.Deputy],
        _ => [BangRole.Sheriff, BangRole.Renegade, BangRole.Outlaw, BangRole.Outlaw, BangRole.Outlaw, BangRole.Deputy, BangRole.Deputy]
    };

    private static List<BangCard> BuildStandardDeck(BangGameState state)
    {
        var deck = new List<BangCard>(80);
        var suitIdx = 0;
        var rank = 2;

        void Add(BangCardType type, int count)
        {
            for (var i = 0; i < count; i++)
            {
                var suit = (BangSuit)(suitIdx % 4);
                var currentRank = rank;
                suitIdx++;
                rank = rank >= 14 ? 2 : rank + 1;
                deck.Add(new BangCard($"b-{state.NextCardSeq++}", type, suit, currentRank));
            }
        }

        Add(BangCardType.Bang, 25);
        Add(BangCardType.Missed, 12);
        Add(BangCardType.Beer, 6);
        Add(BangCardType.Panic, 4);
        Add(BangCardType.CatBalou, 4);
        Add(BangCardType.Stagecoach, 2);
        Add(BangCardType.WellsFargo, 1);
        Add(BangCardType.Gatling, 1);
        Add(BangCardType.Indians, 2);
        Add(BangCardType.Duel, 3);
        Add(BangCardType.GeneralStore, 2);
        Add(BangCardType.Saloon, 1);
        Add(BangCardType.Volcanic, 2);
        Add(BangCardType.Schofield, 3);
        Add(BangCardType.Remington, 1);
        Add(BangCardType.RevCarabine, 1);
        Add(BangCardType.Winchester, 1);
        Add(BangCardType.Barrel, 2);
        Add(BangCardType.Mustang, 2);
        Add(BangCardType.Scope, 1);
        Add(BangCardType.Jail, 3);
        Add(BangCardType.Dynamite, 1);

        return deck;
    }

    private static List<BangCard> BuildDodgeCityDeck(BangGameState state)
    {
        var deck = new List<BangCard>();
        var suits = new[] { BangSuit.Spades, BangSuit.Hearts, BangSuit.Diamonds, BangSuit.Clubs };
        var idx = 0;

        void Add(BangCardType type, int count)
        {
            for (var i = 0; i < count; i++)
            {
                var suit = suits[idx % 4];
                var rank = 2 + (idx % 13);
                idx++;
                deck.Add(new BangCard($"bc-{state.NextCardSeq++}", type, suit, rank));
            }
        }

        Add(BangCardType.Dodge, 3);
        Add(BangCardType.Punch, 2);
        Add(BangCardType.Springfield, 2);
        Add(BangCardType.Tequila, 2);
        Add(BangCardType.Whisky, 2);
        Add(BangCardType.Brawl, 2);
        Add(BangCardType.PonyExpress, 2);
        Add(BangCardType.Bang, 4);
        Add(BangCardType.Missed, 2);

        return deck;
    }

    private static List<string> GetClockwiseAliveOthers(BangGameState state, string originPlayerId)
    {
        var list = GetClockwiseAliveStartingFrom(state, originPlayerId);
        return list.Where(id => id != originPlayerId).ToList();
    }

    private static List<string> GetClockwiseAliveStartingFrom(BangGameState state, string originPlayerId)
    {
        var result = new List<string>();
        var idx = state.Players.FindIndex(p => p.PlayerId == originPlayerId);
        if (idx < 0) return result;

        for (var offset = 0; offset < state.Players.Count; offset++)
        {
            var p = state.Players[(idx + offset) % state.Players.Count];
            if (p.IsAlive) result.Add(p.PlayerId);
        }

        return result;
    }

    private static BangPlayerState? GetCurrentPlayer(BangGameState state)
    {
        if (state.Players.Count == 0 ||
            state.CurrentTurnPlayerIndex < 0 ||
            state.CurrentTurnPlayerIndex >= state.Players.Count)
        {
            return null;
        }
        return state.Players[state.CurrentTurnPlayerIndex];
    }

    private static string? ValidateAliveTarget(BangGameState state, string actorId, string? targetId)
    {
        if (string.IsNullOrWhiteSpace(targetId)) return "Vui lòng chọn mục tiêu.";
        if (actorId == targetId) return "Không thể tự chọn chính mình.";
        var target = state.Players.FirstOrDefault(p => p.PlayerId == targetId);
        if (target is null || !target.IsAlive) return "Mục tiêu không tồn tại hoặc đã bị loại.";
        return null;
    }

    private void ShuffleList<T>(List<T> list)
    {
        for (var i = list.Count - 1; i > 0; i--)
        {
            var j = _random.Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    private void AppendEvent(BangGameState state, string type, string message, string? actorPlayerId = null)
    {
        state.EventLog.Add(new GameEvent(state.NextEventSeq++, _utcNow(), type, message, actorPlayerId));
        if (state.EventLog.Count > MaxEventLogEntries)
        {
            state.EventLog.RemoveRange(0, state.EventLog.Count - MaxEventLogEntries);
        }
    }

    private static void BumpVersion(BangGameState state) => state.StateVersion++;

    private static string NormalizeDisplayName(string name)
    {
        var trimmed = (name ?? string.Empty).Trim();
        return trimmed.Length > 24 ? trimmed[..24] : trimmed;
    }
}

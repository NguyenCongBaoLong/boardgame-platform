namespace BoardGame.Engine;

public static class AvalonEngine
{
    public const int MinPlayers = 5;
    public const int MaxPlayers = 10;
    public const int MaxRejectedProposals = 5;

    private static readonly Dictionary<int, int[]> QuestSizesByPlayerCount = new()
    {
        [5] = [2, 3, 2, 3, 3],
        [6] = [2, 3, 4, 3, 4],
        [7] = [2, 3, 3, 4, 4],
        [8] = [3, 4, 4, 5, 5],
        [9] = [3, 4, 4, 5, 5],
        [10] = [3, 4, 4, 5, 5],
    };

    public static AvalonRoomState CreateRoom(string roomCode, string hostId, string hostName)
    {
        var state = new AvalonRoomState
        {
            RoomCode = roomCode.Trim().ToUpperInvariant(),
            Phase = AvalonPhase.WaitingForPlayers
        };

        state.Players.Add(new AvalonPlayer
        {
            Id = hostId,
            DisplayName = hostName.Trim(),
            SeatIndex = 0,
            IsHost = true,
            IsConnected = true
        });

        AppendLog(state, $"🏰 {hostName.Trim()} đã tạo phòng Avalon ({state.RoomCode}).");
        return state;
    }

    public static AvalonActionResult AddPlayer(AvalonRoomState state, string playerId, string displayName)
    {
        if (state.Phase != AvalonPhase.WaitingForPlayers)
            return AvalonActionResult.Fail("Ván đấu đã bắt đầu, không thể thêm người mới.");
        if (state.Players.Count >= MaxPlayers)
            return AvalonActionResult.Fail($"Phòng Avalon tối đa {MaxPlayers} người chơi.");
        if (state.Players.Any(p => p.Id == playerId))
            return AvalonActionResult.Ok();

        state.Players.Add(new AvalonPlayer
        {
            Id = playerId,
            DisplayName = displayName.Trim(),
            SeatIndex = state.Players.Count,
            IsHost = false,
            IsConnected = true
        });

        AppendLog(state, $"🛡️ {displayName.Trim()} đã tham gia phòng.");
        return AvalonActionResult.Ok();
    }

    public static AvalonActionResult AddBot(AvalonRoomState state, string requesterId)
    {
        var requester = state.Players.FirstOrDefault(p => p.Id == requesterId);
        if (requester is null || !requester.IsHost)
            return AvalonActionResult.Fail("Chỉ chủ phòng mới có thể thêm máy.");
        if (state.Phase != AvalonPhase.WaitingForPlayers)
            return AvalonActionResult.Fail("Chỉ có thể thêm máy trong phòng chờ.");
        if (state.Players.Count >= MaxPlayers)
            return AvalonActionResult.Fail($"Phòng đã đủ tối đa {MaxPlayers} người.");

        var botNumber = 1;
        while (state.Players.Any(p => p.DisplayName.Equals($"Bot Hiệp Sĩ {botNumber}", StringComparison.OrdinalIgnoreCase)))
            botNumber++;

        var botId = $"bot-{Guid.NewGuid():N}"[..12];
        var botName = $"Bot Hiệp Sĩ {botNumber}";

        state.Players.Add(new AvalonPlayer
        {
            Id = botId,
            DisplayName = botName,
            SeatIndex = state.Players.Count,
            IsHost = false,
            IsBot = true,
            IsConnected = true
        });

        AppendLog(state, $"🤖 {botName} đã tham gia phòng.");
        return AvalonActionResult.Ok();
    }

    public static AvalonActionResult RemoveBot(AvalonRoomState state, string requesterId, string botId)
    {
        var requester = state.Players.FirstOrDefault(p => p.Id == requesterId);
        if (requester is null || !requester.IsHost)
            return AvalonActionResult.Fail("Chỉ chủ phòng mới có thể xoá máy.");
        if (state.Phase != AvalonPhase.WaitingForPlayers)
            return AvalonActionResult.Fail("Chỉ có thể xoá máy trong phòng chờ.");

        var bot = state.Players.FirstOrDefault(p => p.Id == botId && p.IsBot);
        if (bot is null)
            return AvalonActionResult.Fail("Không tìm thấy máy này.");

        state.Players.Remove(bot);
        for (var i = 0; i < state.Players.Count; i++)
            state.Players[i].SeatIndex = i;

        AppendLog(state, $"🤖 Đã xoá {bot.DisplayName} khỏi phòng.");
        return AvalonActionResult.Ok();
    }

    public static AvalonActionResult StartGame(
        AvalonRoomState state,
        string requesterId,
        Random? rng = null,
        IReadOnlyCollection<string>? enabledExpansions = null)
    {
        var requester = state.Players.FirstOrDefault(p => p.Id == requesterId);
        if (requester is null || !requester.IsHost)
            return AvalonActionResult.Fail("Chỉ chủ phòng mới có thể bắt đầu ván đấu.");
        if (state.Phase != AvalonPhase.WaitingForPlayers)
            return AvalonActionResult.Fail("Ván đấu đang diễn ra.");
        if (state.Players.Count < MinPlayers || state.Players.Count > MaxPlayers)
            return AvalonActionResult.Fail($"Avalon cần từ {MinPlayers} đến {MaxPlayers} người chơi (hiện có {state.Players.Count}).");

        if (enabledExpansions is not null)
        {
            state.EnabledExpansions = new HashSet<string>(enabledExpansions, StringComparer.OrdinalIgnoreCase);
        }

        rng ??= Random.Shared;

        var roles = BuildRoleDeck(state.Players.Count);
        Shuffle(roles, rng);

        for (var i = 0; i < state.Players.Count; i++)
        {
            state.Players[i].SeatIndex = i;
            state.Players[i].Role = roles[i];
            state.Players[i].Alignment = GetAlignment(roles[i]);
        }

        var sizes = QuestSizesByPlayerCount[state.Players.Count];
        state.Quests = [];
        for (var q = 0; q < 5; q++)
        {
            state.Quests.Add(new AvalonQuestRecord
            {
                QuestNumber = q + 1,
                RequiredTeamSize = sizes[q],
                RequiredFails = (q == 3 && state.Players.Count >= 7) ? 2 : 1,
                Outcome = AvalonQuestOutcome.Pending
            });
        }

        state.LeaderIndex = rng.Next(state.Players.Count);
        state.CurrentQuestIndex = 0;
        state.RejectedProposalsCount = 0;
        state.ProposedTeamIds = [];
        state.CurrentTeamVotes = [];
        state.CurrentQuestCards = [];
        state.VoteHistory = [];
        state.LadyPreviousHolderIds = [];
        state.LadyChecks = [];
        if (state.LadyOfTheLakeEnabled)
        {
            var ladyIdx = (state.LeaderIndex - 1 + state.Players.Count) % state.Players.Count;
            state.LadyHolderPlayerId = state.Players[ladyIdx].Id;
        }
        else
        {
            state.LadyHolderPlayerId = null;
        }
        state.AssassinatedPlayerId = null;
        state.WinningAlignment = null;
        state.WinReason = null;
        state.Phase = AvalonPhase.TeamBuilding;

        var leader = state.Players[state.LeaderIndex];
        var evilCount = state.Players.Count(p => p.Alignment == AvalonAlignment.Evil);
        var goodCount = state.Players.Count - evilCount;
        AppendLog(state, $"⚔️ Ván đấu Avalon bắt đầu! ({goodCount} Thiện vs {evilCount} Ác). Đội trưởng đầu tiên: {leader.DisplayName}.");
        return AvalonActionResult.Ok();
    }

    public static AvalonActionResult RestartGame(AvalonRoomState state, string requesterId, Random? rng = null)
    {
        var requester = state.Players.FirstOrDefault(p => p.Id == requesterId);
        if (requester is null || !requester.IsHost)
            return AvalonActionResult.Fail("Chỉ chủ phòng mới có thể chơi ván mới.");

        state.Phase = AvalonPhase.WaitingForPlayers;
        return StartGame(state, requesterId, rng);
    }

    public static AvalonActionResult ProposeTeam(AvalonRoomState state, string leaderId, IReadOnlyList<string> selectedPlayerIds)
    {
        if (state.Phase != AvalonPhase.TeamBuilding)
            return AvalonActionResult.Fail("Hiện không ở giai đoạn chọn đội làm nhiệm vụ.");

        var leader = state.Players[state.LeaderIndex];
        if (leader.Id != leaderId)
            return AvalonActionResult.Fail($"Chỉ Đội trưởng ({leader.DisplayName}) mới được đề cử đội.");

        var quest = state.Quests[state.CurrentQuestIndex];
        var distinctIds = selectedPlayerIds.Distinct().ToList();
        if (distinctIds.Count != quest.RequiredTeamSize)
            return AvalonActionResult.Fail($"Nhiệm vụ {quest.QuestNumber} cần chọn đúng {quest.RequiredTeamSize} thành viên.");

        foreach (var pid in distinctIds)
        {
            if (state.Players.All(p => p.Id != pid))
                return AvalonActionResult.Fail("Có thành viên không tồn tại trong phòng.");
        }

        state.ProposedTeamIds = distinctIds;
        state.CurrentTeamVotes = [];
        state.Phase = AvalonPhase.TeamVoting;

        var names = distinctIds
            .Select(id => state.Players.First(p => p.Id == id).DisplayName);
        AppendLog(state, $"👑 {leader.DisplayName} đề cử đội Nhiệm vụ {quest.QuestNumber}: {string.Join(", ", names)}. Mời cả bàn bỏ phiếu!");
        return AvalonActionResult.Ok();
    }

    public static AvalonActionResult SubmitTeamVote(AvalonRoomState state, string playerId, bool approve)
    {
        if (state.Phase != AvalonPhase.TeamVoting)
            return AvalonActionResult.Fail("Hiện không ở giai đoạn bỏ phiếu duyệt đội.");
        if (state.Players.All(p => p.Id != playerId))
            return AvalonActionResult.Fail("Người chơi không hợp lệ.");
        if (state.CurrentTeamVotes.ContainsKey(playerId))
            return AvalonActionResult.Fail("Bạn đã bỏ phiếu rồi.");

        state.CurrentTeamVotes[playerId] = approve;

        if (state.CurrentTeamVotes.Count < state.Players.Count)
            return AvalonActionResult.Ok();

        // All players voted — resolve proposal
        var approveCount = state.CurrentTeamVotes.Values.Count(v => v);
        var rejectCount = state.Players.Count - approveCount;
        var approved = approveCount > rejectCount;
        var quest = state.Quests[state.CurrentQuestIndex];
        var leader = state.Players[state.LeaderIndex];

        state.VoteHistory.Add(new AvalonVoteRoundRecord
        {
            QuestNumber = quest.QuestNumber,
            ProposalNumber = state.RejectedProposalsCount + 1,
            LeaderPlayerId = leader.Id,
            ProposedTeamIds = [.. state.ProposedTeamIds],
            ApproveCount = approveCount,
            RejectCount = rejectCount,
            Votes = new Dictionary<string, bool>(state.CurrentTeamVotes),
            Approved = approved
        });

        if (approved)
        {
            state.RejectedProposalsCount = 0;
            state.CurrentQuestCards = [];
            state.Phase = AvalonPhase.QuestExecution;
            AppendLog(state, $"✅ Đội được THÔNG QUA ({approveCount} Đồng ý / {rejectCount} Phản đối). Các thành viên bắt đầu thực hiện Nhiệm vụ {quest.QuestNumber}!");
        }
        else
        {
            state.RejectedProposalsCount++;
            AppendLog(state, $"❌ Đội bị TỪ CHỐI ({approveCount} Đồng ý / {rejectCount} Phản đối). Lần từ chối: {state.RejectedProposalsCount}/{MaxRejectedProposals}.");

            if (state.RejectedProposalsCount >= MaxRejectedProposals)
            {
                state.Phase = AvalonPhase.GameOver;
                state.WinningAlignment = AvalonAlignment.Evil;
                state.WinReason = "5 lần đề cử liên tiếp bị từ chối — Vương quốc rơi vào hỗn loạn, Phe Ác chiến thắng!";
                AppendLog(state, $"😈 {state.WinReason}");
            }
            else
            {
                state.LeaderIndex = (state.LeaderIndex + 1) % state.Players.Count;
                state.ProposedTeamIds = [];
                state.CurrentTeamVotes = [];
                state.Phase = AvalonPhase.TeamBuilding;
                AppendLog(state, $"👑 Chuyển quyền Đội trưởng sang {state.Players[state.LeaderIndex].DisplayName}.");
            }
        }

        return AvalonActionResult.Ok();
    }

    public static AvalonActionResult SubmitQuestCard(AvalonRoomState state, string playerId, bool success)
    {
        if (state.Phase != AvalonPhase.QuestExecution)
            return AvalonActionResult.Fail("Hiện không ở giai đoạn thực hiện nhiệm vụ.");

        var player = state.Players.FirstOrDefault(p => p.Id == playerId);
        if (player is null)
            return AvalonActionResult.Fail("Người chơi không hợp lệ.");
        if (!state.ProposedTeamIds.Contains(playerId))
            return AvalonActionResult.Fail("Bạn không nằm trong đội thực hiện nhiệm vụ này.");
        if (state.CurrentQuestCards.ContainsKey(playerId))
            return AvalonActionResult.Fail("Bạn đã nộp thẻ nhiệm vụ rồi.");
        if (!success && player.Alignment == AvalonAlignment.Good)
            return AvalonActionResult.Fail("Phe Thiện chỉ được phép đánh thẻ THÀNH CÔNG!");

        state.CurrentQuestCards[playerId] = success;

        if (state.CurrentQuestCards.Count < state.ProposedTeamIds.Count)
            return AvalonActionResult.Ok();

        // All mission members submitted — resolve quest anonymously
        var quest = state.Quests[state.CurrentQuestIndex];
        var successCount = state.CurrentQuestCards.Values.Count(v => v);
        var failCount = state.CurrentQuestCards.Count - successCount;
        var questFailed = failCount >= quest.RequiredFails;

        quest.TeamPlayerIds = [.. state.ProposedTeamIds];
        quest.SuccessVotes = successCount;
        quest.FailVotes = failCount;
        quest.Outcome = questFailed ? AvalonQuestOutcome.Failed : AvalonQuestOutcome.Succeeded;

        if (questFailed)
        {
            AppendLog(state, $"💥 Nhiệm vụ {quest.QuestNumber} THẤT BẠI! ({successCount} Thành công, {failCount} Phá hoại — cần {quest.RequiredFails} Phá hoại).");
        }
        else
        {
            AppendLog(state, $"🏆 Nhiệm vụ {quest.QuestNumber} THÀNH CÔNG! ({successCount} Thành công, {failCount} Phá hoại).");
        }

        var goodScore = state.Quests.Count(q => q.Outcome == AvalonQuestOutcome.Succeeded);
        var evilScore = state.Quests.Count(q => q.Outcome == AvalonQuestOutcome.Failed);

        if (evilScore >= 3)
        {
            state.Phase = AvalonPhase.GameOver;
            state.WinningAlignment = AvalonAlignment.Evil;
            state.WinReason = $"Phe Ác đã phá hoại thành công {evilScore} nhiệm vụ!";
            AppendLog(state, $"😈 {state.WinReason}");
            return AvalonActionResult.Ok();
        }

        if (goodScore >= 3)
        {
            state.Phase = AvalonPhase.Assassination;
            var assassin = state.Players.FirstOrDefault(p => p.Role == AvalonRole.Assassin);
            AppendLog(state, $"🗡️ Phe Thiện đã đạt 3 nhiệm vụ thành công! Giai đoạn ÁM SÁT: {(assassin?.DisplayName ?? "Sát Thủ")} có 1 cơ hội chỉ định Merlin để lật kèo!");
            return AvalonActionResult.Ok();
        }

        // Trigger Lady of the Lake after Quest 2, 3, and 4 (indices 1, 2, 3)
        if (state.LadyOfTheLakeEnabled &&
            state.CurrentQuestIndex is 1 or 2 or 3 &&
            state.LadyHolderPlayerId is not null)
        {
            var hasEligible = state.Players.Any(p =>
                p.Id != state.LadyHolderPlayerId &&
                !state.LadyPreviousHolderIds.Contains(p.Id));
            if (hasEligible)
            {
                state.Phase = AvalonPhase.LadyOfTheLake;
                var holder = state.Players.First(p => p.Id == state.LadyHolderPlayerId);
                AppendLog(state, $"🌊 Quý Bà Hồ Nước: {holder.DisplayName} hãy chọn 1 người chơi (chưa từng giữ token) để soi phe bí mật!");
                return AvalonActionResult.Ok();
            }
        }

        // Advance to next quest
        AdvanceToNextQuest(state);
        return AvalonActionResult.Ok();
    }

    public static AvalonActionResult UseLadyOfTheLake(AvalonRoomState state, string holderId, string targetPlayerId)
    {
        if (state.Phase != AvalonPhase.LadyOfTheLake)
            return AvalonActionResult.Fail("Hiện không phải giai đoạn Quý Bà Hồ Nước.");
        if (state.LadyHolderPlayerId != holderId)
            return AvalonActionResult.Fail("Chỉ người đang giữ token Quý Bà Hồ Nước mới được soi.");
        if (targetPlayerId == holderId)
            return AvalonActionResult.Fail("Không thể tự soi chính mình.");
        if (state.LadyPreviousHolderIds.Contains(targetPlayerId))
            return AvalonActionResult.Fail("Không thể soi người đã từng giữ Quý Bà Hồ Nước.");

        var holder = state.Players.FirstOrDefault(p => p.Id == holderId);
        var target = state.Players.FirstOrDefault(p => p.Id == targetPlayerId);
        if (holder is null || target is null)
            return AvalonActionResult.Fail("Người chơi không hợp lệ.");

        state.LadyChecks.Add(new AvalonLadyCheckRecord(holder.Id, target.Id, target.Alignment));
        state.LadyPreviousHolderIds.Add(holder.Id);
        state.LadyHolderPlayerId = target.Id;

        AppendLog(state, $"🌊 {holder.DisplayName} đã dùng Quý Bà Hồ Nước soi phe bí mật của {target.DisplayName} và chuyển token sang {target.DisplayName}!");

        AdvanceToNextQuest(state);
        return AvalonActionResult.Ok();
    }

    private static void AdvanceToNextQuest(AvalonRoomState state)
    {
        state.CurrentQuestIndex++;
        state.LeaderIndex = (state.LeaderIndex + 1) % state.Players.Count;
        state.ProposedTeamIds = [];
        state.CurrentTeamVotes = [];
        state.CurrentQuestCards = [];
        state.Phase = AvalonPhase.TeamBuilding;

        AppendLog(state, $"👑 Bước sang Nhiệm vụ {state.CurrentQuestIndex + 1}. Đội trưởng: {state.Players[state.LeaderIndex].DisplayName}.");
    }

    public static AvalonActionResult Assassinate(AvalonRoomState state, string assassinId, string targetPlayerId)
    {
        if (state.Phase != AvalonPhase.Assassination)
            return AvalonActionResult.Fail("Hiện không ở giai đoạn Ám sát.");

        var assassin = state.Players.FirstOrDefault(p => p.Id == assassinId);
        if (assassin is null || assassin.Role != AvalonRole.Assassin)
            return AvalonActionResult.Fail("Chỉ Sát Thủ (Assassin) mới được quyền ám sát.");

        var target = state.Players.FirstOrDefault(p => p.Id == targetPlayerId);
        if (target is null)
            return AvalonActionResult.Fail("Mục tiêu không hợp lệ.");
        if (target.Alignment == AvalonAlignment.Evil)
            return AvalonActionResult.Fail("Không thể ám sát đồng đội phe Ác!");

        state.AssassinatedPlayerId = target.Id;
        state.Phase = AvalonPhase.GameOver;

        if (target.Role == AvalonRole.Merlin)
        {
            state.WinningAlignment = AvalonAlignment.Evil;
            state.WinReason = $"🗡️ {assassin.DisplayName} đã ám sát ĐÚNG Merlin ({target.DisplayName})! Phe Ác lật kèo ngoạn mục!";
            AppendLog(state, state.WinReason);
        }
        else
        {
            state.WinningAlignment = AvalonAlignment.Good;
            state.WinReason = $"🛡️ {assassin.DisplayName} ám sát nhầm {target.DisplayName} ({GetRoleVietnameseName(target.Role)}). Merlin sống sót — Phe Thiện chiến thắng!";
            AppendLog(state, state.WinReason);
        }

        return AvalonActionResult.Ok();
    }

    public static AvalonPlayerViewDto ToPlayerView(AvalonRoomState state, string viewerId)
    {
        var viewer = state.Players.FirstOrDefault(p => p.Id == viewerId);
        var isStarted = state.Phase != AvalonPhase.WaitingForPlayers;
        var isGameOver = state.Phase == AvalonPhase.GameOver;

        var knownIntel = isStarted && viewer is not null
            ? ComputeNightIntel(state, viewer)
            : [];

        var knownMap = knownIntel.ToDictionary(k => k.PlayerId, k => k.Tag);

        // Hide individual vote choices (anonymous team voting): only expose totals!
        var sanitizedVoteHistory = state.VoteHistory.Select(v => new AvalonVoteRoundRecord
        {
            QuestNumber = v.QuestNumber,
            ProposalNumber = v.ProposalNumber,
            LeaderPlayerId = v.LeaderPlayerId,
            ProposedTeamIds = [.. v.ProposedTeamIds],
            ApproveCount = v.ApproveCount,
            RejectCount = v.RejectCount,
            Votes = [],
            Approved = v.Approved
        }).ToList();
        var lastVoteRound = sanitizedVoteHistory.LastOrDefault();

        var leaderPlayerId = isStarted && state.Players.Count > 0
            ? state.Players[state.LeaderIndex].Id
            : null;

        var playersDto = state.Players.Select(p =>
        {
            bool? lastVote = null;
            if (state.Phase == AvalonPhase.TeamVoting && p.Id == viewerId && state.CurrentTeamVotes.TryGetValue(p.Id, out var mv))
            {
                lastVote = mv;
            }

            return new AvalonPlayerPublicDto(
                p.Id,
                p.DisplayName,
                p.SeatIndex,
                p.IsHost,
                p.IsBot,
                p.IsConnected,
                isStarted && p.Id == leaderPlayerId,
                state.ProposedTeamIds.Contains(p.Id),
                state.Phase == AvalonPhase.TeamVoting && state.CurrentTeamVotes.ContainsKey(p.Id),
                lastVote,
                state.Phase == AvalonPhase.QuestExecution && state.CurrentQuestCards.ContainsKey(p.Id),
                (isGameOver || p.Id == viewerId) && isStarted ? p.Role : null,
                (isGameOver || p.Id == viewerId) && isStarted ? p.Alignment : null,
                knownMap.TryGetValue(p.Id, out var tag) ? tag : null,
                isStarted && state.LadyHolderPlayerId == p.Id,
                isStarted && state.LadyPreviousHolderIds.Contains(p.Id));
        }).ToList();

        var myHasVoted = state.Phase == AvalonPhase.TeamVoting && state.CurrentTeamVotes.ContainsKey(viewerId);
        bool? myVote = myHasVoted ? state.CurrentTeamVotes[viewerId] : null;
        var myOnMission = state.Phase == AvalonPhase.QuestExecution && state.ProposedTeamIds.Contains(viewerId);
        var myHasSubmitted = myOnMission && state.CurrentQuestCards.ContainsKey(viewerId);

        return new AvalonPlayerViewDto(
            state.RoomCode,
            state.Phase,
            viewerId,
            isStarted && viewer is not null ? viewer.Role : null,
            isStarted && viewer is not null ? viewer.Alignment : null,
            knownIntel,
            state.LeaderIndex,
            leaderPlayerId,
            state.CurrentQuestIndex,
            state.RejectedProposalsCount,
            state.Quests.Count(q => q.Outcome == AvalonQuestOutcome.Succeeded),
            state.Quests.Count(q => q.Outcome == AvalonQuestOutcome.Failed),
            state.Quests,
            state.ProposedTeamIds,
            myHasVoted,
            myVote,
            myOnMission,
            myHasSubmitted,
            myOnMission && !myHasSubmitted && viewer?.Alignment == AvalonAlignment.Evil,
            state.Phase == AvalonPhase.Assassination && viewer?.Role == AvalonRole.Assassin,
            state.LadyOfTheLakeEnabled,
            isStarted ? state.LadyHolderPlayerId : null,
            state.Phase == AvalonPhase.LadyOfTheLake && state.LadyHolderPlayerId == viewerId,
            playersDto,
            lastVoteRound,
            sanitizedVoteHistory,
            state.AssassinatedPlayerId,
            state.WinningAlignment,
            state.WinReason,
            state.ActionLog.TakeLast(40).ToList());
    }

    public static List<AvalonKnownIntelDto> ComputeNightIntel(AvalonRoomState state, AvalonPlayer viewer)
    {
        var list = new List<AvalonKnownIntelDto>();

        switch (viewer.Role)
        {
            case AvalonRole.Merlin:
                // Merlin sees all Evil except Mordred
                foreach (var p in state.Players)
                {
                    if (p.Id == viewer.Id) continue;
                    if (p.Alignment == AvalonAlignment.Evil && p.Role != AvalonRole.Mordred)
                    {
                        list.Add(new AvalonKnownIntelDto(p.Id, p.DisplayName, AvalonKnownTag.Evil));
                    }
                }
                break;

            case AvalonRole.Percival:
                // Percival sees Merlin and Morgana without knowing which is which
                foreach (var p in state.Players)
                {
                    if (p.Id == viewer.Id) continue;
                    if (p.Role is AvalonRole.Merlin or AvalonRole.Morgana)
                    {
                        list.Add(new AvalonKnownIntelDto(p.Id, p.DisplayName, AvalonKnownTag.MerlinOrMorgana));
                    }
                }
                break;

            case AvalonRole.Assassin:
            case AvalonRole.Morgana:
            case AvalonRole.Mordred:
            case AvalonRole.Minion:
                // Evil sees other Evil teammates except Oberon
                foreach (var p in state.Players)
                {
                    if (p.Id == viewer.Id) continue;
                    if (p.Alignment == AvalonAlignment.Evil && p.Role != AvalonRole.Oberon)
                    {
                        list.Add(new AvalonKnownIntelDto(p.Id, p.DisplayName, AvalonKnownTag.EvilTeammate));
                    }
                }
                break;

            case AvalonRole.Oberon:
            case AvalonRole.LoyalServant:
            default:
                break;
        }

        // Merge private Lady of the Lake checks performed by this viewer
        foreach (var check in state.LadyChecks.Where(c => c.InspectorPlayerId == viewer.Id))
        {
            var target = state.Players.FirstOrDefault(p => p.Id == check.TargetPlayerId);
            if (target is null) continue;
            list.RemoveAll(k => k.PlayerId == target.Id);
            list.Add(new AvalonKnownIntelDto(
                target.Id,
                target.DisplayName,
                check.TargetAlignment == AvalonAlignment.Good
                    ? AvalonKnownTag.LadyCheckedGood
                    : AvalonKnownTag.LadyCheckedEvil));
        }

        return list;
    }

    public static List<AvalonRole> BuildRoleDeck(int playerCount) => playerCount switch
    {
        5 => [AvalonRole.Merlin, AvalonRole.Percival, AvalonRole.LoyalServant, AvalonRole.Assassin, AvalonRole.Morgana],
        6 => [AvalonRole.Merlin, AvalonRole.Percival, AvalonRole.LoyalServant, AvalonRole.LoyalServant, AvalonRole.Assassin, AvalonRole.Morgana],
        7 => [AvalonRole.Merlin, AvalonRole.Percival, AvalonRole.LoyalServant, AvalonRole.LoyalServant, AvalonRole.Assassin, AvalonRole.Morgana, AvalonRole.Mordred],
        8 => [AvalonRole.Merlin, AvalonRole.Percival, AvalonRole.LoyalServant, AvalonRole.LoyalServant, AvalonRole.LoyalServant, AvalonRole.Assassin, AvalonRole.Morgana, AvalonRole.Mordred],
        9 => [AvalonRole.Merlin, AvalonRole.Percival, AvalonRole.LoyalServant, AvalonRole.LoyalServant, AvalonRole.LoyalServant, AvalonRole.LoyalServant, AvalonRole.Assassin, AvalonRole.Morgana, AvalonRole.Mordred],
        10 => [AvalonRole.Merlin, AvalonRole.Percival, AvalonRole.LoyalServant, AvalonRole.LoyalServant, AvalonRole.LoyalServant, AvalonRole.LoyalServant, AvalonRole.Assassin, AvalonRole.Morgana, AvalonRole.Mordred, AvalonRole.Oberon],
        _ => throw new ArgumentOutOfRangeException(nameof(playerCount))
    };

    public static AvalonAlignment GetAlignment(AvalonRole role) => role switch
    {
        AvalonRole.Merlin or AvalonRole.Percival or AvalonRole.LoyalServant => AvalonAlignment.Good,
        _ => AvalonAlignment.Evil
    };

    public static string GetRoleVietnameseName(AvalonRole role) => role switch
    {
        AvalonRole.Merlin => "Merlin (Tiên Tri)",
        AvalonRole.Percival => "Percival (Hộ Vệ)",
        AvalonRole.LoyalServant => "Cận Vệ Arthur",
        AvalonRole.Assassin => "Sát Thủ (Assassin)",
        AvalonRole.Morgana => "Morgana (Phù Thủy)",
        AvalonRole.Mordred => "Mordred (Chúa Tể)",
        AvalonRole.Oberon => "Oberon (Độc Hành)",
        AvalonRole.Minion => "Tay Sai Mordred",
        _ => role.ToString()
    };

    /// <summary>
    /// Executes one Bot decision if any Bot currently has a pending action.
    /// Returns true if a bot acted.
    /// </summary>
    public static bool StepOneBotAction(AvalonRoomState state, Random? rng = null)
    {
        rng ??= Random.Shared;

        if (state.Phase == AvalonPhase.TeamBuilding)
        {
            var leader = state.Players[state.LeaderIndex];
            if (!leader.IsBot) return false;

            var quest = state.Quests[state.CurrentQuestIndex];
            var pool = state.Players.Select(p => p.Id).ToList();
            var team = new List<string> { leader.Id };
            pool.Remove(leader.Id);

            // Merlin avoids picking known evil
            if (leader.Role == AvalonRole.Merlin)
            {
                var knownEvil = ComputeNightIntel(state, leader).Select(k => k.PlayerId).ToHashSet();
                var safe = pool.Where(id => !knownEvil.Contains(id)).ToList();
                Shuffle(safe, rng);
                foreach (var id in safe)
                {
                    if (team.Count < quest.RequiredTeamSize) team.Add(id);
                }
            }

            Shuffle(pool, rng);
            foreach (var id in pool)
            {
                if (team.Count < quest.RequiredTeamSize && !team.Contains(id))
                    team.Add(id);
            }

            return ProposeTeam(state, leader.Id, team).IsOk;
        }

        if (state.Phase == AvalonPhase.TeamVoting)
        {
            var bot = state.Players.FirstOrDefault(p => p.IsBot && !state.CurrentTeamVotes.ContainsKey(p.Id));
            if (bot is null) return false;

            bool approve;
            if (state.RejectedProposalsCount >= 4)
            {
                // On 5th proposal: Good must approve to avoid auto-loss; Evil rejects!
                approve = bot.Alignment == AvalonAlignment.Good;
            }
            else if (bot.Alignment == AvalonAlignment.Evil)
            {
                var evilOnTeam = state.ProposedTeamIds.Any(id =>
                    state.Players.First(p => p.Id == id).Alignment == AvalonAlignment.Evil);
                approve = evilOnTeam || rng.NextDouble() < 0.35;
            }
            else if (bot.Role == AvalonRole.Merlin)
            {
                var knownEvil = ComputeNightIntel(state, bot).Select(k => k.PlayerId).ToHashSet();
                var hasKnownEvil = state.ProposedTeamIds.Any(id => knownEvil.Contains(id));
                approve = !hasKnownEvil || (state.CurrentQuestIndex == 0 && rng.NextDouble() < 0.3);
            }
            else
            {
                approve = state.ProposedTeamIds.Contains(bot.Id) || rng.NextDouble() < 0.65;
            }

            return SubmitTeamVote(state, bot.Id, approve).IsOk;
        }

        if (state.Phase == AvalonPhase.QuestExecution)
        {
            var botId = state.ProposedTeamIds.FirstOrDefault(id =>
                !state.CurrentQuestCards.ContainsKey(id) &&
                state.Players.First(p => p.Id == id).IsBot);
            if (botId is null) return false;

            var bot = state.Players.First(p => p.Id == botId);
            bool playSuccess = true;
            if (bot.Alignment == AvalonAlignment.Evil)
            {
                // Evil bots usually fail, sometimes blend in on Quest 1
                playSuccess = state.CurrentQuestIndex == 0 && rng.NextDouble() < 0.25;
            }

            return SubmitQuestCard(state, bot.Id, playSuccess).IsOk;
        }

        if (state.Phase == AvalonPhase.LadyOfTheLake && state.LadyHolderPlayerId is not null)
        {
            var holder = state.Players.FirstOrDefault(p => p.Id == state.LadyHolderPlayerId && p.IsBot);
            if (holder is null) return false;

            var eligible = state.Players
                .Where(p => p.Id != holder.Id && !state.LadyPreviousHolderIds.Contains(p.Id))
                .ToList();
            if (eligible.Count == 0) return false;
            var target = eligible[rng.Next(eligible.Count)];
            return UseLadyOfTheLake(state, holder.Id, target.Id).IsOk;
        }

        if (state.Phase == AvalonPhase.Assassination)
        {
            var assassin = state.Players.FirstOrDefault(p => p.Role == AvalonRole.Assassin && p.IsBot);
            if (assassin is null) return false;

            var goodTargets = state.Players.Where(p => p.Alignment == AvalonAlignment.Good).ToList();
            if (goodTargets.Count == 0) return false;
            var target = goodTargets[rng.Next(goodTargets.Count)];
            return Assassinate(state, assassin.Id, target.Id).IsOk;
        }

        return false;
    }

    private static void Shuffle<T>(IList<T> list, Random rng)
    {
        for (var i = list.Count - 1; i > 0; i--)
        {
            var j = rng.Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    private static void AppendLog(AvalonRoomState state, string message)
    {
        state.ActionLog.Add(message);
        if (state.ActionLog.Count > 120)
            state.ActionLog.RemoveRange(0, state.ActionLog.Count - 120);
    }
}

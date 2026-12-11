export type AvalonPhase =
  | 'WaitingForPlayers'
  | 'TeamBuilding'
  | 'TeamVoting'
  | 'QuestExecution'
  | 'LadyOfTheLake'
  | 'Assassination'
  | 'GameOver';

export type AvalonAlignment = 'Good' | 'Evil';

export type AvalonRole =
  | 'Merlin'
  | 'Percival'
  | 'LoyalServant'
  | 'Assassin'
  | 'Morgana'
  | 'Mordred'
  | 'Oberon'
  | 'Minion';

export type AvalonQuestOutcome = 'Pending' | 'Succeeded' | 'Failed';

export type AvalonKnownTag =
  | 'Evil'
  | 'MerlinOrMorgana'
  | 'EvilTeammate'
  | 'LadyCheckedGood'
  | 'LadyCheckedEvil';

export interface AvalonQuestRecord {
  questNumber: number;
  requiredTeamSize: number;
  requiredFails: number;
  outcome: AvalonQuestOutcome;
  teamPlayerIds: string[];
  successVotes: number;
  failVotes: number;
}

export interface AvalonVoteRoundRecord {
  questNumber: number;
  proposalNumber: number;
  leaderPlayerId: string;
  proposedTeamIds: string[];
  approveCount: number;
  rejectCount: number;
  votes: Record<string, boolean>;
  approved: boolean;
}

export interface AvalonKnownIntelDto {
  playerId: string;
  displayName: string;
  tag: AvalonKnownTag;
}

export interface AvalonPlayerPublicDto {
  id: string;
  displayName: string;
  seatIndex: number;
  isHost: boolean;
  isBot: boolean;
  isConnected: boolean;
  isLeader: boolean;
  isOnProposedTeam: boolean;
  hasVoted: boolean;
  lastVote: boolean | null;
  hasSubmittedQuestCard: boolean;
  revealedRole: AvalonRole | null;
  revealedAlignment: AvalonAlignment | null;
  knownTag: AvalonKnownTag | null;
  hasLadyToken: boolean;
  wasLadyHolder: boolean;
}

export interface AvalonPlayerViewState {
  roomCode: string;
  phase: AvalonPhase;
  viewerPlayerId: string;
  myRole: AvalonRole | null;
  myAlignment: AvalonAlignment | null;
  knownIntel: AvalonKnownIntelDto[];
  leaderIndex: number;
  leaderPlayerId: string | null;
  currentQuestIndex: number;
  rejectedProposalsCount: number;
  goodScore: number;
  evilScore: number;
  quests: AvalonQuestRecord[];
  proposedTeamIds: string[];
  myHasVoted: boolean;
  myVote: boolean | null;
  myOnMission: boolean;
  myHasSubmittedQuestCard: boolean;
  canPlayFail: boolean;
  canAssassinate: boolean;
  ladyOfTheLakeEnabled: boolean;
  ladyHolderPlayerId: string | null;
  canUseLadyOfTheLake: boolean;
  players: AvalonPlayerPublicDto[];
  lastVoteRound: AvalonVoteRoundRecord | null;
  voteHistory: AvalonVoteRoundRecord[];
  assassinatedPlayerId: string | null;
  winningAlignment: AvalonAlignment | null;
  winReason: string | null;
  actionLog: string[];
}

export const AVALON_ROLE_META: Record<
  AvalonRole,
  { name: string; icon: string; alignment: AvalonAlignment; desc: string }
> = {
  Merlin: {
    name: 'Merlin (Tiên Tri)',
    icon: '🧙‍♂️',
    alignment: 'Good',
    desc: 'Biết tất cả phe Ác (trừ Mordred). Hãy dẫn dắt phe Thiện một cách khéo léo để không bị Sát Thủ phát hiện!',
  },
  Percival: {
    name: 'Percival (Hộ Vệ)',
    icon: '🛡️',
    alignment: 'Good',
    desc: 'Thấy 2 người có thể là Merlin (Merlin thật & Morgana giả). Hãy suy luận để bảo vệ Merlin thật!',
  },
  LoyalServant: {
    name: 'Cận Vệ Arthur',
    icon: '⚔️',
    alignment: 'Good',
    desc: 'Trung thành tuyệt đối với Vua Arthur. Quan sát lá phiếu và lập luận để tìm ra kẻ phá hoại.',
  },
  Assassin: {
    name: 'Sát Thủ (Assassin)',
    icon: '🗡️',
    alignment: 'Evil',
    desc: 'Biết đồng đội phe Ác (trừ Oberon). Nếu phe Thiện thắng 3 nhiệm vụ, bạn được ám sát 1 người — trúng Merlin sẽ lật kèo thắng!',
  },
  Morgana: {
    name: 'Morgana (Phù Thủy)',
    icon: '🔮',
    alignment: 'Evil',
    desc: 'Biết đồng đội phe Ác và hiện thân giống Merlin trong mắt Percival để đánh lừa phe Thiện.',
  },
  Mordred: {
    name: 'Mordred (Chúa Tể)',
    icon: '👑',
    alignment: 'Evil',
    desc: 'Ẩn mình khỏi tầm nhìn của Merlin! Ngay cả Tiên Tri cũng không biết bạn là phe Ác.',
  },
  Oberon: {
    name: 'Oberon (Độc Hành)',
    icon: '🌑',
    alignment: 'Evil',
    desc: 'Phe Ác đơn độc: không biết đồng đội và đồng đội cũng không biết bạn (chỉ Merlin nhìn thấy bạn).',
  },
  Minion: {
    name: 'Tay Sai Mordred',
    icon: '😈',
    alignment: 'Evil',
    desc: 'Biết đồng đội phe Ác. Hãy trà trộn vào đội nhiệm vụ và phá hoại khi có cơ hội.',
  },
};

export function getKnownTagLabel(tag: AvalonKnownTag): { text: string; tone: 'evil' | 'mystic' } {
  switch (tag) {
    case 'Evil':
      return { text: '😈 Phe Ác', tone: 'evil' };
    case 'EvilTeammate':
      return { text: '🗡️ Đồng đội Ác', tone: 'evil' };
    case 'LadyCheckedEvil':
      return { text: '🌊 Soi: PHE ÁC', tone: 'evil' };
    case 'LadyCheckedGood':
      return { text: '🌊 Soi: PHE THIỆN', tone: 'mystic' };
    case 'MerlinOrMorgana':
      return { text: '🔮 Merlin / Morgana', tone: 'mystic' };
  }
}

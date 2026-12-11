export type WerewolfPhase =
  | 'WaitingForPlayers'
  | 'NightActions'
  | 'NightWitch'
  | 'HunterRevenge'
  | 'DayDiscussion'
  | 'DayVoting'
  | 'GameOver';

export type WerewolfFaction = 'Villager' | 'Werewolf' | 'Neutral';

export type WerewolfRole =
  | 'Werewolf'
  | 'AlphaWolf'
  | 'WolfCub'
  | 'WolfSeer'
  | 'Villager'
  | 'Seer'
  | 'Bodyguard'
  | 'Witch'
  | 'Hunter'
  | 'Elder'
  | 'Knight'
  | 'Cupid'
  | 'Mayor'
  | 'Jester';

export interface WerewolfPlayerPublicDto {
  id: string;
  displayName: string;
  seatIndex: number;
  isHost: boolean;
  isBot: boolean;
  isConnected: boolean;
  isAlive: boolean;
  isWolfTeammate: boolean;
  isMyLover: boolean;
  hasVotedDay: boolean;
  votesReceived: number;
  revealedRole: WerewolfRole | null;
  revealedFaction: WerewolfFaction | null;
}

export interface WerewolfPlayerViewState {
  roomCode: string;
  phase: WerewolfPhase;
  viewerPlayerId: string;
  dayNumber: number;
  myRole: WerewolfRole | null;
  myFaction: WerewolfFaction | null;
  myIsAlive: boolean;
  myLoverName: string | null;
  myPrivateIntel: string[];
  configuredRoles: WerewolfRole[];
  needsCupidAction: boolean;
  needsBodyguardAction: boolean;
  lastProtectedPlayerId: string | null;
  needsWolfAction: boolean;
  canUseAlphaCurse: boolean;
  alphaWantsCurseTonight: boolean;
  wolvesBitesAllowedTonight: number;
  wolfTargetVotes: Record<string, string>;
  needsSeerAction: boolean;
  needsWolfSeerAction: boolean;
  needsWitchAction: boolean;
  witchCanHeal: boolean;
  witchCanPoison: boolean;
  witchSeesVictimIds: string[];
  needsHunterAction: boolean;
  myHasVotedDay: boolean;
  myDayVoteTargetId: string | null;
  lastNightAnnouncement: string | null;
  lastDayAnnouncement: string | null;
  players: WerewolfPlayerPublicDto[];
  winningFaction: WerewolfFaction | null;
  winSummary: string | null;
  actionLog: string[];
}

export interface WerewolfRoleMeta {
  id: WerewolfRole;
  name: string;
  icon: string;
  faction: WerewolfFaction;
  desc: string;
  maxRecommended: number;
}

export const WEREWOLF_ROLES: WerewolfRoleMeta[] = [
  {
    id: 'Werewolf',
    name: 'Ma Sói',
    icon: '🐺',
    faction: 'Werewolf',
    desc: 'Ban đêm cùng đồng đội chọn cắn 1 người.',
    maxRecommended: 6,
  },
  {
    id: 'AlphaWolf',
    name: 'Sói Nguyền',
    icon: '🩸',
    faction: 'Werewolf',
    desc: '1 lần duy nhất cả ván biến nạn nhân thành Ma Sói thay vì giết!',
    maxRecommended: 1,
  },
  {
    id: 'WolfCub',
    name: 'Sói Con',
    icon: '🐾',
    faction: 'Werewolf',
    desc: 'Khi Sói Con chết, đêm tiếp theo bầy Sói được cắn 2 người!',
    maxRecommended: 1,
  },
  {
    id: 'WolfSeer',
    name: 'Sói Tiên Tri',
    icon: '🔮🐺',
    faction: 'Werewolf',
    desc: 'Vừa là Ma Sói, vừa soi được vai trò chính xác của 1 người mỗi đêm.',
    maxRecommended: 1,
  },
  {
    id: 'Seer',
    name: 'Tiên Tri',
    icon: '🔮',
    faction: 'Villager',
    desc: 'Mỗi đêm soi 1 người để biết họ là Phe Sói hay Phe Dân.',
    maxRecommended: 1,
  },
  {
    id: 'Bodyguard',
    name: 'Bảo Vệ',
    icon: '🛡️',
    faction: 'Villager',
    desc: 'Mỗi đêm bảo vệ 1 người khỏi bị Sói cắn (không lặp 2 đêm liền).',
    maxRecommended: 1,
  },
  {
    id: 'Witch',
    name: 'Phù Thủy',
    icon: '🧙‍♀️',
    faction: 'Villager',
    desc: 'Có 1 Bình Cứu (thấy nạn nhân đêm nay) & 1 Bình Độc dùng cả ván.',
    maxRecommended: 1,
  },
  {
    id: 'Hunter',
    name: 'Thợ Săn',
    icon: '🔫',
    faction: 'Villager',
    desc: 'Khi chết (bị cắn hoặc treo cổ), bắn kéo theo 1 người bất kỳ!',
    maxRecommended: 1,
  },
  {
    id: 'Elder',
    name: 'Già Làng',
    icon: '👴',
    faction: 'Villager',
    desc: 'Có 2 mạng trước Sói cắn (lần đầu bị Sói cắn sẽ sống sót!).',
    maxRecommended: 1,
  },
  {
    id: 'Knight',
    name: 'Hiệp Sĩ',
    icon: '⚔️',
    faction: 'Villager',
    desc: 'Nếu bị Sói cắn chết ban đêm, đâm chết theo 1 con Sói!',
    maxRecommended: 1,
  },
  {
    id: 'Cupid',
    name: 'Thần Tình Yêu',
    icon: '💘',
    faction: 'Villager',
    desc: 'Đêm 1 ghép đôi 2 người: 1 người chết thì người kia chết theo!',
    maxRecommended: 1,
  },
  {
    id: 'Mayor',
    name: 'Thị Trưởng',
    icon: '🎖️',
    faction: 'Villager',
    desc: 'Phiếu treo cổ ban ngày của bạn được tính bằng 2 phiếu!',
    maxRecommended: 1,
  },
  {
    id: 'Villager',
    name: 'Dân Làng',
    icon: '🧑‍🌾',
    faction: 'Villager',
    desc: 'Không có kỹ năng đêm — dùng suy luận & bỏ phiếu tìm Ma Sói.',
    maxRecommended: 12,
  },
  {
    id: 'Jester',
    name: 'Chán Đời',
    icon: '🤡',
    faction: 'Neutral',
    desc: 'Phe thứ 3: Chỉ cần bị dân làng treo cổ ban ngày là THẮNG NGAY!',
    maxRecommended: 1,
  },
];

export const WEREWOLF_ROLE_MAP: Record<WerewolfRole, WerewolfRoleMeta> = Object.fromEntries(
  WEREWOLF_ROLES.map((r) => [r.id, r])
) as Record<WerewolfRole, WerewolfRoleMeta>;

export function buildRecommendedWerewolfRoles(count: number): WerewolfRole[] {
  const n = Math.max(5, Math.min(16, count));
  if (n === 5) return ['Werewolf', 'Seer', 'Bodyguard', 'Villager', 'Villager'];
  if (n === 6) return ['Werewolf', 'Werewolf', 'Seer', 'Bodyguard', 'Hunter', 'Villager'];
  if (n === 7) return ['Werewolf', 'Werewolf', 'Seer', 'Bodyguard', 'Witch', 'Hunter', 'Villager'];
  const roles: WerewolfRole[] = ['AlphaWolf', 'Werewolf'];
  if (n >= 9) roles.push('WolfCub');
  if (n >= 12) roles.push('WolfSeer');
  roles.push('Seer', 'Bodyguard', 'Witch', 'Hunter', 'Cupid');
  if (n >= 9) roles.push('Elder');
  if (n >= 10) roles.push('Jester');
  if (n >= 11) roles.push('Knight');
  if (n >= 12) roles.push('Mayor');
  while (roles.length < n) roles.push('Villager');
  return roles.slice(0, n);
}

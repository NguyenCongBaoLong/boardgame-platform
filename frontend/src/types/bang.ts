import type { GameEvent } from './game';

export type BangPhase =
  | 'WaitingForPlayers'
  | 'ChoosingCharacter'
  | 'TurnPlay'
  | 'PendingResponse'
  | 'PendingGeneralStore'
  | 'TurnDiscard'
  | 'GameOver';

export type BangSuit = 'Spades' | 'Hearts' | 'Diamonds' | 'Clubs';

export type BangCardType =
  | 'Bang'
  | 'Missed'
  | 'Beer'
  | 'Saloon'
  | 'Stagecoach'
  | 'WellsFargo'
  | 'Panic'
  | 'CatBalou'
  | 'Gatling'
  | 'Indians'
  | 'Duel'
  | 'GeneralStore'
  | 'Volcanic'
  | 'Schofield'
  | 'Remington'
  | 'RevCarabine'
  | 'Winchester'
  | 'Barrel'
  | 'Mustang'
  | 'Scope'
  | 'Jail'
  | 'Dynamite'
  // Dodge City expansion
  | 'Dodge'
  | 'Punch'
  | 'Springfield'
  | 'Tequila'
  | 'Whisky'
  | 'Brawl'
  | 'PonyExpress';

export interface BangCard {
  id: string;
  type: BangCardType;
  suit: BangSuit;
  rank: number;
  rankLabel?: string;
}

export interface BangPlayerPublicView {
  playerId: string;
  displayName: string;
  isHost: boolean;
  isBot: boolean;
  isConnected: boolean;
  isAlive: boolean;
  revealedRole: string | null;
  characterId: string;
  characterName: string;
  characterAbility: string;
  hp: number;
  maxHp: number;
  handCount: number;
  weapon: BangCard | null;
  equipment: BangCard[];
  isCurrentTurn: boolean;
  distanceFromViewer: number | null;
}

export interface BangPendingResponseView {
  kind: 'BangAttack' | 'GatlingAttack' | 'IndiansAttack' | 'DuelChallenge';
  sourcePlayerId: string;
  targetPlayerId: string;
  requiredMissedCount: number;
  missedPlayedSoFar: number;
  canUseBarrel: boolean;
}

export interface BangCharacterOptionView {
  characterId: string;
  name: string;
  baseHp: number;
  abilityText: string;
}

export interface BangGeneralStoreView {
  offeredCards: BangCard[];
  currentPickerPlayerId: string | null;
}

export interface BangPlayerViewState {
  roomCode: string;
  stateVersion: number;
  phase: BangPhase;
  viewerPlayerId: string;
  myRole: string | null;
  myCharacterChoices: BangCharacterOptionView[] | null;
  waitingForCharacterPickCount: number;
  players: BangPlayerPublicView[];
  myHand: BangCard[];
  viewerWeaponRange: number;
  bangsPlayedThisTurn: number;
  canPlayUnlimitedBangs: boolean;
  drawPileCount: number;
  topDiscardCard: BangCard | null;
  discardPileCount: number;
  currentTurnPlayerId: string | null;
  pendingResponse: BangPendingResponseView | null;
  generalStore: BangGeneralStoreView | null;
  winningTeam: string | null;
  eventLog: GameEvent[];
}

export const BANG_SUIT_META: Record<BangSuit, { symbol: string; isRed: boolean }> = {
  Spades: { symbol: '♠', isRed: false },
  Hearts: { symbol: '♥', isRed: true },
  Diamonds: { symbol: '♦', isRed: true },
  Clubs: { symbol: '♣', isRed: false },
};

export function formatBangRank(rank: number): string {
  if (rank === 11) return 'J';
  if (rank === 12) return 'Q';
  if (rank === 13) return 'K';
  if (rank === 14) return 'A';
  return String(rank);
}

export const BANG_ROLE_META: Record<string, { label: string; icon: string; tone: string }> = {
  Sheriff: { label: 'Cảnh sát trưởng', icon: '⭐', tone: 'sheriff' },
  Deputy: { label: 'Phó cảnh sát', icon: '🛡️', tone: 'deputy' },
  Outlaw: { label: 'Tướng cướp', icon: '🤠', tone: 'outlaw' },
  Renegade: { label: 'Kẻ phản bội', icon: '🐺', tone: 'renegade' },
};

export interface BangCardMeta {
  title: string;
  tag: string;
  icon: string;
  desc: string;
  border: 'brown' | 'blue';
  needsTarget?: boolean;
  canTargetEquipment?: boolean;
  maxRange?: number;
}

export const BANG_CARD_META: Record<BangCardType, BangCardMeta> = {
  Bang: {
    title: 'BANG!',
    tag: 'BANG',
    icon: '🔫',
    desc: 'Bắn 1 mục tiêu trong tầm súng',
    border: 'brown',
    needsTarget: true,
  },
  Missed: {
    title: 'MISSED!',
    tag: 'NÉ',
    icon: '💨',
    desc: 'Né 1 phát bắn BANG! hoặc Gatling',
    border: 'brown',
  },
  Beer: {
    title: 'BEER',
    tag: 'BIA',
    icon: '🍺',
    desc: 'Hồi +1 HP (tự cứu khi về 0 HP)',
    border: 'brown',
  },
  Saloon: {
    title: 'SALOON',
    tag: 'QUÁN',
    icon: '🍻',
    desc: 'Tất cả người sống hồi +1 HP',
    border: 'brown',
  },
  Stagecoach: {
    title: 'STAGECOACH',
    tag: '+2 LÁ',
    icon: '🐎',
    desc: 'Rút ngay 2 lá bài',
    border: 'brown',
  },
  WellsFargo: {
    title: 'WELLS FARGO',
    tag: '+3 LÁ',
    icon: '💰',
    desc: 'Rút ngay 3 lá bài',
    border: 'brown',
  },
  Panic: {
    title: 'PANIC!',
    tag: 'CƯỚP',
    icon: '🖐️',
    desc: 'Cướp 1 lá bài ở khoảng cách 1',
    border: 'brown',
    needsTarget: true,
    canTargetEquipment: true,
    maxRange: 1,
  },
  CatBalou: {
    title: 'CAT BALOU',
    tag: 'HỦY',
    icon: '💥',
    desc: 'Ép bỏ 1 lá của bất kỳ ai',
    border: 'brown',
    needsTarget: true,
    canTargetEquipment: true,
  },
  Gatling: {
    title: 'GATLING',
    tag: 'XẢ SÚNG',
    icon: '🔥',
    desc: 'Bắn toàn bộ người chơi khác',
    border: 'brown',
  },
  Indians: {
    title: 'INDIANS!',
    tag: 'BỘ LẠC',
    icon: '🏹',
    desc: 'Mọi người bỏ BANG! hoặc -1 HP',
    border: 'brown',
  },
  Duel: {
    title: 'DUEL',
    tag: 'ĐẤU SÚNG',
    icon: '⚔️',
    desc: 'Đấu tay đôi luân phiên bỏ BANG!',
    border: 'brown',
    needsTarget: true,
  },
  GeneralStore: {
    title: 'GENERAL STORE',
    tag: 'CHỢ',
    icon: '🏪',
    desc: 'Lật bài cho mọi người chọn vòng tròn',
    border: 'brown',
  },
  Volcanic: {
    title: 'VOLCANIC (1)',
    tag: 'SÚNG 1',
    icon: '🔫',
    desc: 'Tầm 1 · Bắn vô hạn BANG!/lượt',
    border: 'blue',
  },
  Schofield: {
    title: 'SCHOFIELD (2)',
    tag: 'SÚNG 2',
    icon: '🔫',
    desc: 'Tầm bắn 2',
    border: 'blue',
  },
  Remington: {
    title: 'REMINGTON (3)',
    tag: 'SÚNG 3',
    icon: '🔫',
    desc: 'Tầm bắn 3',
    border: 'blue',
  },
  RevCarabine: {
    title: 'CARABINE (4)',
    tag: 'SÚNG 4',
    icon: '🔫',
    desc: 'Tầm bắn 4',
    border: 'blue',
  },
  Winchester: {
    title: 'WINCHESTER (5)',
    tag: 'SÚNG 5',
    icon: '🔫',
    desc: 'Tầm bắn 5',
    border: 'blue',
  },
  Barrel: {
    title: 'BARREL',
    tag: 'THÙNG',
    icon: '🛢️',
    desc: 'Bị bắn rút kiểm tra ♥ để né đạn',
    border: 'blue',
  },
  Mustang: {
    title: 'MUSTANG',
    tag: 'NGỰA',
    icon: '🐴',
    desc: 'Người khác nhìn bạn +1 khoảng cách',
    border: 'blue',
  },
  Scope: {
    title: 'SCOPE',
    tag: 'NGẮM',
    icon: '🔭',
    desc: 'Bạn nhìn người khác -1 khoảng cách',
    border: 'blue',
  },
  Jail: {
    title: 'JAIL',
    tag: 'TÙ',
    icon: '⛓️',
    desc: 'Bỏ tù 1 người (trừ Sheriff) — rút ♥ để thoát',
    border: 'blue',
    needsTarget: true,
  },
  Dynamite: {
    title: 'DYNAMITE',
    tag: 'BOM',
    icon: '🧨',
    desc: 'Chuyền vòng — rút 2-9♠ nổ -3 HP!',
    border: 'blue',
  },
  // Dodge City expansion
  Dodge: {
    title: 'DODGE',
    tag: 'NÉ +1',
    icon: '🤸',
    desc: 'Né 1 phát đạn như Missed! & rút thêm 1 lá',
    border: 'brown',
  },
  Punch: {
    title: 'PUNCH',
    tag: 'ĐẤM',
    icon: '👊',
    desc: 'Tấn công 1 đối thủ ở khoảng cách 1 (cần Missed! né)',
    border: 'brown',
    needsTarget: true,
    maxRange: 1,
  },
  Springfield: {
    title: 'SPRINGFIELD',
    tag: 'BẮN XA',
    icon: '🎯',
    desc: 'Bắn bất kỳ ai không kể khoảng cách (cần Missed! né)',
    border: 'brown',
    needsTarget: true,
  },
  Tequila: {
    title: 'TEQUILA',
    tag: '+1 HP',
    icon: '🥃',
    desc: 'Hồi +1 HP cho bản thân hoặc 1 người chơi bất kỳ',
    border: 'brown',
    needsTarget: true,
  },
  Whisky: {
    title: 'WHISKY',
    tag: '+2 HP',
    icon: '🍾',
    desc: 'Hồi ngay +2 HP cho bản thân',
    border: 'brown',
  },
  Brawl: {
    title: 'BRAWL',
    tag: 'ẨU ĐẢ',
    icon: '💢',
    desc: 'Mọi đối thủ khác bị bỏ 1 lá bài hoặc trang bị',
    border: 'brown',
  },
  PonyExpress: {
    title: 'PONY EXPRESS',
    tag: '+3 LÁ',
    icon: '🐴',
    desc: 'Rút ngay 3 lá bài',
    border: 'brown',
  },
};

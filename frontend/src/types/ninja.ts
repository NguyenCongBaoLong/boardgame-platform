import type { GameEvent } from './game';

export type NinjaPhase =
  | 'WaitingForPlayers'
  | 'DraftStep1'
  | 'DraftStep2'
  | 'NightPhase'
  | 'ShinobiDecision'
  | 'RoundReveal'
  | 'GameOver';

export type NinjaNightStep = 'Spy' | 'Mystic' | 'Trickster' | 'BlindAssassin' | 'Shinobi';

export type NinjaHouse = 'Lotus' | 'Crane' | 'Ronin';

export type NinjaCardType =
  | 'Spy'
  | 'Mystic'
  | 'TricksterSwap'
  | 'TricksterReveal'
  | 'BlindAssassin'
  | 'Shinobi'
  | 'MirrorMonk'
  | 'Martyr'
  | 'Mastermind';

export interface HouseCard {
  house: NinjaHouse;
  rank: number;
}

export interface NinjaCard {
  id: string;
  type: NinjaCardType;
  priority?: number;
}

export interface NinjaIntelEntry {
  targetPlayerId: string;
  house: NinjaHouse;
  rank: number;
  seenCardTitle: string | null;
}

export interface NinjaPlayerPublicView {
  playerId: string;
  displayName: string;
  isHost: boolean;
  isBot: boolean;
  isConnected: boolean;
  isAlive: boolean;
  honorPoints: number;
  revealedHouse: HouseCard | null;
  myIntelOnPlayer: NinjaIntelEntry | null;
  handCount: number;
  hasSubmittedDraft: boolean;
  isActiveNightActor: boolean;
}

export interface ShinobiDecisionView {
  actorPlayerId: string;
  targetPlayerId: string;
  targetHouse: HouseCard | null;
}

export interface NinjaPlayerViewState {
  roomCode: string;
  stateVersion: number;
  roundNumber: number;
  phase: NinjaPhase;
  currentNightStep: NinjaNightStep;
  activeNightPlayerId: string | null;
  viewerPlayerId: string;
  myHouseCard: HouseCard | null;
  players: NinjaPlayerPublicView[];
  myDraftPack: NinjaCard[];
  myHand: NinjaCard[];
  hasViewerSubmittedDraft: boolean;
  shinobiDecision: ShinobiDecisionView | null;
  lastRoundSummary: string | null;
  winnerPlayerIds: string[];
  eventLog: GameEvent[];
}

export const NINJA_HOUSE_META: Record<NinjaHouse, { label: string; icon: string; tone: string }> = {
  Lotus: { label: 'Gia tộc Sen', icon: '🌸', tone: 'lotus' },
  Crane: { label: 'Gia tộc Hạc', icon: '🦢', tone: 'crane' },
  Ronin: { label: 'Ronin', icon: '⚔️', tone: 'ronin' },
};

export interface NinjaCardMeta {
  title: string;
  phaseLabel: string;
  nightStep: NinjaNightStep | null;
  icon: string;
  desc: string;
  tone: 'info' | 'trick' | 'kill' | 'passive';
  needsTwoTargets?: boolean;
}

export const NINJA_CARD_META: Record<NinjaCardType, NinjaCardMeta> = {
  Spy: {
    title: 'Spy',
    phaseLabel: 'Pha 1',
    nightStep: 'Spy',
    icon: '🕵️',
    desc: 'Xem bí mật thẻ Gia tộc của 1 người chơi',
    tone: 'info',
  },
  Mystic: {
    title: 'Mystic',
    phaseLabel: 'Pha 2',
    nightStep: 'Mystic',
    icon: '🔮',
    desc: 'Xem bí mật Gia tộc & 1 lá Ninja của 1 người',
    tone: 'info',
  },
  TricksterSwap: {
    title: 'Shapeshifter',
    phaseLabel: 'Pha 3',
    nightStep: 'Trickster',
    icon: '🎭',
    desc: 'Tráo bí mật thẻ Gia tộc giữa 2 người chơi',
    tone: 'trick',
    needsTwoTargets: true,
  },
  TricksterReveal: {
    title: 'Troublemaker',
    phaseLabel: 'Pha 3',
    nightStep: 'Trickster',
    icon: '📢',
    desc: 'Ép 1 người lật công khai Gia tộc cho cả bàn thấy',
    tone: 'trick',
  },
  BlindAssassin: {
    title: 'Blind Assassin',
    phaseLabel: 'Pha 4',
    nightStep: 'BlindAssassin',
    icon: '🗡️',
    desc: 'Ám sát mù 1 người chơi (không được soi trước)',
    tone: 'kill',
  },
  Shinobi: {
    title: 'Shinobi',
    phaseLabel: 'Pha 5',
    nightStep: 'Shinobi',
    icon: '🥷',
    desc: 'Soi Gia tộc 1 người rồi quyết định Giết hoặc Tha',
    tone: 'kill',
  },
  MirrorMonk: {
    title: 'Mirror Monk',
    phaseLabel: 'Phản đòn',
    nightStep: null,
    icon: '🛡️',
    desc: 'Tự động phản đòn khi bị ám sát — sát thủ chết ngược!',
    tone: 'passive',
  },
  Martyr: {
    title: 'Martyr',
    phaseLabel: 'Tử vì đạo',
    nightStep: null,
    icon: '🩸',
    desc: 'Nếu bị ám sát, nhận ngay 1 Token Danh dự (2–4đ)',
    tone: 'passive',
  },
  Mastermind: {
    title: 'Mastermind',
    phaseLabel: 'Cuối vòng',
    nightStep: null,
    icon: '🧠',
    desc: 'Còn sống cuối vòng → giúp phe bạn thắng vòng ngay!',
    tone: 'passive',
  },
};

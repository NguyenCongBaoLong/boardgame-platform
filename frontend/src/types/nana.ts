import type { GameEvent } from './game';

export type NanaPhase = 'WaitingForPlayers' | 'Playing' | 'MismatchPause' | 'GameOver';

export interface NanaCard {
  id: string;
  number: number;
}

export interface NanaCenterSlotView {
  slotIndex: number;
  hasCard: boolean;
  revealedCard: NanaCard | null;
}

export interface NanaRevealedCard {
  card: NanaCard;
  sourceType: 'Center' | 'Player';
  centerSlotIndex: number | null;
  sourcePlayerId: string | null;
  wasHighest: boolean | null;
}

export interface NanaPlayerPublicView {
  playerId: string;
  displayName: string;
  isHost: boolean;
  isBot: boolean;
  isConnected: boolean;
  handCount: number;
  unrevealedHandCount: number;
  collectedTrios: number[];
  isCurrentTurn: boolean;
}

export interface NanaPlayerViewState {
  roomCode: string;
  stateVersion: number;
  phase: NanaPhase;
  viewerPlayerId: string;
  players: NanaPlayerPublicView[];
  myHand: NanaCard[];
  myRevealedCardIds: string[];
  centerSlots: NanaCenterSlotView[];
  revealedThisTurn: NanaRevealedCard[];
  currentTurnPlayerId: string | null;
  winnerPlayerId: string | null;
  winReason: string | null;
  eventLog: GameEvent[];
}

export const NANA_NUMBER_META: Record<number, { icon: string; bg: string; linkHint: string }> = {
  1: { icon: '🐥', bg: '#fef08a', linkHint: '+6 hoặc +8' },
  2: { icon: '🐸', bg: '#bbf7d0', linkHint: '+5 hoặc +9' },
  3: { icon: '🦊', bg: '#fed7aa', linkHint: '+4 hoặc +10' },
  4: { icon: '🐙', bg: '#fbcfe8', linkHint: '+3 hoặc +11' },
  5: { icon: '🐳', bg: '#bae6fd', linkHint: '+2 hoặc +12' },
  6: { icon: '🦋', bg: '#ddd6fe', linkHint: '+1' },
  7: { icon: '🍀', bg: '#facc15', linkHint: 'THẮNG NGAY!' },
  8: { icon: '🐼', bg: '#e5e7eb', linkHint: '-1' },
  9: { icon: '🦉', bg: '#fde68a', linkHint: '-2' },
  10: { icon: '🦄', bg: '#f5d0fe', linkHint: '-3' },
  11: { icon: '🐉', bg: '#fecaca', linkHint: '-4' },
  12: { icon: '🦁', bg: '#fdba74', linkHint: '-5' },
};

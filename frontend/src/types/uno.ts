import type { GameEvent } from './game';

export type UnoPhase = 'WaitingForPlayers' | 'Playing' | 'GameOver';

export type UnoColor = 'Red' | 'Yellow' | 'Green' | 'Blue' | 'Wild';

export type UnoCardValue =
  | 'Zero'
  | 'One'
  | 'Two'
  | 'Three'
  | 'Four'
  | 'Five'
  | 'Six'
  | 'Seven'
  | 'Eight'
  | 'Nine'
  | 'Skip'
  | 'Reverse'
  | 'DrawTwo'
  | 'Wild'
  | 'WildDrawFour'
  | 'WildDrawSix'
  | 'WildDrawTen';

export interface UnoCard {
  id: string;
  color: UnoColor;
  value: UnoCardValue;
}

export interface UnoPlayerPublicView {
  playerId: string;
  displayName: string;
  isHost: boolean;
  isBot: boolean;
  isConnected: boolean;
  handCount: number;
  hasCalledUno: boolean;
  canBeCaughtUno: boolean;
  isCurrentTurn: boolean;
}

export interface UnoPlayerViewState {
  roomCode: string;
  stateVersion: number;
  phase: UnoPhase;
  viewerPlayerId: string;
  players: UnoPlayerPublicView[];
  myHand: UnoCard[];
  playableCardIds: string[];
  drawPileCount: number;
  topDiscardCard: UnoCard | null;
  activeColor: UnoColor;
  direction: number;
  pendingDrawCount: number;
  hasDrawnThisTurn: boolean;
  currentTurnPlayerId: string | null;
  winnerPlayerId: string | null;
  eventLog: GameEvent[];
}

export const UNO_COLOR_META: Record<UnoColor, { label: string; hex: string }> = {
  Red: { label: 'Đỏ', hex: '#dc2626' },
  Yellow: { label: 'Vàng', hex: '#eab308' },
  Green: { label: 'Xanh lá', hex: '#16a34a' },
  Blue: { label: 'Xanh dương', hex: '#2563eb' },
  Wild: { label: 'Đổi màu', hex: '#18181b' },
};

export const UNO_VALUE_DISPLAY: Record<UnoCardValue, { symbol: string; title: string }> = {
  Zero: { symbol: '0', title: 'Số 0' },
  One: { symbol: '1', title: 'Số 1' },
  Two: { symbol: '2', title: 'Số 2' },
  Three: { symbol: '3', title: 'Số 3' },
  Four: { symbol: '4', title: 'Số 4' },
  Five: { symbol: '5', title: 'Số 5' },
  Six: { symbol: '6', title: 'Số 6' },
  Seven: { symbol: '7', title: 'Số 7' },
  Eight: { symbol: '8', title: 'Số 8' },
  Nine: { symbol: '9', title: 'Số 9' },
  Skip: { symbol: '⊘', title: 'Cấm lượt (Skip)' },
  Reverse: { symbol: '⇄', title: 'Đảo chiều (Reverse)' },
  DrawTwo: { symbol: '+2', title: 'Cộng 2 (+2)' },
  Wild: { symbol: '🎨', title: 'Đổi màu (Wild)' },
  WildDrawFour: { symbol: '+4', title: 'Đổi màu +4' },
  WildDrawSix: { symbol: '+6', title: 'No Mercy +6' },
  WildDrawTen: { symbol: '+10', title: 'No Mercy +10' },
};

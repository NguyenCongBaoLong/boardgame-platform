export type CardType =
  | 'ExplodingKitten'
  | 'Defuse'
  | 'Nope'
  | 'Skip'
  | 'Attack'
  | 'Shuffle'
  | 'SeeTheFuture'
  | 'Favor'
  | 'TacoCat'
  | 'BeardCat'
  | 'HairyPotatoCat'
  | 'Cattermelon'
  | 'RainbowRalphingCat';

export type GamePhase =
  | 'WaitingForPlayers'
  | 'TurnActionWindow'
  | 'ReactionWindowNope'
  | 'PendingChoiceTarget'
  | 'PendingChoiceDefuse'
  | 'PlayerEliminated'
  | 'GameOver';

export interface Card {
  id: string;
  type: CardType;
}

export interface PlayerPublicView {
  playerId: string;
  displayName: string;
  isHost: boolean;
  isAlive: boolean;
  isConnected: boolean;
  handCount: number;
  isCurrentTurn: boolean;
}

export interface PendingActionView {
  kind: string;
  actorPlayerId: string;
  targetPlayerId: string | null;
  playedCards: Card[];
  nopeCount: number;
  reactionDeadlineUtc: string | null;
  canViewerReactNope: boolean;
  hasViewerPassedNope: boolean;
  isWaitingForTargetSelection: boolean;
  isWaitingForFavorCard: boolean;
}

export interface GameEvent {
  seq: number;
  timestampUtc: string;
  type: string;
  message: string;
  actorPlayerId: string | null;
}

export interface PlayerViewState {
  roomCode: string;
  stateVersion: number;
  phase: GamePhase;
  viewerPlayerId: string;
  players: PlayerPublicView[];
  myHand: Card[];
  drawPileCount: number;
  topDiscardCard: Card | null;
  discardPileCount: number;
  currentTurnPlayerId: string | null;
  remainingDrawsForCurrentTurn: number;
  pendingAction: PendingActionView | null;
  defusingPlayerId: string | null;
  peekCards: Card[] | null;
  winnerPlayerId: string | null;
  eventLog: GameEvent[];
}

export interface RoomAuthSession {
  roomCode: string;
  playerId: string;
  reconnectToken: string;
  displayName: string;
}

export interface HubActionResult {
  ok: boolean;
  error?: string | null;
}

export type CardTheme =
  | 'bomb'
  | 'defuse'
  | 'nope'
  | 'skip'
  | 'attack'
  | 'shuffle'
  | 'future'
  | 'favor'
  | 'cat';

export interface CardMeta {
  title: string;
  cornerTag: string;
  shortDesc: string;
  cornerIcon: string;
  artIcon: string;
  theme: CardTheme;
  isCatCard?: boolean;
  isSinglePlayable?: boolean;
}

export const CARD_META: Record<CardType, CardMeta> = {
  ExplodingKitten: {
    title: 'MÈO NỔ',
    cornerTag: 'BÙM',
    shortDesc: 'Nổ ngay nếu không có Gỡ Bom!',
    cornerIcon: '💣',
    artIcon: '💥🐱',
    theme: 'bomb',
  },
  Defuse: {
    title: 'GỠ BOM',
    cornerTag: 'GỠ',
    shortDesc: 'Gỡ Mèo Nổ và nhét lại vào bộ bài',
    cornerIcon: '✂️',
    artIcon: '🛠️💣',
    theme: 'defuse',
  },
  Nope: {
    title: 'HUỶ KÈO!',
    cornerTag: 'HUỶ',
    shortDesc: 'Vô hiệu hóa hành động vừa đánh',
    cornerIcon: '🙅',
    artIcon: '🐱🚫',
    theme: 'nope',
  },
  Skip: {
    title: 'NÉ GẮT',
    cornerTag: 'NÉ',
    shortDesc: 'Bỏ qua 1 lượt rút bài',
    cornerIcon: '🏃',
    artIcon: '💨🐱',
    theme: 'skip',
    isSinglePlayable: true,
  },
  Attack: {
    title: 'TẤN CÔNG',
    cornerTag: 'ĐÁNH',
    shortDesc: 'Kết thúc lượt & ép người kế đi +2 lượt',
    cornerIcon: '⚔️',
    artIcon: '🥊😼',
    theme: 'attack',
    isSinglePlayable: true,
  },
  Shuffle: {
    title: 'XÀO BÀI',
    cornerTag: 'XÀO',
    shortDesc: 'Xào ngẫu nhiên bộ bài rút',
    cornerIcon: '🔀',
    artIcon: '🃏🌀',
    theme: 'shuffle',
    isSinglePlayable: true,
  },
  SeeTheFuture: {
    title: 'SOI BÀI',
    cornerTag: 'SOI',
    shortDesc: 'Xem bí mật 3 lá trên cùng bộ bài',
    cornerIcon: '🔮',
    artIcon: '🧙‍♂️🐱',
    theme: 'future',
    isSinglePlayable: true,
  },
  Favor: {
    title: 'XIN VÍA',
    cornerTag: 'XIN',
    shortDesc: 'Ép 1 người chơi tự chọn 1 lá đưa bạn',
    cornerIcon: '🙏',
    artIcon: '🥺🐱',
    theme: 'favor',
    isSinglePlayable: true,
  },
  TacoCat: {
    title: 'MÈO TACO',
    cornerTag: 'TACO',
    shortDesc: 'Đánh 2 lá giống nhau để cướp bài',
    cornerIcon: '🐾',
    artIcon: '🌮🐱',
    theme: 'cat',
    isCatCard: true,
  },
  BeardCat: {
    title: 'MÈO RÂU',
    cornerTag: 'RÂU',
    shortDesc: 'Đánh 2 lá giống nhau để cướp bài',
    cornerIcon: '🐾',
    artIcon: '🧔🐱',
    theme: 'cat',
    isCatCard: true,
  },
  HairyPotatoCat: {
    title: 'MÈO KHOAI',
    cornerTag: 'KHOAI',
    shortDesc: 'Đánh 2 lá giống nhau để cướp bài',
    cornerIcon: '🐾',
    artIcon: '🥔🐱',
    theme: 'cat',
    isCatCard: true,
  },
  Cattermelon: {
    title: 'MÈO DƯA',
    cornerTag: 'DƯA',
    shortDesc: 'Đánh 2 lá giống nhau để cướp bài',
    cornerIcon: '🐾',
    artIcon: '🍉🐱',
    theme: 'cat',
    isCatCard: true,
  },
  RainbowRalphingCat: {
    title: 'MÈO CẦU VỒNG',
    cornerTag: 'VỒNG',
    shortDesc: 'Đánh 2 lá giống nhau để cướp bài',
    cornerIcon: '🐾',
    artIcon: '🌈🐱',
    theme: 'cat',
    isCatCard: true,
  },
};

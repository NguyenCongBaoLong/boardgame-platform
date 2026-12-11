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
  | 'RainbowRalphingCat'
  // Imploding Kittens expansion
  | 'ImplodingKitten'
  | 'Reverse'
  | 'DrawFromTheBottom'
  | 'FeralCat'
  // Streaking Kittens expansion
  | 'StreakingKitten'
  | 'SuperSkip'
  | 'SwapTopAndBottom'
  | 'SeeTheFuture5x';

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
  isBot: boolean;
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
  isWaitingForThreeOfAKindChoice: boolean;
  isWaitingForDiscardPick: boolean;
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
  isTopCardFaceUpImplodingKitten?: boolean;
  topDiscardCard: Card | null;
  discardPileCount: number;
  selectableDiscardCards: Card[] | null;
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
  | 'cat-taco'
  | 'cat-beard'
  | 'cat-potato'
  | 'cat-melon'
  | 'cat-rainbow';

export interface CardMeta {
  title: string;
  subtitle: string;
  cornerTag: string;
  shortDesc: string;
  cornerIcon: string;
  theme: CardTheme;
  isCatCard?: boolean;
  isSinglePlayable?: boolean;
}

export const CARD_META: Record<CardType, CardMeta> = {
  ExplodingKitten: {
    title: 'EXPLODING KITTEN',
    subtitle: 'BÙM! MÈO NỔ',
    cornerTag: 'BÙM',
    shortDesc: 'GỠ BOM NGAY HOẶC BỊ LOẠI',
    cornerIcon: '💣',
    theme: 'bomb',
  },
  Defuse: {
    title: 'DEFUSE',
    subtitle: 'GỠ BOM',
    cornerTag: 'GỠ',
    shortDesc: 'GỠ MÈO NỔ & NHÉT LẠI BỘ BÀI',
    cornerIcon: '✂️',
    theme: 'defuse',
  },
  Nope: {
    title: 'NOPE',
    subtitle: 'HUỶ KÈO!',
    cornerTag: 'NOPE',
    shortDesc: 'VÔ HIỆU HÓA HÀNH ĐỘNG VỪA ĐÁNH',
    cornerIcon: '🚫',
    theme: 'nope',
  },
  Skip: {
    title: 'SKIP',
    subtitle: 'NÉ LƯỢT',
    cornerTag: 'SKIP',
    shortDesc: 'KẾT THÚC LƯỢT KHÔNG CẦN RÚT BÀI',
    cornerIcon: '⏭️',
    theme: 'skip',
    isSinglePlayable: true,
  },
  Attack: {
    title: 'ATTACK (2X)',
    subtitle: 'TẤN CÔNG',
    cornerTag: 'ATK',
    shortDesc: 'BỎ RÚT & ÉP NGƯỜI KẾ ĐI 2 LƯỢT',
    cornerIcon: '⚔️',
    theme: 'attack',
    isSinglePlayable: true,
  },
  Shuffle: {
    title: 'SHUFFLE',
    subtitle: 'XÀO BÀI',
    cornerTag: 'XÀO',
    shortDesc: 'XÀO NGẪU NHIÊN BỘ BÀI RÚT',
    cornerIcon: '🔀',
    theme: 'shuffle',
    isSinglePlayable: true,
  },
  SeeTheFuture: {
    title: 'SEE THE FUTURE (3X)',
    subtitle: 'SOI TƯƠNG LAI',
    cornerTag: 'SOI',
    shortDesc: 'XEM BÍ MẬT 3 LÁ TRÊN CÙNG',
    cornerIcon: '🧙',
    theme: 'future',
    isSinglePlayable: true,
  },
  Favor: {
    title: 'FAVOR',
    subtitle: 'XIN BÀI',
    cornerTag: 'XIN',
    shortDesc: 'ÉP 1 ĐỐI THỦ ĐƯA BẠN 1 LÁ BÀI',
    cornerIcon: '🙏',
    theme: 'favor',
    isSinglePlayable: true,
  },
  TacoCat: {
    title: 'TACOCAT',
    subtitle: 'MÈO TACO · ×2',
    cornerTag: 'TACO',
    shortDesc: 'ĐÁNH CẶP 2 LÁ ĐỂ CƯỚP BÀI',
    cornerIcon: '🌮',
    theme: 'cat-taco',
    isCatCard: true,
  },
  BeardCat: {
    title: 'BEARD CAT',
    subtitle: 'MÈO RÂU · ×2',
    cornerTag: 'RÂU',
    shortDesc: 'ĐÁNH CẶP 2 LÁ ĐỂ CƯỚP BÀI',
    cornerIcon: '🧔',
    theme: 'cat-beard',
    isCatCard: true,
  },
  HairyPotatoCat: {
    title: 'HAIRY POTATO CAT',
    subtitle: 'MÈO KHOAI · ×2',
    cornerTag: 'KHOAI',
    shortDesc: 'ĐÁNH CẶP 2 LÁ ĐỂ CƯỚP BÀI',
    cornerIcon: '🥔',
    theme: 'cat-potato',
    isCatCard: true,
  },
  Cattermelon: {
    title: 'CATTERMELON',
    subtitle: 'MÈO DƯA · ×2',
    cornerTag: 'DƯA',
    shortDesc: 'ĐÁNH CẶP 2 LÁ ĐỂ CƯỚP BÀI',
    cornerIcon: '🍉',
    theme: 'cat-melon',
    isCatCard: true,
  },
  RainbowRalphingCat: {
    title: 'RAINBOW CAT',
    subtitle: 'MÈO CẦU VỒNG · ×2',
    cornerTag: 'VỒNG',
    shortDesc: 'ĐÁNH CẶP 2 LÁ ĐỂ CƯỚP BÀI',
    cornerIcon: '🌈',
    theme: 'cat-rainbow',
    isCatCard: true,
  },
  // Imploding Kittens expansion
  ImplodingKitten: {
    title: 'IMPLODING KITTEN',
    subtitle: 'MÈO NỔ NGƯỢC',
    cornerTag: 'NỔ!',
    shortDesc: 'LẦN 1 ÚP LẬT NGỬA · LẦN 2 NỔ KHÔNG GỠ ĐƯỢC',
    cornerIcon: '☢️',
    theme: 'bomb',
  },
  Reverse: {
    title: 'REVERSE',
    subtitle: 'ĐẢO CHIỀU',
    cornerTag: 'ĐẢO',
    shortDesc: 'ĐẢO CHIỀU VÒNG CHƠI & KẾT THÚC 1 LƯỢT',
    cornerIcon: '🔄',
    theme: 'skip',
    isSinglePlayable: true,
  },
  DrawFromTheBottom: {
    title: 'DRAW BOTTOM',
    subtitle: 'RÚT ĐÁY BỘ BÀI',
    cornerTag: 'ĐÁY',
    shortDesc: 'RÚT LÁ DƯỚI CÙNG CỦA BỘ BÀI & HẾT LƯỢT',
    cornerIcon: '⬇️',
    theme: 'shuffle',
    isSinglePlayable: true,
  },
  FeralCat: {
    title: 'FERAL CAT',
    subtitle: 'MÈO HOANG · WILD',
    cornerTag: 'WILD',
    shortDesc: 'THAY THẾ BẤT KỲ LÁ MÈO NÀO TRONG COMBO',
    cornerIcon: '🐾',
    theme: 'cat-rainbow',
    isCatCard: true,
  },
  // Streaking Kittens expansion
  StreakingKitten: {
    title: 'STREAKING KITTEN',
    subtitle: 'MÈO CHẠY TRẦN',
    cornerTag: 'GIỮ',
    shortDesc: 'BỊ ĐỘNG: GIỮ 1 MÈO NỔ TRÊN TAY KHÔNG BỊ NỔ',
    cornerIcon: '🛡️',
    theme: 'defuse',
  },
  SuperSkip: {
    title: 'SUPER SKIP',
    subtitle: 'SIÊU NÉ LƯỢT',
    cornerTag: 'S-SKIP',
    shortDesc: 'BỎ QUA TOÀN BỘ LƯỢT RÚT (KỂ CẢ BỊ ATTACK)',
    cornerIcon: '⚡',
    theme: 'skip',
    isSinglePlayable: true,
  },
  SwapTopAndBottom: {
    title: 'SWAP TOP & BOTTOM',
    subtitle: 'ĐỔI ĐẦU & ĐÁY',
    cornerTag: 'ĐỔI',
    shortDesc: 'HOÁN ĐỔI LÁ TRÊN CÙNG & LÁ DƯỚI CÙNG',
    cornerIcon: '↕️',
    theme: 'shuffle',
    isSinglePlayable: true,
  },
  SeeTheFuture5x: {
    title: 'SEE THE FUTURE (5X)',
    subtitle: 'SOI TƯƠNG LAI ×5',
    cornerTag: 'SOI 5',
    shortDesc: 'XEM BÍ MẬT 5 LÁ TRÊN CÙNG BỘ BÀI',
    cornerIcon: '🔮',
    theme: 'future',
    isSinglePlayable: true,
  },
};

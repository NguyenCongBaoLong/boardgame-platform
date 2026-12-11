export type SideEffectsPhase = 'WaitingForPlayers' | 'PlayerTurn' | 'DiscardExcess' | 'GameOver';

export type DisorderKind =
  | 'Psychosis'
  | 'Anorexia'
  | 'SuicidalThoughts'
  | 'Tremors'
  | 'Impotence'
  | 'Gambling'
  | 'Anxiety'
  | 'Depression'
  | 'Insomnia'
  | 'Paranoia'
  | 'Obsession';

export type SideEffectsCardKind =
  | 'Disorder'
  | 'Drug'
  | 'Therapy'
  | 'Episode'
  | 'Misdiagnosis'
  | 'HighTolerance'
  | 'SecondOpinion'
  | 'Overdose';

export interface SideEffectsTradeOfferDto {
  id: string;
  fromPlayerId: string;
  fromPlayerName: string;
  toPlayerId: string;
  toPlayerName: string;
  offeredCard: SideEffectsCard;
}

export interface SideEffectsCard {
  id: string;
  kind: SideEffectsCardKind;
  name: string;
  disorderType: DisorderKind | null;
  treatsDisorders: DisorderKind[];
  treatsAnyDisorder: boolean;
  sideEffects: DisorderKind[];
}

export interface PsycheSlotDto {
  disorderCardId: string;
  disorder: DisorderKind;
  isTreated: boolean;
  attachedDrug: SideEffectsCard | null;
}

export interface SideEffectsPlayerPublicDto {
  id: string;
  displayName: string;
  seatIndex: number;
  isHost: boolean;
  isBot: boolean;
  isConnected: boolean;
  isCurrentTurn: boolean;
  handCount: number;
  untreatedCount: number;
  psyche: PsycheSlotDto[];
  exposedSideEffects: DisorderKind[];
}

export interface SideEffectsPlayerViewState {
  roomCode: string;
  phase: SideEffectsPhase;
  viewerPlayerId: string;
  currentPlayerId: string | null;
  isMyTurn: boolean;
  turnNumber: number;
  playsRemaining: number;
  excessCardsToDiscard: number;
  drawPileCount: number;
  discardPileCount: number;
  myHand: SideEffectsCard[];
  players: SideEffectsPlayerPublicDto[];
  incomingTrades: SideEffectsTradeOfferDto[];
  outgoingTrades: SideEffectsTradeOfferDto[];
  winnerPlayerId: string | null;
  winSummary: string | null;
  actionLog: string[];
}

export const DISORDER_META: Record<
  DisorderKind,
  { name: string; icon: string; colorClass: string; episodeEffect: string }
> = {
  Psychosis: {
    name: 'Sự điên loạn',
    icon: '🌀',
    colorClass: 'dis-psychosis',
    episodeEffect: 'Gỡ 1 lá thuốc đang gắn',
  },
  Anorexia: {
    name: 'Chứng biếng ăn',
    icon: '🍽️',
    colorClass: 'dis-anorexia',
    episodeEffect: 'Không có thuốc! (Chỉ trị bằng Liệu pháp) · Bỏ 1 lá',
  },
  SuicidalThoughts: {
    name: 'Suy nghĩ tự tử',
    icon: '🖤',
    colorClass: 'dis-suicidal',
    episodeEffect: 'Bỏ ngẫu nhiên 2 lá trên tay',
  },
  Tremors: {
    name: 'Rung giật',
    icon: '🫨',
    colorClass: 'dis-tremors',
    episodeEffect: 'Làm rơi (bỏ) 1 lá trên tay',
  },
  Impotence: {
    name: 'Yếu sinh lý',
    icon: '🥀',
    colorClass: 'dis-impotence',
    episodeEffect: 'Bị trộm 1 lá bài trên tay',
  },
  Gambling: {
    name: 'Nghiện cờ bạc',
    icon: '🎰',
    colorClass: 'dis-gambling',
    episodeEffect: 'Bị trộm 1 lá & rút lại 1 lá',
  },
  Anxiety: {
    name: 'Lo âu',
    icon: '😰',
    colorClass: 'dis-anxiety',
    episodeEffect: 'Bỏ 1 lá trên tay',
  },
  Depression: {
    name: 'Trầm cảm',
    icon: '🌧️',
    colorClass: 'dis-depression',
    episodeEffect: 'Bỏ 1 lá trên tay',
  },
  Insomnia: {
    name: 'Mất ngủ',
    icon: '🌙',
    colorClass: 'dis-anxiety',
    episodeEffect: 'Bỏ 1 lá & người đánh rút thêm 1 lá',
  },
  Paranoia: {
    name: 'Hoang tưởng',
    icon: '👁️',
    colorClass: 'dis-psychosis',
    episodeEffect: 'Gỡ 1 lá thuốc đang gắn (hoặc bỏ 1 lá)',
  },
  Obsession: {
    name: 'Ám ảnh',
    icon: '🧩',
    colorClass: 'dis-gambling',
    episodeEffect: 'Bị trộm 1 lá bài trên tay',
  },
};

export const ACTION_DESC: Record<SideEffectsCardKind, string> = {
  Disorder: 'Gán lên đối thủ đang có thuốc gây tác dụng phụ trùng rối loạn này!',
  Drug: 'Uống để trị đúng rối loạn tương ứng — nhưng để lộ Tác dụng phụ cho đối thủ tấn công!',
  Therapy: 'Chữa dứt điểm & xoá sạch 1 rối loạn bất kỳ (duy nhất trị được Chứng biếng ăn!).',
  Episode: 'Chọn kích hoạt hiệu ứng phạt của 1 Rối loạn chưa trị trên bảng tâm lý của đối thủ!',
  Misdiagnosis: 'Hoán đổi 1 rối loạn chưa trị của bạn với 1 rối loạn chưa trị của đối thủ!',
  HighTolerance: 'Gỡ bỏ 1 lá Thuốc đang gắn trên đối thủ do bị nhờn thuốc!',
  SecondOpinion: '[Booster Shot] Rút ngay 3 lá bài mới từ bộ bài rút!',
  Overdose: '[Booster Shot] Gỡ 1 lá Thuốc đang gắn trên đối thủ & ép họ bỏ thêm 1 lá trên tay!',
};

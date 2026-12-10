export type SideEffectsPhase = 'WaitingForPlayers' | 'PlayerTurn' | 'DiscardExcess' | 'GameOver';

export type DisorderKind =
  | 'Anxiety'
  | 'Depression'
  | 'Insomnia'
  | 'Paranoia'
  | 'Mania'
  | 'Hallucinations'
  | 'Addiction'
  | 'Amnesia';

export type SideEffectsCardKind =
  | 'Disorder'
  | 'Drug'
  | 'Therapy'
  | 'Overdose'
  | 'Relapse'
  | 'GroupTherapy'
  | 'SwitchMeds'
  | 'Rehab'
  | 'Misdiagnosis';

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
  { name: string; icon: string; colorClass: string }
> = {
  Anxiety: { name: 'Lo Âu', icon: '😰', colorClass: 'dis-anxiety' },
  Depression: { name: 'Trầm Cảm', icon: '🌧️', colorClass: 'dis-depression' },
  Insomnia: { name: 'Mất Ngủ', icon: '🌙', colorClass: 'dis-insomnia' },
  Paranoia: { name: 'Hoang Tưởng', icon: '👁️', colorClass: 'dis-paranoia' },
  Mania: { name: 'Hưng Cảm', icon: '⚡', colorClass: 'dis-mania' },
  Hallucinations: { name: 'Ảo Giác', icon: '🍄', colorClass: 'dis-hallucinations' },
  Addiction: { name: 'Nghiện Ngập', icon: '🎰', colorClass: 'dis-addiction' },
  Amnesia: { name: 'Mất Trí Nhớ', icon: '🌫️', colorClass: 'dis-amnesia' },
};

export const ACTION_DESC: Record<SideEffectsCardKind, string> = {
  Disorder: 'Gán lên đối thủ đang có thuốc gây tác dụng phụ trùng hội chứng này!',
  Drug: 'Uống để trị 1 hội chứng của bạn — nhưng sẽ để lộ Tác dụng phụ cho đối thủ tấn công!',
  Therapy: 'Chữa dứt điểm & xoá sạch 1 hội chứng của bạn (không có tác dụng phụ!).',
  Overdose: 'Gỡ bỏ 1 lá Thuốc đang gắn trên đối thủ (khiến bệnh tái phát!).',
  Relapse: 'Gỡ 1 lá Thuốc của đối thủ VÀ ép họ bỏ ngẫu nhiên 1 lá trên tay!',
  GroupTherapy: 'Rút thêm ngay 2 lá bài từ chồng rút.',
  SwitchMeds: 'Lấy trộm ngẫu nhiên 1 lá bài từ tay 1 đối thủ.',
  Rehab: 'Xoá hoàn toàn 1 hội chứng ĐÃ uống thuốc của bạn cùng tác dụng phụ của nó!',
  Misdiagnosis: 'Hoán đổi 1 hội chứng chưa trị của bạn với 1 hội chứng chưa trị của đối thủ!',
};

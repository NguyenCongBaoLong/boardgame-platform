export type SplendorPhase =
  | 'WaitingForPlayers'
  | 'PlayerTurn'
  | 'DiscardExcessTokens'
  | 'ChooseNoble'
  | 'GameOver';

export type SplendorGem = 'White' | 'Blue' | 'Green' | 'Red' | 'Black' | 'Gold';

export const BASIC_GEMS: SplendorGem[] = ['White', 'Blue', 'Green', 'Red', 'Black'];
export const ALL_GEMS: SplendorGem[] = ['White', 'Blue', 'Green', 'Red', 'Black', 'Gold'];

export const GEM_META: Record<
  SplendorGem,
  { label: string; short: string; emoji: string; colorClass: string }
> = {
  White: { label: 'Kim cương', short: 'Trắng', emoji: '💎', colorClass: 'gem-white' },
  Blue: { label: 'Sapphire', short: 'Xanh', emoji: '🔷', colorClass: 'gem-blue' },
  Green: { label: 'Ngọc lục bảo', short: 'Lục', emoji: '💚', colorClass: 'gem-green' },
  Red: { label: 'Hồng ngọc', short: 'Đỏ', emoji: '♦️', colorClass: 'gem-red' },
  Black: { label: 'Mã não', short: 'Đen', emoji: '🖤', colorClass: 'gem-black' },
  Gold: { label: 'Vàng (Joker)', short: 'Vàng', emoji: '🪙', colorClass: 'gem-gold' },
};

export interface SplendorCard {
  id: string;
  tier: number;
  bonusGem: SplendorGem;
  points: number;
  costWhite: number;
  costBlue: number;
  costGreen: number;
  costRed: number;
  costBlack: number;
}

export interface SplendorNoble {
  id: string;
  name: string;
  points: number;
  reqWhite: number;
  reqBlue: number;
  reqGreen: number;
  reqRed: number;
  reqBlack: number;
}

export interface SplendorCity {
  id: string;
  name: string;
  reqPoints: number;
  reqWhite: number;
  reqBlue: number;
  reqGreen: number;
  reqRed: number;
  reqBlack: number;
}

export interface SplendorReservedViewDto {
  cardId: string;
  tier: number;
  isBlindHidden: boolean;
  card: SplendorCard | null;
  canAfford: boolean;
}

export interface SplendorMarketCardDto {
  card: SplendorCard | null;
  canAfford: boolean;
}

export interface SplendorPlayerPublicDto {
  id: string;
  displayName: string;
  seatIndex: number;
  isHost: boolean;
  isBot: boolean;
  isConnected: boolean;
  isCurrentTurn: boolean;
  prestigePoints: number;
  purchasedCount: number;
  totalTokens: number;
  tokens: Record<SplendorGem, number>;
  bonuses: Record<SplendorGem, number>;
  reservedCards: SplendorReservedViewDto[];
  nobles: SplendorNoble[];
  claimedCity: SplendorCity | null;
}

export interface SplendorPlayerViewState {
  roomCode: string;
  phase: SplendorPhase;
  viewerPlayerId: string;
  currentPlayerId: string | null;
  isMyTurn: boolean;
  turnNumber: number;
  isFinalRound: boolean;
  excessTokensToDiscard: number;
  bank: Record<SplendorGem, number>;
  deckTier1Count: number;
  deckTier2Count: number;
  deckTier3Count: number;
  marketTier1: SplendorMarketCardDto[];
  marketTier2: SplendorMarketCardDto[];
  marketTier3: SplendorMarketCardDto[];
  citiesEnabled: boolean;
  availableCities: SplendorCity[];
  availableNobles: SplendorNoble[];
  pendingChoiceNobles: SplendorNoble[];
  players: SplendorPlayerPublicDto[];
  winnerPlayerId: string | null;
  winSummary: string | null;
  actionLog: string[];
}

export function getCardCosts(card: SplendorCard): Array<{ gem: SplendorGem; count: number }> {
  const entries: Array<{ gem: SplendorGem; count: number }> = [
    { gem: 'White', count: card.costWhite },
    { gem: 'Blue', count: card.costBlue },
    { gem: 'Green', count: card.costGreen },
    { gem: 'Red', count: card.costRed },
    { gem: 'Black', count: card.costBlack },
  ];
  return entries.filter((e) => e.count > 0);
}

export function getNobleReqs(noble: SplendorNoble): Array<{ gem: SplendorGem; count: number }> {
  const entries: Array<{ gem: SplendorGem; count: number }> = [
    { gem: 'White', count: noble.reqWhite },
    { gem: 'Blue', count: noble.reqBlue },
    { gem: 'Green', count: noble.reqGreen },
    { gem: 'Red', count: noble.reqRed },
    { gem: 'Black', count: noble.reqBlack },
  ];
  return entries.filter((e) => e.count > 0);
}

export function getCityReqs(city: SplendorCity): Array<{ gem: SplendorGem; count: number }> {
  const entries: Array<{ gem: SplendorGem; count: number }> = [
    { gem: 'White', count: city.reqWhite },
    { gem: 'Blue', count: city.reqBlue },
    { gem: 'Green', count: city.reqGreen },
    { gem: 'Red', count: city.reqRed },
    { gem: 'Black', count: city.reqBlack },
  ];
  return entries.filter((e) => e.count > 0);
}

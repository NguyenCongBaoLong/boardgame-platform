export type SkullPhase =
  | 'WaitingForPlayers'
  | 'InitialPlacement'
  | 'PlacingOrBidding'
  | 'Bidding'
  | 'Revealing'
  | 'ChooseDiscToLose'
  | 'RoundResult'
  | 'GameOver';

export type SkullDiscType = 'Flower' | 'Skull';

export interface SkullStackSlotDto {
  isRevealed: boolean;
  type: SkullDiscType | null;
}

export interface SkullPlayerPublicDto {
  id: string;
  displayName: string;
  seatIndex: number;
  isHost: boolean;
  isBot: boolean;
  isConnected: boolean;
  isEliminated: boolean;
  isCurrentTurn: boolean;
  isHighestBidder: boolean;
  hasPassedBid: boolean;
  hasPlacedInitial: boolean;
  points: number;
  totalDiscCount: number;
  handCount: number;
  stack: SkullStackSlotDto[];
  unrevealedCount: number;
}

export interface SkullPlayerViewState {
  roomCode: string;
  phase: SkullPhase;
  viewerPlayerId: string;
  roundNumber: number;
  currentPlayerId: string | null;
  isMyTurn: boolean;
  currentBid: number;
  highestBidderId: string | null;
  totalDiscsOnTable: number;
  revealedFlowersCount: number;
  myFlowersInHand: number;
  myHasSkullInHand: boolean;
  myHasPlacedInitial: boolean;
  mustRevealOwnStackFirst: boolean;
  myTotalFlowers: number;
  myHasTotalSkull: boolean;
  lastRoundSummary: string | null;
  lastChallengeSucceeded: boolean | null;
  players: SkullPlayerPublicDto[];
  winnerPlayerId: string | null;
  winSummary: string | null;
  actionLog: string[];
}

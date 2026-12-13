export type CatanPhase =
  | 'WaitingForPlayers'
  | 'SetupSettlement'
  | 'SetupRoad'
  | 'RollDice'
  | 'MoveRobber'
  | 'MainTurn'
  | 'GameOver';

export type CatanResource = 'Wood' | 'Brick' | 'Sheep' | 'Wheat' | 'Ore' | 'Desert';
export type CatanDevCardKind = 'Knight' | 'VictoryPoint' | 'YearOfPlenty' | 'Monopoly';

export const CATAN_TRADE_RES: CatanResource[] = ['Wood', 'Brick', 'Sheep', 'Wheat', 'Ore'];

export const CATAN_RES_META: Record<CatanResource, { label: string; emoji: string; fill: string }> = {
  Wood: { label: 'Gỗ', emoji: '🪵', fill: '#15803d' },
  Brick: { label: 'Gạch', emoji: '🧱', fill: '#c2410c' },
  Sheep: { label: 'Cừu', emoji: '🐑', fill: '#65a30d' },
  Wheat: { label: 'Lúa', emoji: '🌾', fill: '#eab308' },
  Ore: { label: 'Đá', emoji: '🪨', fill: '#64748b' },
  Desert: { label: 'Sa mạc', emoji: '🏜️', fill: '#d6b47c' },
};

export interface CatanHex {
  id: number;
  q: number;
  r: number;
  x: number;
  y: number;
  resource: CatanResource;
  numberToken: number;
}

export interface CatanVertex {
  id: number;
  x: number;
  y: number;
  adjacentHexIds: number[];
  neighborVertexIds: number[];
  ownerPlayerId: string | null;
  isCity: boolean;
}

export interface CatanEdge {
  id: number;
  vertexA: number;
  vertexB: number;
  ownerPlayerId: string | null;
}

export interface CatanPlayerPublicDto {
  id: string;
  displayName: string;
  seatIndex: number;
  color: string;
  isHost: boolean;
  isBot: boolean;
  isConnected: boolean;
  isCurrentTurn: boolean;
  totalResources: number;
  devCardCount: number;
  knightsPlayed: number;
  publicVp: number;
  hasLongestRoad: boolean;
  hasLargestArmy: boolean;
}

export interface CatanTradeOffer {
  id: string;
  fromPlayerId: string;
  fromPlayerName: string;
  toPlayerId: string;
  toPlayerName: string;
  giveResource: CatanResource;
  giveAmount: number;
  wantResource: CatanResource;
  wantAmount: number;
}

export interface CatanPlayerViewState {
  roomCode: string;
  phase: CatanPhase;
  viewerPlayerId: string;
  currentPlayerId: string | null;
  isMyTurn: boolean;
  turnNumber: number;
  lastDie1: number;
  lastDie2: number;
  robberHexId: number;
  myResources: Record<CatanResource, number>;
  myDevCards: CatanDevCardKind[];
  myTotalVp: number;
  hexes: CatanHex[];
  vertices: CatanVertex[];
  edges: CatanEdge[];
  players: CatanPlayerPublicDto[];
  longestRoadPlayerId: string | null;
  largestArmyPlayerId: string | null;
  pendingTrades: CatanTradeOffer[];
  devCardPlayedThisTurn: boolean;
  winnerPlayerId: string | null;
  winSummary: string | null;
  actionLog: string[];
}

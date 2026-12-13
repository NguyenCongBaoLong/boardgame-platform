export type MrJackPhase = 'WaitingForPlayers' | 'PlayingTurn' | 'GameOver';
export type MrJackSide = 'Detective' | 'MrJack';

export interface MrJackCharacter {
  id: string;
  name: string;
  icon: string;
  maxSteps: number;
  abilityDesc: string;
  row: number;
  col: number;
  isClearedInnocent: boolean;
  usedThisRound: boolean;
}

export interface MrJackPlayerPublicDto {
  id: string;
  displayName: string;
  isHost: boolean;
  isBot: boolean;
  isConnected: boolean;
  side: MrJackSide;
}

export interface MrJackPlayerViewState {
  roomCode: string;
  phase: MrJackPhase;
  viewerPlayerId: string;
  mySide: MrJackSide | null;
  secretJackCharacterId: string | null;
  roundNumber: number;
  maxRounds: number;
  turnInRound: number;
  activeTurnSide: MrJackSide;
  isMyTurn: boolean;
  pendingLewisLampToggle: boolean;
  rows: number;
  cols: number;
  buildings: string[];
  lamps: string[];
  subways: string[];
  piers: string[];
  characters: MrJackCharacter[];
  availableCharIdsThisRound: string[];
  lastWitnessSawJack: boolean | null;
  players: MrJackPlayerPublicDto[];
  winningSide: MrJackSide | null;
  winReason: string | null;
  actionLog: string[];
}

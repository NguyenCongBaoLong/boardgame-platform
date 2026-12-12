export type SevenRoninPhase = 'WaitingForPlayers' | 'Deploying' | 'GameOver';
export type SevenRoninSide = 'Ronin' | 'Ninja';

export interface RoninWarrior {
  id: string;
  name: string;
  ability: string;
  power: number;
  hp: number;
  maxHp: number;
  isAlive: boolean;
}

export interface VillageAreaState {
  index: number;
  name: string;
  icon: string;
  effectDesc: string;
  villagers: number;
  lastRoninCount: number;
  lastNinjaCount: number;
  lastBattleNote: string | null;
}

export interface SevenRoninPlayerPublicDto {
  id: string;
  displayName: string;
  isHost: boolean;
  isBot: boolean;
  isConnected: boolean;
  side: SevenRoninSide;
  hasSubmittedDeployment: boolean;
}

export interface SevenRoninPlayerViewState {
  roomCode: string;
  phase: SevenRoninPhase;
  viewerPlayerId: string;
  mySide: SevenRoninSide | null;
  myHasSubmitted: boolean;
  roundNumber: number;
  maxRounds: number;
  ninjasRemaining: number;
  totalVillagersAlive: number;
  aliveRoninCount: number;
  warriors: RoninWarrior[];
  areas: VillageAreaState[];
  players: SevenRoninPlayerPublicDto[];
  winningSide: SevenRoninSide | null;
  winReason: string | null;
  actionLog: string[];
}

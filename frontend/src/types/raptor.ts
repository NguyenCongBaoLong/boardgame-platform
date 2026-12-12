export type RaptorPhase = 'WaitingForPlayers' | 'ChoosingCards' | 'ActionPhase' | 'GameOver';
export type RaptorSide = 'Raptors' | 'Scientists';
export type RaptorUnitKind = 'Mother' | 'Baby' | 'Scientist';

export interface RaptorUnit {
  id: string;
  kind: RaptorUnitKind;
  row: number;
  col: number;
  isSleeping: boolean;
}

export interface RaptorPlayerPublicDto {
  id: string;
  displayName: string;
  isHost: boolean;
  isBot: boolean;
  isConnected: boolean;
  side: RaptorSide;
  handCount: number;
  hasChosenCard: boolean;
}

export interface RaptorPlayerViewState {
  roomCode: string;
  phase: RaptorPhase;
  viewerPlayerId: string;
  mySide: RaptorSide | null;
  myHand: number[];
  myChosenCard: number | null;
  roundNumber: number;
  rows: number;
  cols: number;
  rocks: string[];
  fires: string[];
  units: RaptorUnit[];
  motherSleepTokens: number;
  babiesEscaped: number;
  babiesCaptured: number;
  scientistsReserve: number;
  lastRaptorCard: number | null;
  lastScientistCard: number | null;
  activeActionPlayerId: string | null;
  isMyActionTurn: boolean;
  remainingAp: number;
  players: RaptorPlayerPublicDto[];
  winningSide: RaptorSide | null;
  winReason: string | null;
  actionLog: string[];
}

export function getRaptorCardPower(side: RaptorSide, num: number): string {
  if (side === 'Raptors') {
    if (num <= 2) return 'Gọi Con về gần Mẹ';
    if (num <= 4) return 'Ẩn Nấp (dịch chuyển Mẹ)';
    if (num <= 6) return 'Gầm Rống (dập hết lửa)';
    if (num <= 8) return 'Hồi Phục (-2 thuốc mê & đánh thức con)';
    return 'Sức mạnh lớn (lấy nhiều AP)';
  }
  if (num <= 2) return 'Viện Binh (+2 Nhà Khoa Học)';
  if (num <= 4) return 'Khí Gây Mê (ngủ 1 con)';
  if (num <= 6) return 'Bắn Lửa (chặn Mẹ)';
  if (num <= 8) return 'Súng Gây Mê (+1 thuốc mê lên Mẹ)';
  return 'Sức mạnh lớn (lấy nhiều AP)';
}

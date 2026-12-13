import {
  HubConnection,
  HubConnectionBuilder,
  HubConnectionState,
  LogLevel,
} from '@microsoft/signalr';
import { getApiBaseUrl } from './healthApi';
import type { GameKind } from './roomApi';
import type { HubActionResult, RoomAuthSession } from '../types/game';

export interface PartyMemberViewDto {
  id: string;
  displayName: string;
  isHost: boolean;
  isBot: boolean;
  isConnected: boolean;
}

export interface PartyActiveGameDto {
  gameType: GameKind;
  gameRoomCode: string;
  gamePlayerId: string;
  gameReconnectToken: string;
  displayName: string;
}

export interface PartyRoomViewDto {
  roomCode: string;
  viewerMemberId: string;
  isHost: boolean;
  selectedGame: GameKind;
  enabledExpansions: string[];
  werewolfRoles: string[];
  members: PartyMemberViewDto[];
  activeGame: PartyActiveGameDto | null;
}

export interface GameExpansionOption {
  id: string;
  name: string;
  desc: string;
  comingSoon?: boolean;
}

export interface GameCatalogItem {
  id: GameKind;
  icon: string;
  name: string;
  tagline: string;
  minPlayers: number;
  maxPlayers: number;
  expansions: GameExpansionOption[];
}

export const GAME_CATALOG: GameCatalogItem[] = [
  {
    id: 'exploding-kittens',
    icon: '💣',
    name: 'Exploding Kittens',
    tagline: 'Mèo Nổ · Rút bài tránh bom',
    minPlayers: 2,
    maxPlayers: 5,
    expansions: [
      { id: 'ek-base', name: 'Bản gốc (Core)', desc: 'Đủ bài hành động, Nope, Combo 2/3/5 lá.' },
      { id: 'ek-imploding', name: 'Imploding Kittens', desc: 'Thêm Mèo Nổ Ngược (không gỡ được), Đảo chiều, Rút đáy & Mèo Hoang.' },
      { id: 'ek-streaking', name: 'Streaking Kittens', desc: 'Cầm Mèo Nổ trên tay không nổ, Siêu né, Đổi đầu/đáy & Soi 5 lá.' },
    ],
  },
  {
    id: 'bang',
    icon: '🤠',
    name: 'BANG!',
    tagline: 'Miền Tây ẩn vai · 16–23 nhân vật · Chọn 1/2',
    minPlayers: 4,
    maxPlayers: 7,
    expansions: [
      { id: 'bang-base', name: 'Bản chuẩn (16 nhân vật)', desc: 'Phát 2 chọn 1 nhân vật đầu ván · Sheriff, Phó, Cướp, Phản bội.' },
      { id: 'bang-dodge', name: 'Dodge City', desc: 'Thêm 7 nhân vật mới (Apache Kid, Bill Noface, Elena Fuente, Molly Stark, Pixie Pete, Tequila Joe, Sean Mallory) & 7 lá Dodge City.' },
    ],
  },
  {
    id: 'uno',
    icon: '🎨',
    name: 'UNO!',
    tagline: 'Kinh điển · Cộng dồn +2/+4 · No Mercy',
    minPlayers: 2,
    maxPlayers: 8,
    expansions: [
      { id: 'uno-base', name: 'Bản chuẩn + Cộng dồn +2/+4', desc: 'Hô UNO!, bắt lỗi khi quên hô, chồng +2 lên +2 và dùng +4 đè lên +2 hoặc +4.' },
      { id: 'uno-nomercy', name: 'UNO No Mercy', desc: 'Thêm +6, +10, chồng mọi lá cộng ≥ mức hiện tại, luật 0-7 đổi tay & loại khi ≥25 lá!' },
    ],
  },
  {
    id: 'ninja',
    icon: '🥷',
    name: 'Night of the Ninja',
    tagline: 'Ẩn vai & Draft chiến thuật',
    minPlayers: 4,
    maxPlayers: 11,
    expansions: [
      { id: 'ninja-base', name: 'Bản gốc (Gia tộc Sen & Sếu)', desc: 'Draft 2 bước & 5 pha đêm bí mật.' },
    ],
  },
  {
    id: 'nana',
    icon: '🍀',
    name: 'Nana (Trio)',
    tagline: 'Trí nhớ & Suy luận bộ 3',
    minPlayers: 3,
    maxPlayers: 6,
    expansions: [
      { id: 'nana-base', name: 'Bản chuẩn (Chế độ Gia vị)', desc: 'Gom 3 bộ Trio, bộ 3 số 7 hoặc 2 bộ nối thành 7.' },
    ],
  },
  {
    id: 'avalon',
    icon: '🏰',
    name: 'Avalon',
    tagline: 'Hiệp sĩ Bàn tròn · Ẩn vai',
    minPlayers: 5,
    maxPlayers: 10,
    expansions: [
      { id: 'avalon-base', name: 'Bản chuẩn (Merlin, Percival, Morgana, Mordred, Oberon)', desc: 'Bỏ phiếu lập đội ẩn danh & giai đoạn Ám sát.' },
      { id: 'avalon-lady', name: 'Quý Bà Hồ Nước (Lady of the Lake)', desc: 'Sau Nhiệm vụ 2, 3, 4: người giữ token soi phe bí mật 1 người chưa từng giữ token.' },
    ],
  },
  {
    id: 'splendor',
    icon: '💎',
    name: 'Splendor',
    tagline: 'Đá quý Phục Hưng · 90 thẻ',
    minPlayers: 2,
    maxPlayers: 4,
    expansions: [
      { id: 'splendor-base', name: 'Bản gốc (90 thẻ + 10 Quý tộc)', desc: 'Đua 15 điểm Uy tín với vòng cuối công bằng.' },
      { id: 'splendor-cities', name: 'Cities of Splendor (Thành phố)', desc: 'Thay Quý tộc bằng 3 Thành phố Phục Hưng (đòi điểm + bộ đá quý) để quyết định thắng thua!' },
    ],
  },
  {
    id: 'skull',
    icon: '💀',
    name: 'Skull',
    tagline: 'Lừa gạt & Đấu giá Hoa/Đầu Lâu',
    minPlayers: 3,
    maxPlayers: 6,
    expansions: [
      { id: 'skull-base', name: 'Bản chuẩn (3 Hoa + 1 Đầu Lâu)', desc: 'Thắng 2 lần thử thách hoặc sống sót cuối cùng.' },
    ],
  },
  {
    id: 'side-effects',
    icon: '💊',
    name: 'Side Effects',
    tagline: 'Thuốc & Tác dụng phụ · 95 lá',
    minPlayers: 2,
    maxPlayers: 8,
    expansions: [
      { id: 'se-base', name: 'Bản chuẩn 95 lá (Kickstarter)', desc: '8 Rối loạn, 7 Thuốc, Liệu pháp, Cơn bộc phát & Đổi bài 1-1.' },
      { id: 'se-booster', name: 'Booster Shot Expansion', desc: 'Thêm 36 lá: 3 Rối loạn mới (Mất ngủ, Hoang tưởng, Ám ảnh), Mũi tiêm vạn năng, Ý kiến thứ hai & Quá liều!' },
    ],
  },
  {
    id: 'catan',
    icon: '🏝️',
    name: 'Catan',
    tagline: 'Đảo 19 ô lục giác · Xây dựng & Đua 10 điểm',
    minPlayers: 3,
    maxPlayers: 4,
    expansions: [
      { id: 'catan-base', name: 'Bản chuẩn (3–4 người)', desc: '19 ô tài nguyên, Làng/Thành phố/Đường, Kẻ Cướp, Thẻ Phát Triển & Đổi 4:1.' },
    ],
  },
  {
    id: 'raptor',
    icon: '🦖',
    name: 'Raptor',
    tagline: 'Đối kháng 2 người · Khủng Long vs Khoa Học',
    minPlayers: 2,
    maxPlayers: 2,
    expansions: [
      { id: 'raptor-base', name: 'Bản chuẩn (2 người · Bàn 6×9)', desc: 'Đánh bài 1–9 bất đối xứng: số nhỏ dùng Kỹ năng, số lớn lấy Điểm Hành Động.' },
    ],
  },
  {
    id: 'seven-ronin',
    icon: '⚔️',
    name: '7 Ronin',
    tagline: 'Đối kháng 2 người · 7 Võ Sĩ vs 40 Ninja',
    minPlayers: 2,
    maxPlayers: 2,
    expansions: [
      { id: 'sr-base', name: 'Bản chuẩn (8 vòng · 6 khu vực làng)', desc: 'Úp bí mật phân bổ quân phòng thủ & tập kích qua 8 vòng.' },
    ],
  },
  {
    id: 'mr-jack',
    icon: '🕵️',
    name: 'Mr. Jack in New York',
    tagline: 'Đối kháng 2 người · Suy luận Thám Tử vs Jack',
    minPlayers: 2,
    maxPlayers: 2,
    expansions: [
      { id: 'mj-base', name: 'Bản New York (8 nhân vật · 8 vòng)', desc: 'Bản đồ Manhattan với Đèn đường, Tàu điện ngầm, Bến tàu & Nhân chứng.' },
    ],
  },
  // Temporarily hidden until Werewolf is further polished:
  // {
  //   id: 'werewolf',
  //   icon: '🐺',
  //   name: 'Ma Sói (Werewolf)',
  //   tagline: '14 vai trò tùy chỉnh · Tự động Quản Trò',
  //   minPlayers: 5,
  //   maxPlayers: 16,
  //   expansions: [
  //     { id: 'ww-custom', name: 'Tự do ghép 14 Vai trò', desc: 'Chủ phòng tự thêm/bớt từng vai ngay bên dưới trước khi vào ván!' },
  //   ],
  // },
];

const PARTY_STORAGE_KEY = 'bg_platform_party_v1';
const USER_PREFS_KEY = 'bg_platform_user_prefs_v1';
const PARTY_TTL_MS = 12 * 60 * 60 * 1000;

export interface UserLobbyPrefs {
  displayName: string;
  lastRoomCode: string;
}

export function loadUserPrefs(): UserLobbyPrefs {
  try {
    const raw = localStorage.getItem(USER_PREFS_KEY);
    if (!raw) return { displayName: '', lastRoomCode: '' };
    const parsed = JSON.parse(raw) as Partial<UserLobbyPrefs>;
    return {
      displayName: typeof parsed.displayName === 'string' ? parsed.displayName : '',
      lastRoomCode: typeof parsed.lastRoomCode === 'string' ? parsed.lastRoomCode.toUpperCase() : '',
    };
  } catch {
    return { displayName: '', lastRoomCode: '' };
  }
}

export function saveUserPrefs(patch: Partial<UserLobbyPrefs>): void {
  try {
    const current = loadUserPrefs();
    const next: UserLobbyPrefs = {
      displayName: patch.displayName !== undefined ? patch.displayName : current.displayName,
      lastRoomCode:
        patch.lastRoomCode !== undefined ? patch.lastRoomCode.toUpperCase() : current.lastRoomCode,
    };
    localStorage.setItem(USER_PREFS_KEY, JSON.stringify(next));
  } catch {
    // Ignore storage quota errors
  }
}

interface PersistedPartySession extends RoomAuthSession {
  savedAtMs?: number;
}

export function savePartySession(session: RoomAuthSession): void {
  saveUserPrefs({
    displayName: session.displayName,
    lastRoomCode: session.roomCode,
  });
  const payload: PersistedPartySession = { ...session, savedAtMs: Date.now() };
  try {
    localStorage.setItem(PARTY_STORAGE_KEY, JSON.stringify(payload));
  } catch {
    sessionStorage.setItem(PARTY_STORAGE_KEY, JSON.stringify(payload));
  }
}

export function loadPartySession(): RoomAuthSession | null {
  try {
    const raw = localStorage.getItem(PARTY_STORAGE_KEY) ?? sessionStorage.getItem(PARTY_STORAGE_KEY);
    if (!raw) return null;
    const parsed = JSON.parse(raw) as PersistedPartySession;
    if (parsed.savedAtMs && Date.now() - parsed.savedAtMs > PARTY_TTL_MS) {
      clearPartySession();
      return null;
    }
    return {
      roomCode: parsed.roomCode,
      playerId: parsed.playerId,
      reconnectToken: parsed.reconnectToken,
      displayName: parsed.displayName,
    };
  } catch {
    return null;
  }
}

export function clearPartySession(): void {
  try {
    localStorage.removeItem(PARTY_STORAGE_KEY);
  } catch {
    // Ignore
  }
  try {
    sessionStorage.removeItem(PARTY_STORAGE_KEY);
  } catch {
    // Ignore
  }
}

export async function createPartyRoom(displayName: string): Promise<RoomAuthSession> {
  const response = await fetch(`${getApiBaseUrl()}/api/party/rooms`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ displayName }),
  });
  const payload = (await response.json()) as RoomAuthSession & { error?: string };
  if (!response.ok) {
    throw new Error(payload.error ?? `Không thể tạo phòng (HTTP ${response.status}).`);
  }
  return payload;
}

export async function joinPartyRoom(
  roomCode: string,
  displayName: string
): Promise<RoomAuthSession> {
  const normalized = roomCode.trim().toUpperCase();
  const response = await fetch(
    `${getApiBaseUrl()}/api/party/rooms/${encodeURIComponent(normalized)}/join`,
    {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ displayName }),
    }
  );
  const payload = (await response.json()) as RoomAuthSession & { error?: string };
  if (!response.ok) {
    throw new Error(payload.error ?? `Không thể vào phòng (HTTP ${response.status}).`);
  }
  return payload;
}

export class PartyHubClient {
  private connection: HubConnection | null = null;
  private session: RoomAuthSession | null = null;

  async connect(
    session: RoomAuthSession,
    onStateUpdated: (state: PartyRoomViewDto) => void,
    onConnectionChanged: (connected: boolean) => void
  ): Promise<HubActionResult> {
    await this.disconnect();
    this.session = session;

    const conn = new HubConnectionBuilder()
      .withUrl(`${getApiBaseUrl()}/hubs/party`)
      .withAutomaticReconnect()
      .configureLogging(LogLevel.Warning)
      .build();

    conn.on('PartyStateUpdated', (nextState: PartyRoomViewDto) => {
      onStateUpdated(nextState);
    });

    conn.onreconnecting(() => onConnectionChanged(false));
    conn.onreconnected(async () => {
      onConnectionChanged(true);
      if (this.session) {
        await conn.invoke<HubActionResult>(
          'ConnectToParty',
          this.session.roomCode,
          this.session.playerId,
          this.session.reconnectToken
        );
      }
    });
    conn.onclose(() => onConnectionChanged(false));

    this.connection = conn;
    await conn.start();
    onConnectionChanged(true);

    return conn.invoke<HubActionResult>(
      'ConnectToParty',
      session.roomCode,
      session.playerId,
      session.reconnectToken
    );
  }

  async disconnect(): Promise<void> {
    this.session = null;
    if (this.connection) {
      const conn = this.connection;
      this.connection = null;
      if (conn.state !== HubConnectionState.Disconnected) {
        await conn.stop();
      }
    }
  }

  private invoke(method: string, ...args: unknown[]): Promise<HubActionResult> {
    if (!this.connection || this.connection.state !== HubConnectionState.Connected) {
      return Promise.resolve({ ok: false, error: 'Chưa kết nối tới phòng.' });
    }
    return this.connection.invoke<HubActionResult>(method, ...args);
  }

  selectGame(gameType: GameKind): Promise<HubActionResult> {
    return this.invoke('SelectGame', gameType);
  }

  toggleExpansion(expansionId: string): Promise<HubActionResult> {
    return this.invoke('ToggleExpansion', expansionId);
  }

  setWerewolfRoles(roles: string[]): Promise<HubActionResult> {
    return this.invoke('SetWerewolfRoles', roles);
  }

  addBot(): Promise<HubActionResult> {
    return this.invoke('AddBot');
  }

  removeBot(botId: string): Promise<HubActionResult> {
    return this.invoke('RemoveBot', botId);
  }

  startSelectedGame(): Promise<HubActionResult> {
    return this.invoke('StartSelectedGame');
  }

  returnToLobby(): Promise<HubActionResult> {
    return this.invoke('ReturnToLobby');
  }

  leaveParty(): Promise<HubActionResult> {
    return this.invoke('LeaveParty');
  }

  kickMember(targetMemberId: string): Promise<HubActionResult> {
    return this.invoke('KickMember', targetMemberId);
  }
}

export async function leavePartyRoomHttp(
  roomCode: string,
  memberId: string,
  reconnectToken: string
): Promise<void> {
  try {
    await fetch(`${getApiBaseUrl()}/api/party/rooms/${encodeURIComponent(roomCode)}/leave`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ memberId, reconnectToken }),
      keepalive: true,
    });
  } catch {
    // Ignore network error on leave
  }
}

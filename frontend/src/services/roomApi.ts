import { getApiBaseUrl } from './healthApi';
import type { RoomAuthSession } from '../types/game';

export type GameKind =
  | 'exploding-kittens'
  | 'bang'
  | 'uno'
  | 'ninja'
  | 'nana'
  | 'avalon'
  | 'splendor'
  | 'skull'
  | 'side-effects'
  | 'werewolf'
  | 'raptor'
  | 'seven-ronin'
  | 'mr-jack'
  | 'catan';

export interface StoredGameSession extends RoomAuthSession {
  gameType: GameKind;
}

const SESSION_STORAGE_KEY = 'bg_platform_session_v3';
const SESSION_TTL_MS = 12 * 60 * 60 * 1000; // 12 hours

interface PersistedSessionWrapper extends StoredGameSession {
  savedAtMs?: number;
}

export function saveRoomSession(session: StoredGameSession): void {
  const payload: PersistedSessionWrapper = {
    ...session,
    savedAtMs: Date.now(),
  };
  try {
    localStorage.setItem(SESSION_STORAGE_KEY, JSON.stringify(payload));
  } catch {
    sessionStorage.setItem(SESSION_STORAGE_KEY, JSON.stringify(payload));
  }
}

export function loadRoomSession(): StoredGameSession | null {
  try {
    const raw =
      localStorage.getItem(SESSION_STORAGE_KEY) ?? sessionStorage.getItem(SESSION_STORAGE_KEY);
    if (!raw) return null;
    const parsed = JSON.parse(raw) as PersistedSessionWrapper;
    if (parsed.savedAtMs && Date.now() - parsed.savedAtMs > SESSION_TTL_MS) {
      clearRoomSession();
      return null;
    }
    return {
      roomCode: parsed.roomCode,
      playerId: parsed.playerId,
      reconnectToken: parsed.reconnectToken,
      displayName: parsed.displayName,
      gameType: parsed.gameType ?? 'exploding-kittens',
    };
  } catch {
    return null;
  }
}

export function clearRoomSession(): void {
  try {
    localStorage.removeItem(SESSION_STORAGE_KEY);
  } catch {
    // Ignore
  }
  try {
    sessionStorage.removeItem(SESSION_STORAGE_KEY);
  } catch {
    // Ignore
  }
}

export async function createRoom(
  displayName: string,
  gameType: GameKind = 'exploding-kittens'
): Promise<StoredGameSession> {
  const path =
    gameType === 'bang'
      ? '/api/bang/rooms'
      : gameType === 'uno'
        ? '/api/uno/rooms'
        : gameType === 'ninja'
          ? '/api/ninja/rooms'
          : gameType === 'nana'
            ? '/api/nana/rooms'
            : gameType === 'avalon'
              ? '/api/avalon/rooms'
              : gameType === 'splendor'
                ? '/api/splendor/rooms'
                : gameType === 'skull'
                  ? '/api/skull/rooms'
                  : gameType === 'side-effects'
                    ? '/api/side-effects/rooms'
                    : '/api/rooms';
  const response = await fetch(`${getApiBaseUrl()}${path}`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ displayName }),
  });

  const payload = (await response.json()) as RoomAuthSession & { error?: string };
  if (!response.ok) {
    throw new Error(payload.error ?? `Không thể tạo phòng (HTTP ${response.status}).`);
  }

  return { ...payload, gameType };
}

export async function joinRoom(
  roomCode: string,
  displayName: string,
  gameType: GameKind = 'exploding-kittens'
): Promise<StoredGameSession> {
  const normalizedCode = roomCode.trim().toUpperCase();
  const path =
    gameType === 'bang'
      ? `/api/bang/rooms/${encodeURIComponent(normalizedCode)}/join`
      : gameType === 'uno'
        ? `/api/uno/rooms/${encodeURIComponent(normalizedCode)}/join`
        : gameType === 'ninja'
          ? `/api/ninja/rooms/${encodeURIComponent(normalizedCode)}/join`
          : gameType === 'nana'
            ? `/api/nana/rooms/${encodeURIComponent(normalizedCode)}/join`
            : gameType === 'avalon'
              ? `/api/avalon/rooms/${encodeURIComponent(normalizedCode)}/join`
              : gameType === 'splendor'
                ? `/api/splendor/rooms/${encodeURIComponent(normalizedCode)}/join`
                : gameType === 'skull'
                  ? `/api/skull/rooms/${encodeURIComponent(normalizedCode)}/join`
                  : gameType === 'side-effects'
                    ? `/api/side-effects/rooms/${encodeURIComponent(normalizedCode)}/join`
                    : `/api/rooms/${encodeURIComponent(normalizedCode)}/join`;

  const response = await fetch(`${getApiBaseUrl()}${path}`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ displayName }),
  });

  const payload = (await response.json()) as RoomAuthSession & { error?: string };
  if (!response.ok) {
    throw new Error(payload.error ?? `Không thể vào phòng (HTTP ${response.status}).`);
  }

  return { ...payload, gameType };
}

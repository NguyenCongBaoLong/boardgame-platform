import { getApiBaseUrl } from './healthApi';
import type { RoomAuthSession } from '../types/game';

const SESSION_STORAGE_KEY = 'bg_exploding_kittens_session_v1';

export function saveRoomSession(session: RoomAuthSession): void {
  sessionStorage.setItem(SESSION_STORAGE_KEY, JSON.stringify(session));
}

export function loadRoomSession(): RoomAuthSession | null {
  try {
    const raw = sessionStorage.getItem(SESSION_STORAGE_KEY);
    if (!raw) {
      return null;
    }
    return JSON.parse(raw) as RoomAuthSession;
  } catch {
    return null;
  }
}

export function clearRoomSession(): void {
  sessionStorage.removeItem(SESSION_STORAGE_KEY);
}

export async function createRoom(displayName: string): Promise<RoomAuthSession> {
  const response = await fetch(`${getApiBaseUrl()}/api/rooms`, {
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

export async function joinRoom(roomCode: string, displayName: string): Promise<RoomAuthSession> {
  const normalizedCode = roomCode.trim().toUpperCase();
  const response = await fetch(`${getApiBaseUrl()}/api/rooms/${encodeURIComponent(normalizedCode)}/join`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ displayName }),
  });

  const payload = (await response.json()) as RoomAuthSession & { error?: string };
  if (!response.ok) {
    throw new Error(payload.error ?? `Không thể vào phòng (HTTP ${response.status}).`);
  }

  return payload;
}

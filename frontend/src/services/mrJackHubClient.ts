import { HubConnection, HubConnectionBuilder, HubConnectionState, LogLevel } from '@microsoft/signalr';
import { getApiBaseUrl } from './healthApi';
import type { StoredGameSession } from './roomApi';
import type { MrJackPlayerViewState } from '../types/mrJack';
import type { HubActionResult } from '../types/game';

export class MrJackHubClient {
  private connection: HubConnection | null = null;
  private session: StoredGameSession | null = null;

  async connect(
    session: StoredGameSession,
    onStateUpdated: (state: MrJackPlayerViewState) => void,
    onConnectionChanged: (connected: boolean) => void
  ): Promise<HubActionResult> {
    await this.disconnect();
    this.session = session;
    const conn = new HubConnectionBuilder()
      .withUrl(`${getApiBaseUrl()}/hubs/mr-jack`)
      .withAutomaticReconnect()
      .configureLogging(LogLevel.Warning)
      .build();

    conn.on('MrJackStateUpdated', (s: MrJackPlayerViewState) => onStateUpdated(s));
    conn.onreconnecting(() => onConnectionChanged(false));
    conn.onreconnected(async () => {
      onConnectionChanged(true);
      if (this.session) {
        await conn.invoke<HubActionResult>('ConnectToRoom', this.session.roomCode, this.session.playerId, this.session.reconnectToken);
      }
    });
    conn.onclose(() => onConnectionChanged(false));

    this.connection = conn;
    await conn.start();
    onConnectionChanged(true);
    return conn.invoke<HubActionResult>('ConnectToRoom', session.roomCode, session.playerId, session.reconnectToken);
  }

  async disconnect(): Promise<void> {
    this.session = null;
    if (this.connection) {
      const c = this.connection;
      this.connection = null;
      if (c.state !== HubConnectionState.Disconnected) await c.stop();
    }
  }

  private invoke(method: string, ...args: unknown[]): Promise<HubActionResult> {
    if (!this.connection || this.connection.state !== HubConnectionState.Connected) {
      return Promise.resolve({ ok: false, error: 'Chưa kết nối tới máy chủ Mr. Jack.' });
    }
    return this.connection.invoke<HubActionResult>(method, ...args);
  }

  moveCharacter(charId: string, targetRow: number, targetCol: number) {
    return this.invoke('MoveCharacter', charId, targetRow, targetCol);
  }
  toggleLamp(row: number, col: number) {
    return this.invoke('ToggleLamp', row, col);
  }
  skipLewisLamp() {
    return this.invoke('SkipLewisLamp');
  }
  accuseCharacter(suspectCharId: string) {
    return this.invoke('AccuseCharacter', suspectCharId);
  }
  restartGame() { return this.invoke('RestartGame'); }
}

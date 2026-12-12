import { HubConnection, HubConnectionBuilder, HubConnectionState, LogLevel } from '@microsoft/signalr';
import { getApiBaseUrl } from './healthApi';
import type { StoredGameSession } from './roomApi';
import type { RaptorPlayerViewState } from '../types/raptor';
import type { HubActionResult } from '../types/game';

export class RaptorHubClient {
  private connection: HubConnection | null = null;
  private session: StoredGameSession | null = null;

  async connect(
    session: StoredGameSession,
    onStateUpdated: (state: RaptorPlayerViewState) => void,
    onConnectionChanged: (connected: boolean) => void
  ): Promise<HubActionResult> {
    await this.disconnect();
    this.session = session;
    const conn = new HubConnectionBuilder()
      .withUrl(`${getApiBaseUrl()}/hubs/raptor`)
      .withAutomaticReconnect()
      .configureLogging(LogLevel.Warning)
      .build();

    conn.on('RaptorStateUpdated', (s: RaptorPlayerViewState) => onStateUpdated(s));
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
      return Promise.resolve({ ok: false, error: 'Chưa kết nối tới máy chủ Raptor.' });
    }
    return this.connection.invoke<HubActionResult>(method, ...args);
  }

  chooseCard(cardNumber: number) { return this.invoke('ChooseCard', cardNumber); }
  performAction(actionType: string, unitId?: string | null, targetRow?: number | null, targetCol?: number | null) {
    return this.invoke('PerformAction', actionType, unitId ?? null, targetRow ?? null, targetCol ?? null);
  }
  endActions() { return this.invoke('EndActions'); }
  restartGame() { return this.invoke('RestartGame'); }
}

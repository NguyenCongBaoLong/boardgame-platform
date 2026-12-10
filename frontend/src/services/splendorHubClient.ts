import {
  HubConnection,
  HubConnectionBuilder,
  HubConnectionState,
  LogLevel,
} from '@microsoft/signalr';
import { getApiBaseUrl } from './healthApi';
import type { StoredGameSession } from './roomApi';
import type { HubActionResult } from '../types/game';
import type { SplendorGem, SplendorPlayerViewState } from '../types/splendor';

export class SplendorHubClient {
  private connection: HubConnection | null = null;
  private session: StoredGameSession | null = null;

  async connect(
    session: StoredGameSession,
    onStateUpdated: (state: SplendorPlayerViewState) => void,
    onConnectionChanged: (connected: boolean) => void
  ): Promise<HubActionResult> {
    await this.disconnect();
    this.session = session;

    const conn = new HubConnectionBuilder()
      .withUrl(`${getApiBaseUrl()}/hubs/splendor`)
      .withAutomaticReconnect()
      .configureLogging(LogLevel.Warning)
      .build();

    conn.on('SplendorStateUpdated', (nextState: SplendorPlayerViewState) => {
      onStateUpdated(nextState);
    });

    conn.onreconnecting(() => onConnectionChanged(false));
    conn.onreconnected(async () => {
      onConnectionChanged(true);
      if (this.session) {
        await conn.invoke<HubActionResult>(
          'ConnectToRoom',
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
      'ConnectToRoom',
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
      return Promise.resolve({ ok: false, error: 'Chưa kết nối tới máy chủ Splendor.' });
    }
    return this.connection.invoke<HubActionResult>(method, ...args);
  }

  startGame(): Promise<HubActionResult> {
    return this.invoke('StartGame');
  }

  addBot(): Promise<HubActionResult> {
    return this.invoke('AddBot');
  }

  removeBot(botPlayerId: string): Promise<HubActionResult> {
    return this.invoke('RemoveBot', botPlayerId);
  }

  takeDifferentGems(gems: SplendorGem[]): Promise<HubActionResult> {
    return this.invoke('TakeDifferentGems', gems);
  }

  takeTwoSameGems(gem: SplendorGem): Promise<HubActionResult> {
    return this.invoke('TakeTwoSameGems', gem);
  }

  reserveCard(marketCardId: string | null, blindTier: number | null): Promise<HubActionResult> {
    return this.invoke('ReserveCard', marketCardId, blindTier);
  }

  buyCard(cardId: string): Promise<HubActionResult> {
    return this.invoke('BuyCard', cardId);
  }

  discardToken(gem: SplendorGem): Promise<HubActionResult> {
    return this.invoke('DiscardToken', gem);
  }

  chooseNoble(nobleId: string): Promise<HubActionResult> {
    return this.invoke('ChooseNoble', nobleId);
  }

  restartGame(): Promise<HubActionResult> {
    return this.invoke('RestartGame');
  }
}

import {
  HubConnection,
  HubConnectionBuilder,
  HubConnectionState,
  LogLevel,
} from '@microsoft/signalr';
import { getApiBaseUrl } from './healthApi';
import type { StoredGameSession } from './roomApi';
import type { HubActionResult } from '../types/game';
import type { DisorderKind, SideEffectsPlayerViewState } from '../types/sideEffects';

export class SideEffectsHubClient {
  private connection: HubConnection | null = null;
  private session: StoredGameSession | null = null;

  async connect(
    session: StoredGameSession,
    onStateUpdated: (state: SideEffectsPlayerViewState) => void,
    onConnectionChanged: (connected: boolean) => void
  ): Promise<HubActionResult> {
    await this.disconnect();
    this.session = session;

    const conn = new HubConnectionBuilder()
      .withUrl(`${getApiBaseUrl()}/hubs/side-effects`)
      .withAutomaticReconnect()
      .configureLogging(LogLevel.Warning)
      .build();

    conn.on('SideEffectsStateUpdated', (nextState: SideEffectsPlayerViewState) => {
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
      return Promise.resolve({ ok: false, error: 'Chưa kết nối tới máy chủ Side Effects.' });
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

  playCard(
    cardId: string,
    targetPlayerId: string | null,
    targetDisorder: DisorderKind | null
  ): Promise<HubActionResult> {
    return this.invoke('PlayCard', cardId, targetPlayerId, targetDisorder);
  }

  endTurn(): Promise<HubActionResult> {
    return this.invoke('EndTurn');
  }

  discardCard(cardId: string): Promise<HubActionResult> {
    return this.invoke('DiscardCard', cardId);
  }

  cycleCard(cardId: string): Promise<HubActionResult> {
    return this.invoke('CycleCard', cardId);
  }

  proposeTrade(toPlayerId: string, offeredCardId: string): Promise<HubActionResult> {
    return this.invoke('ProposeTrade', toPlayerId, offeredCardId);
  }

  acceptTrade(tradeId: string, returnCardId: string): Promise<HubActionResult> {
    return this.invoke('AcceptTrade', tradeId, returnCardId);
  }

  declineTrade(tradeId: string): Promise<HubActionResult> {
    return this.invoke('DeclineTrade', tradeId);
  }

  restartGame(): Promise<HubActionResult> {
    return this.invoke('RestartGame');
  }
}

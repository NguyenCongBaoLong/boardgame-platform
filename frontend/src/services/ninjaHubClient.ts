import {
  HubConnection,
  HubConnectionBuilder,
  HubConnectionState,
  LogLevel,
} from '@microsoft/signalr';
import { getApiBaseUrl } from './healthApi';
import type { HubActionResult, RoomAuthSession } from '../types/game';
import type { NinjaPlayerViewState } from '../types/ninja';

export class NinjaHubClient {
  private connection: HubConnection | null = null;
  private activeSession: RoomAuthSession | null = null;

  async connect(
    session: RoomAuthSession,
    onStateUpdated: (state: NinjaPlayerViewState) => void,
    onConnectionStatusChange?: (connected: boolean) => void
  ): Promise<HubActionResult> {
    await this.disconnect();
    this.activeSession = session;

    const conn = new HubConnectionBuilder()
      .withUrl(`${getApiBaseUrl()}/hubs/ninja`)
      .withAutomaticReconnect()
      .configureLogging(LogLevel.Warning)
      .build();

    conn.on('NinjaStateUpdated', (state: NinjaPlayerViewState) => {
      onStateUpdated(state);
    });

    conn.onreconnecting(() => onConnectionStatusChange?.(false));

    conn.onreconnected(async () => {
      onConnectionStatusChange?.(true);
      if (this.activeSession) {
        await conn.invoke<HubActionResult>(
          'ConnectToRoom',
          this.activeSession.roomCode,
          this.activeSession.playerId,
          this.activeSession.reconnectToken
        );
      }
    });

    conn.onclose(() => onConnectionStatusChange?.(false));

    this.connection = conn;
    await conn.start();
    onConnectionStatusChange?.(true);

    return conn.invoke<HubActionResult>(
      'ConnectToRoom',
      session.roomCode,
      session.playerId,
      session.reconnectToken
    );
  }

  async disconnect(): Promise<void> {
    this.activeSession = null;
    if (this.connection) {
      const conn = this.connection;
      this.connection = null;
      if (conn.state !== HubConnectionState.Disconnected) {
        await conn.stop();
      }
    }
  }

  private invokeAction(methodName: string, ...args: unknown[]): Promise<HubActionResult> {
    if (!this.connection || this.connection.state !== HubConnectionState.Connected) {
      return Promise.resolve({ ok: false, error: 'Mất kết nối SignalR tới máy chủ.' });
    }
    return this.connection.invoke<HubActionResult>(methodName, ...args);
  }

  startGame(): Promise<HubActionResult> {
    return this.invokeAction('StartGame');
  }

  startNextRound(): Promise<HubActionResult> {
    return this.invokeAction('StartNextRound');
  }

  addBot(): Promise<HubActionResult> {
    return this.invokeAction('AddBot');
  }

  removeBot(botPlayerId: string): Promise<HubActionResult> {
    return this.invokeAction('RemoveBot', botPlayerId);
  }

  submitDraftPick(cardId: string): Promise<HubActionResult> {
    return this.invokeAction('SubmitDraftPick', cardId);
  }

  playNightCard(
    cardId: string,
    targetPlayerId?: string | null,
    secondTargetPlayerId?: string | null
  ): Promise<HubActionResult> {
    return this.invokeAction(
      'PlayNightCard',
      cardId,
      targetPlayerId ?? null,
      secondTargetPlayerId ?? null
    );
  }

  passNightStep(): Promise<HubActionResult> {
    return this.invokeAction('PassNightStep');
  }

  resolveShinobiDecision(killTarget: boolean): Promise<HubActionResult> {
    return this.invokeAction('ResolveShinobiDecision', killTarget);
  }

  restartGame(): Promise<HubActionResult> {
    return this.invokeAction('RestartGame');
  }
}

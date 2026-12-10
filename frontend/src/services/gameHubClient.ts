import {
  HubConnection,
  HubConnectionBuilder,
  HubConnectionState,
  LogLevel,
} from '@microsoft/signalr';
import { getApiBaseUrl } from './healthApi';
import type { CardType, HubActionResult, PlayerViewState, RoomAuthSession } from '../types/game';

export class GameHubClient {
  private connection: HubConnection | null = null;
  private activeSession: RoomAuthSession | null = null;

  async connect(
    session: RoomAuthSession,
    onStateUpdated: (state: PlayerViewState) => void,
    onConnectionStatusChange?: (connected: boolean) => void
  ): Promise<HubActionResult> {
    await this.disconnect();

    this.activeSession = session;

    const conn = new HubConnectionBuilder()
      .withUrl(`${getApiBaseUrl()}/hubs/game`)
      .withAutomaticReconnect()
      .configureLogging(LogLevel.Warning)
      .build();

    conn.on('StateUpdated', (state: PlayerViewState) => {
      onStateUpdated(state);
    });

    conn.onreconnecting(() => {
      onConnectionStatusChange?.(false);
    });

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

    conn.onclose(() => {
      onConnectionStatusChange?.(false);
    });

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

  addBot(): Promise<HubActionResult> {
    return this.invokeAction('AddBot');
  }

  removeBot(botPlayerId: string): Promise<HubActionResult> {
    return this.invokeAction('RemoveBot', botPlayerId);
  }

  playCards(cardIds: string[], targetPlayerId?: string | null): Promise<HubActionResult> {
    return this.invokeAction('PlayCards', cardIds, targetPlayerId ?? null);
  }

  drawCard(): Promise<HubActionResult> {
    return this.invokeAction('DrawCard');
  }

  playNope(nopeCardId: string): Promise<HubActionResult> {
    return this.invokeAction('PlayNope', nopeCardId);
  }

  passNope(): Promise<HubActionResult> {
    return this.invokeAction('PassNope');
  }

  selectTarget(targetPlayerId: string): Promise<HubActionResult> {
    return this.invokeAction('SelectTarget', targetPlayerId);
  }

  giveFavorCard(cardId: string): Promise<HubActionResult> {
    return this.invokeAction('GiveFavorCard', cardId);
  }

  resolveThreeOfAKind(
    targetPlayerId: string,
    requestedCardType: CardType
  ): Promise<HubActionResult> {
    return this.invokeAction('ResolveThreeOfAKind', targetPlayerId, requestedCardType);
  }

  pickDiscardCard(cardId: string): Promise<HubActionResult> {
    return this.invokeAction('PickDiscardCard', cardId);
  }

  reinsertExplodingKitten(insertIndex: number): Promise<HubActionResult> {
    return this.invokeAction('ReinsertExplodingKitten', insertIndex);
  }

  restartGame(): Promise<HubActionResult> {
    return this.invokeAction('RestartGame');
  }
}

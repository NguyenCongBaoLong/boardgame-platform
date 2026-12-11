import {
  HubConnection,
  HubConnectionBuilder,
  HubConnectionState,
  LogLevel,
} from '@microsoft/signalr';
import { getApiBaseUrl } from './healthApi';
import type { BangPlayerViewState } from '../types/bang';
import type { HubActionResult, RoomAuthSession } from '../types/game';

export class BangHubClient {
  private connection: HubConnection | null = null;
  private activeSession: RoomAuthSession | null = null;

  async connect(
    session: RoomAuthSession,
    onStateUpdated: (state: BangPlayerViewState) => void,
    onConnectionStatusChange?: (connected: boolean) => void
  ): Promise<HubActionResult> {
    await this.disconnect();
    this.activeSession = session;

    const conn = new HubConnectionBuilder()
      .withUrl(`${getApiBaseUrl()}/hubs/bang`)
      .withAutomaticReconnect()
      .configureLogging(LogLevel.Warning)
      .build();

    conn.on('BangStateUpdated', (state: BangPlayerViewState) => {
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

  chooseCharacter(characterId: string): Promise<HubActionResult> {
    return this.invokeAction('ChooseCharacter', characterId);
  }

  addBot(): Promise<HubActionResult> {
    return this.invokeAction('AddBot');
  }

  removeBot(botPlayerId: string): Promise<HubActionResult> {
    return this.invokeAction('RemoveBot', botPlayerId);
  }

  playCard(
    cardId: string,
    targetPlayerId?: string | null,
    targetEquipmentCardId?: string | null
  ): Promise<HubActionResult> {
    return this.invokeAction('PlayCard', cardId, targetPlayerId ?? null, targetEquipmentCardId ?? null);
  }

  respondUseBarrel(): Promise<HubActionResult> {
    return this.invokeAction('RespondUseBarrel');
  }

  respondPlayCard(cardId: string): Promise<HubActionResult> {
    return this.invokeAction('RespondPlayCard', cardId);
  }

  respondTakeHit(): Promise<HubActionResult> {
    return this.invokeAction('RespondTakeHit');
  }

  pickGeneralStoreCard(cardId: string): Promise<HubActionResult> {
    return this.invokeAction('PickGeneralStoreCard', cardId);
  }

  endTurn(): Promise<HubActionResult> {
    return this.invokeAction('EndTurn');
  }

  discardCard(cardId: string): Promise<HubActionResult> {
    return this.invokeAction('DiscardCard', cardId);
  }

  sidKetchumHeal(cardId1: string, cardId2: string): Promise<HubActionResult> {
    return this.invokeAction('SidKetchumHeal', cardId1, cardId2);
  }

  restartGame(): Promise<HubActionResult> {
    return this.invokeAction('RestartGame');
  }
}

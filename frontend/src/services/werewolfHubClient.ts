import {
  HubConnection,
  HubConnectionBuilder,
  HubConnectionState,
  LogLevel,
} from '@microsoft/signalr';
import { getApiBaseUrl } from './healthApi';
import type { StoredGameSession } from './roomApi';
import type { HubActionResult } from '../types/game';
import type { WerewolfPlayerViewState } from '../types/werewolf';

export class WerewolfHubClient {
  private connection: HubConnection | null = null;
  private session: StoredGameSession | null = null;

  async connect(
    session: StoredGameSession,
    onStateUpdated: (state: WerewolfPlayerViewState) => void,
    onConnectionChanged: (connected: boolean) => void
  ): Promise<HubActionResult> {
    await this.disconnect();
    this.session = session;

    const conn = new HubConnectionBuilder()
      .withUrl(`${getApiBaseUrl()}/hubs/werewolf`)
      .withAutomaticReconnect()
      .configureLogging(LogLevel.Warning)
      .build();

    conn.on('WerewolfStateUpdated', (nextState: WerewolfPlayerViewState) => {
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
      return Promise.resolve({ ok: false, error: 'Chưa kết nối tới máy chủ Ma Sói.' });
    }
    return this.connection.invoke<HubActionResult>(method, ...args);
  }

  cupidLink(partnerAId: string, partnerBId: string): Promise<HubActionResult> {
    return this.invoke('CupidLink', partnerAId, partnerBId);
  }

  bodyguardProtect(targetId: string): Promise<HubActionResult> {
    return this.invoke('BodyguardProtect', targetId);
  }

  seerInspect(targetId: string): Promise<HubActionResult> {
    return this.invoke('SeerInspect', targetId);
  }

  wolfSeerInspect(targetId: string): Promise<HubActionResult> {
    return this.invoke('WolfSeerInspect', targetId);
  }

  wolfVoteBite(
    targetId: string,
    useAlphaCurse: boolean,
    secondTargetId: string | null
  ): Promise<HubActionResult> {
    return this.invoke('WolfVoteBite', targetId, useAlphaCurse, secondTargetId);
  }

  witchAct(healTargetId: string | null, poisonTargetId: string | null): Promise<HubActionResult> {
    return this.invoke('WitchAct', healTargetId, poisonTargetId);
  }

  hunterShoot(targetId: string): Promise<HubActionResult> {
    return this.invoke('HunterShoot', targetId);
  }

  startDayVoting(): Promise<HubActionResult> {
    return this.invoke('StartDayVoting');
  }

  castDayVote(targetPlayerId: string | null): Promise<HubActionResult> {
    return this.invoke('CastDayVote', targetPlayerId);
  }

  restartGame(): Promise<HubActionResult> {
    return this.invoke('RestartGame');
  }
}

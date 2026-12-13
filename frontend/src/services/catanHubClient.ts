import { HubConnection, HubConnectionBuilder, HubConnectionState, LogLevel } from '@microsoft/signalr';
import { getApiBaseUrl } from './healthApi';
import type { StoredGameSession } from './roomApi';
import type { CatanDevCardKind, CatanPlayerViewState, CatanResource } from '../types/catan';
import type { HubActionResult } from '../types/game';

export class CatanHubClient {
  private connection: HubConnection | null = null;
  private session: StoredGameSession | null = null;

  async connect(
    session: StoredGameSession,
    onStateUpdated: (state: CatanPlayerViewState) => void,
    onConnectionChanged: (connected: boolean) => void
  ): Promise<HubActionResult> {
    await this.disconnect();
    this.session = session;
    const conn = new HubConnectionBuilder()
      .withUrl(`${getApiBaseUrl()}/hubs/catan`)
      .withAutomaticReconnect()
      .configureLogging(LogLevel.Warning)
      .build();

    conn.on('CatanStateUpdated', (s: CatanPlayerViewState) => onStateUpdated(s));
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
      return Promise.resolve({ ok: false, error: 'Chưa kết nối tới máy chủ Catan.' });
    }
    return this.connection.invoke<HubActionResult>(method, ...args);
  }

  placeSettlement(vertexId: number) { return this.invoke('PlaceSettlement', vertexId); }
  placeRoad(edgeId: number) { return this.invoke('PlaceRoad', edgeId); }
  upgradeCity(vertexId: number) { return this.invoke('UpgradeCity', vertexId); }
  rollDice() { return this.invoke('RollDice'); }
  moveRobber(hexId: number) { return this.invoke('MoveRobber', hexId); }
  bankTrade(give: CatanResource, receive: CatanResource) { return this.invoke('BankTrade', give, receive); }
  offerTrade(toPlayerId: string, give: CatanResource, giveAmt: number, want: CatanResource, wantAmt: number) {
    return this.invoke('OfferTrade', toPlayerId, give, giveAmt, want, wantAmt);
  }
  acceptTrade(tradeId: string) { return this.invoke('AcceptTrade', tradeId); }
  rejectTrade(tradeId: string) { return this.invoke('RejectTrade', tradeId); }
  buyDevCard() { return this.invoke('BuyDevCard'); }
  playDevCard(kind: CatanDevCardKind, chosenRes?: CatanResource | null) { return this.invoke('PlayDevCard', kind, chosenRes ?? null); }
  endTurn() { return this.invoke('EndTurn'); }
  restartGame() { return this.invoke('RestartGame'); }
}

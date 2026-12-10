import {
  HubConnection,
  HubConnectionBuilder,
  HubConnectionState,
  LogLevel,
} from '@microsoft/signalr';
import { getApiBaseUrl } from './healthApi';

export interface ChatMessageDto {
  id: string;
  senderPlayerId: string;
  senderName: string;
  kind: 'text' | 'voice';
  text?: string | null;
  audioDataUrl?: string | null;
  durationSec?: number | null;
  timestampUtc: string;
}

export interface VoicePeerDto {
  connectionId: string;
  playerId: string;
  displayName: string;
  isMuted: boolean;
}

interface CommJoinResult {
  ok: boolean;
  recentMessages: ChatMessageDto[];
  voicePeers: VoicePeerDto[];
  error?: string | null;
}

export interface RoomCommCallbacks {
  onHistory: (messages: ChatMessageDto[], peers: VoicePeerDto[]) => void;
  onMessage: (message: ChatMessageDto) => void;
  onVoicePeersChanged: (peers: VoicePeerDto[]) => void;
}

const RTC_CONFIG: RTCConfiguration = {
  iceServers: [
    { urls: 'stun:stun.l.google.com:19302' },
    { urls: 'stun:stun1.l.google.com:19302' },
  ],
};

export class RoomCommClient {
  private connection: HubConnection | null = null;
  private roomKey = '';
  private playerId = '';
  private displayName = '';
  private callbacks: RoomCommCallbacks | null = null;

  private localStream: MediaStream | null = null;
  private peerConnections = new Map<string, RTCPeerConnection>();
  private remoteAudios = new Map<string, HTMLAudioElement>();
  private voicePeers = new Map<string, VoicePeerDto>();
  private inVoice = false;

  async connect(
    roomKey: string,
    playerId: string,
    displayName: string,
    callbacks: RoomCommCallbacks
  ): Promise<void> {
    await this.disconnect();
    this.roomKey = roomKey;
    this.playerId = playerId;
    this.displayName = displayName;
    this.callbacks = callbacks;

    const conn = new HubConnectionBuilder()
      .withUrl(`${getApiBaseUrl()}/hubs/comm`)
      .withAutomaticReconnect()
      .configureLogging(LogLevel.Warning)
      .build();

    conn.on('ChatMessageReceived', (msg: ChatMessageDto) => {
      this.callbacks?.onMessage(msg);
    });

    conn.on('VoicePeerJoined', (peer: VoicePeerDto) => {
      this.voicePeers.set(peer.connectionId, peer);
      this.emitPeers();
    });

    conn.on('VoicePeerUpdated', (peer: VoicePeerDto) => {
      this.voicePeers.set(peer.connectionId, peer);
      this.emitPeers();
    });

    conn.on('VoicePeerLeft', (peerConnectionId: string) => {
      this.voicePeers.delete(peerConnectionId);
      this.closePeerConnection(peerConnectionId);
      this.emitPeers();
    });

    conn.on(
      'WebRtcOfferReceived',
      async (fromConnId: string, fromPlayerId: string, fromName: string, sdp: string) => {
        if (!this.inVoice || !this.localStream) return;
        this.voicePeers.set(fromConnId, {
          connectionId: fromConnId,
          playerId: fromPlayerId,
          displayName: fromName,
          isMuted: false,
        });
        this.emitPeers();

        const pc = this.createPeerConnection(fromConnId);
        await pc.setRemoteDescription(new RTCSessionDescription({ type: 'offer', sdp }));
        const answer = await pc.createAnswer();
        await pc.setLocalDescription(answer);
        if (answer.sdp) {
          await conn.invoke('SendWebRtcAnswer', fromConnId, answer.sdp);
        }
      }
    );

    conn.on('WebRtcAnswerReceived', async (fromConnId: string, sdp: string) => {
      const pc = this.peerConnections.get(fromConnId);
      if (!pc) return;
      await pc.setRemoteDescription(new RTCSessionDescription({ type: 'answer', sdp }));
    });

    conn.on('WebRtcIceCandidateReceived', async (fromConnId: string, candidateJson: string) => {
      const pc = this.peerConnections.get(fromConnId);
      if (!pc) return;
      try {
        const candidate = JSON.parse(candidateJson) as RTCIceCandidateInit;
        await pc.addIceCandidate(new RTCIceCandidate(candidate));
      } catch {
        // Ignore late ICE candidates
      }
    });

    conn.onreconnected(async () => {
      const joined = await conn.invoke<CommJoinResult>(
        'JoinCommRoom',
        this.roomKey,
        this.playerId,
        this.displayName
      );
      if (joined.ok) {
        this.voicePeers.clear();
        for (const p of joined.voicePeers) this.voicePeers.set(p.connectionId, p);
        this.callbacks?.onHistory(joined.recentMessages, joined.voicePeers);
      }
    });

    this.connection = conn;
    await conn.start();

    const result = await conn.invoke<CommJoinResult>(
      'JoinCommRoom',
      roomKey,
      playerId,
      displayName
    );

    if (result.ok) {
      this.voicePeers.clear();
      for (const p of result.voicePeers) this.voicePeers.set(p.connectionId, p);
      this.callbacks?.onHistory(result.recentMessages, result.voicePeers);
    }
  }

  async sendText(text: string): Promise<void> {
    if (!this.connection || this.connection.state !== HubConnectionState.Connected) return;
    await this.connection.invoke('SendTextMessage', text);
  }

  async sendVoiceNote(audioDataUrl: string, durationSec: number): Promise<void> {
    if (!this.connection || this.connection.state !== HubConnectionState.Connected) return;
    await this.connection.invoke('SendVoiceMessage', audioDataUrl, durationSec);
  }

  async joinVoice(): Promise<void> {
    if (!this.connection || this.connection.state !== HubConnectionState.Connected) {
      throw new Error('Chưa kết nối tới phòng chat.');
    }
    if (this.inVoice) return;

    const stream = await navigator.mediaDevices.getUserMedia({
      audio: {
        echoCancellation: true,
        noiseSuppression: true,
        autoGainControl: true,
      },
    });

    this.localStream = stream;
    this.inVoice = true;

    const existingPeers = await this.connection.invoke<VoicePeerDto[]>('JoinVoice');
    if (this.connection.connectionId) {
      this.voicePeers.set(this.connection.connectionId, {
        connectionId: this.connection.connectionId,
        playerId: this.playerId,
        displayName: this.displayName,
        isMuted: false,
      });
    }

    for (const peer of existingPeers) {
      this.voicePeers.set(peer.connectionId, peer);
      const pc = this.createPeerConnection(peer.connectionId);
      const offer = await pc.createOffer();
      await pc.setLocalDescription(offer);
      if (offer.sdp) {
        await this.connection.invoke('SendWebRtcOffer', peer.connectionId, offer.sdp);
      }
    }

    this.emitPeers();
  }

  async setMuted(muted: boolean): Promise<void> {
    if (this.localStream) {
      for (const track of this.localStream.getAudioTracks()) {
        track.enabled = !muted;
      }
    }
    if (this.connection && this.connection.state === HubConnectionState.Connected && this.inVoice) {
      await this.connection.invoke('SetVoiceMuted', muted);
    }
  }

  async leaveVoice(): Promise<void> {
    const wasInVoice = this.inVoice;
    this.inVoice = false;

    if (this.localStream) {
      for (const track of this.localStream.getTracks()) {
        track.stop();
      }
      this.localStream = null;
    }

    for (const connId of [...this.peerConnections.keys()]) {
      this.closePeerConnection(connId);
    }

    if (this.connection?.connectionId) {
      this.voicePeers.delete(this.connection.connectionId);
    }

    if (wasInVoice && this.connection && this.connection.state === HubConnectionState.Connected) {
      try {
        await this.connection.invoke('LeaveVoice');
      } catch {
        // Ignore during disconnect
      }
    }

    this.emitPeers();
  }

  async disconnect(): Promise<void> {
    await this.leaveVoice();
    this.voicePeers.clear();
    if (this.connection) {
      const conn = this.connection;
      this.connection = null;
      if (conn.state !== HubConnectionState.Disconnected) {
        await conn.stop();
      }
    }
  }

  private createPeerConnection(targetConnId: string): RTCPeerConnection {
    this.closePeerConnection(targetConnId);

    const pc = new RTCPeerConnection(RTC_CONFIG);
    this.peerConnections.set(targetConnId, pc);

    if (this.localStream) {
      for (const track of this.localStream.getTracks()) {
        pc.addTrack(track, this.localStream);
      }
    }

    pc.onicecandidate = (ev) => {
      if (ev.candidate && this.connection && this.connection.state === HubConnectionState.Connected) {
        void this.connection.invoke(
          'SendWebRtcIceCandidate',
          targetConnId,
          JSON.stringify(ev.candidate.toJSON())
        );
      }
    };

    pc.ontrack = (ev) => {
      const remoteStream = ev.streams[0];
      if (!remoteStream) return;
      let audio = this.remoteAudios.get(targetConnId);
      if (!audio) {
        audio = document.createElement('audio');
        audio.autoplay = true;
        audio.setAttribute('playsinline', 'true');
        this.remoteAudios.set(targetConnId, audio);
      }
      audio.srcObject = remoteStream;
      void audio.play().catch(() => {
        // Autoplay may wait for next user gesture on strict mobile Safari
      });
    };

    pc.onconnectionstatechange = () => {
      if (pc.connectionState === 'failed' || pc.connectionState === 'closed') {
        this.closePeerConnection(targetConnId);
      }
    };

    return pc;
  }

  private closePeerConnection(connId: string): void {
    const pc = this.peerConnections.get(connId);
    if (pc) {
      pc.close();
      this.peerConnections.delete(connId);
    }

    const audio = this.remoteAudios.get(connId);
    if (audio) {
      audio.srcObject = null;
      this.remoteAudios.delete(connId);
    }
  }

  private emitPeers(): void {
    this.callbacks?.onVoicePeersChanged([...this.voicePeers.values()]);
  }
}

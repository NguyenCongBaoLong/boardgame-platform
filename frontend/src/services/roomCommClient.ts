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

export type PeerAudioState = 'self' | 'connecting' | 'connected' | 'failed';

export interface VoicePeerDto {
  connectionId: string;
  playerId: string;
  displayName: string;
  isMuted: boolean;
  audioState?: PeerAudioState;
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
  onAudioPlayBlocked?: (blocked: boolean) => void;
}

function buildRtcConfig(): RTCConfiguration {
  const iceServers: RTCIceServer[] = [
    { urls: 'stun:stun.l.google.com:19302' },
    { urls: 'stun:stun1.l.google.com:19302' },
    { urls: 'stun:stun.cloudflare.com:3478' },
    {
      urls: [
        'turn:openrelay.metered.ca:80',
        'turn:openrelay.metered.ca:443',
        'turn:openrelay.metered.ca:443?transport=tcp',
      ],
      username: 'openrelayproject',
      credential: 'openrelayproject',
    },
  ];

  const turnUrl = import.meta.env.VITE_TURN_URL as string | undefined;
  const turnUser = import.meta.env.VITE_TURN_USERNAME as string | undefined;
  const turnCred = import.meta.env.VITE_TURN_CREDENTIAL as string | undefined;
  if (turnUrl && turnUser && turnCred) {
    iceServers.push({
      urls: turnUrl,
      username: turnUser,
      credential: turnCred,
    });
  }

  return {
    iceServers,
    iceCandidatePoolSize: 6,
  };
}

const RTC_CONFIG: RTCConfiguration = buildRtcConfig();

export class RoomCommClient {
  private connection: HubConnection | null = null;
  private roomKey = '';
  private playerId = '';
  private displayName = '';
  private callbacks: RoomCommCallbacks | null = null;

  private localStream: MediaStream | null = null;
  private peerConnections = new Map<string, RTCPeerConnection>();
  private pendingIceCandidates = new Map<string, RTCIceCandidateInit[]>();
  private remoteAudios = new Map<string, HTMLAudioElement>();
  private peerAudioStates = new Map<string, PeerAudioState>();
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
      // Fallback: if we are already in voice and haven't received an offer from this peer within 3s, initiate one
      if (this.inVoice && this.localStream && peer.connectionId !== conn.connectionId) {
        window.setTimeout(() => {
          if (
            this.inVoice &&
            this.voicePeers.has(peer.connectionId) &&
            !this.peerConnections.has(peer.connectionId)
          ) {
            void this.initiateOfferToPeer(peer.connectionId);
          }
        }, 3000);
      }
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
        this.peerAudioStates.set(fromConnId, 'connecting');
        this.emitPeers();

        try {
          const pc = this.createPeerConnection(fromConnId);
          await pc.setRemoteDescription(new RTCSessionDescription({ type: 'offer', sdp }));
          await this.flushPendingIceCandidates(fromConnId, pc);
          const answer = await pc.createAnswer();
          await pc.setLocalDescription(answer);
          if (answer.sdp) {
            await conn.invoke('SendWebRtcAnswer', fromConnId, answer.sdp);
          }
        } catch (err) {
          console.warn('[Voice] Offer handling failed:', err);
          this.peerAudioStates.set(fromConnId, 'failed');
          this.emitPeers();
        }
      }
    );

    conn.on('WebRtcAnswerReceived', async (fromConnId: string, sdp: string) => {
      const pc = this.peerConnections.get(fromConnId);
      if (!pc) return;
      try {
        await pc.setRemoteDescription(new RTCSessionDescription({ type: 'answer', sdp }));
        await this.flushPendingIceCandidates(fromConnId, pc);
      } catch (err) {
        console.warn('[Voice] Answer handling failed:', err);
      }
    });

    conn.on('WebRtcIceCandidateReceived', async (fromConnId: string, candidateJson: string) => {
      let candidate: RTCIceCandidateInit;
      try {
        candidate = JSON.parse(candidateJson) as RTCIceCandidateInit;
      } catch {
        return;
      }

      const pc = this.peerConnections.get(fromConnId);
      // Queue ICE candidates that arrive before peerConnection or remoteDescription is ready!
      if (!pc || !pc.remoteDescription) {
        const list = this.pendingIceCandidates.get(fromConnId) ?? [];
        list.push(candidate);
        this.pendingIceCandidates.set(fromConnId, list);
        return;
      }

      try {
        await pc.addIceCandidate(new RTCIceCandidate(candidate));
      } catch {
        // Ignore stale candidate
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
        this.callbacks?.onHistory(joined.recentMessages, this.buildPeerList());
        if (this.inVoice && this.localStream) {
          await this.rejoinVoiceAfterReconnect();
        }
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
      this.callbacks?.onHistory(result.recentMessages, this.buildPeerList());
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
      this.peerAudioStates.set(this.connection.connectionId, 'self');
    }

    for (const peer of existingPeers) {
      this.voicePeers.set(peer.connectionId, peer);
      this.peerAudioStates.set(peer.connectionId, 'connecting');
      await this.initiateOfferToPeer(peer.connectionId);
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

  async resumeAllRemoteAudio(): Promise<void> {
    let anyBlocked = false;
    for (const audio of this.remoteAudios.values()) {
      try {
        audio.muted = false;
        audio.volume = 1;
        await audio.play();
      } catch {
        anyBlocked = true;
      }
    }
    this.callbacks?.onAudioPlayBlocked?.(anyBlocked);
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
    this.pendingIceCandidates.clear();
    this.peerAudioStates.clear();
    this.callbacks?.onAudioPlayBlocked?.(false);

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

  private async rejoinVoiceAfterReconnect(): Promise<void> {
    if (!this.connection || !this.localStream) return;
    for (const connId of [...this.peerConnections.keys()]) {
      this.closePeerConnection(connId);
    }
    const existingPeers = await this.connection.invoke<VoicePeerDto[]>('JoinVoice');
    if (this.connection.connectionId) {
      this.voicePeers.set(this.connection.connectionId, {
        connectionId: this.connection.connectionId,
        playerId: this.playerId,
        displayName: this.displayName,
        isMuted: false,
      });
      this.peerAudioStates.set(this.connection.connectionId, 'self');
    }
    for (const peer of existingPeers) {
      this.voicePeers.set(peer.connectionId, peer);
      this.peerAudioStates.set(peer.connectionId, 'connecting');
      await this.initiateOfferToPeer(peer.connectionId);
    }
    this.emitPeers();
  }

  private async initiateOfferToPeer(targetConnId: string): Promise<void> {
    if (!this.connection) return;
    try {
      const pc = this.createPeerConnection(targetConnId);
      const offer = await pc.createOffer({ offerToReceiveAudio: true });
      await pc.setLocalDescription(offer);
      if (offer.sdp) {
        await this.connection.invoke('SendWebRtcOffer', targetConnId, offer.sdp);
      }
    } catch (err) {
      console.warn('[Voice] Offer creation failed:', err);
      this.peerAudioStates.set(targetConnId, 'failed');
      this.emitPeers();
    }
  }

  private async flushPendingIceCandidates(
    connId: string,
    pc: RTCPeerConnection
  ): Promise<void> {
    const queued = this.pendingIceCandidates.get(connId);
    if (!queued || queued.length === 0) return;
    this.pendingIceCandidates.delete(connId);
    for (const candidate of queued) {
      try {
        await pc.addIceCandidate(new RTCIceCandidate(candidate));
      } catch {
        // Ignore invalid/stale candidate
      }
    }
  }

  private createPeerConnection(targetConnId: string): RTCPeerConnection {
    // Close any previous PeerConnection for this target, but keep pending ICE candidates intact
    const existingPc = this.peerConnections.get(targetConnId);
    if (existingPc) {
      existingPc.close();
      this.peerConnections.delete(targetConnId);
    }

    const pc = new RTCPeerConnection(RTC_CONFIG);
    this.peerConnections.set(targetConnId, pc);
    this.peerAudioStates.set(targetConnId, 'connecting');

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
      const remoteStream =
        ev.streams && ev.streams[0] ? ev.streams[0] : new MediaStream([ev.track]);
      let audio = this.remoteAudios.get(targetConnId);
      if (!audio) {
        audio = document.createElement('audio');
        audio.autoplay = true;
        audio.volume = 1;
        audio.setAttribute('playsinline', 'true');
        audio.style.display = 'none';
        document.body.appendChild(audio);
        this.remoteAudios.set(targetConnId, audio);
      }
      audio.srcObject = remoteStream;
      void audio
        .play()
        .then(() => {
          this.callbacks?.onAudioPlayBlocked?.(false);
        })
        .catch(() => {
          // Browser autoplay policy blocked audio; prompt user with 1-tap unlock
          this.callbacks?.onAudioPlayBlocked?.(true);
        });
    };

    const syncState = () => {
      const ice = pc.iceConnectionState;
      const conn = pc.connectionState;
      if (ice === 'connected' || ice === 'completed' || conn === 'connected') {
        this.peerAudioStates.set(targetConnId, 'connected');
        this.emitPeers();
      } else if (ice === 'failed' || conn === 'failed') {
        this.peerAudioStates.set(targetConnId, 'failed');
        this.emitPeers();
      } else if (conn === 'closed') {
        this.closePeerConnection(targetConnId);
        this.emitPeers();
      } else {
        this.peerAudioStates.set(targetConnId, 'connecting');
        this.emitPeers();
      }
    };

    pc.oniceconnectionstatechange = syncState;
    pc.onconnectionstatechange = syncState;

    return pc;
  }

  private closePeerConnection(connId: string): void {
    const pc = this.peerConnections.get(connId);
    if (pc) {
      pc.close();
      this.peerConnections.delete(connId);
    }
    this.pendingIceCandidates.delete(connId);
    this.peerAudioStates.delete(connId);

    const audio = this.remoteAudios.get(connId);
    if (audio) {
      audio.pause();
      audio.srcObject = null;
      audio.remove();
      this.remoteAudios.delete(connId);
    }
  }

  private buildPeerList(): VoicePeerDto[] {
    const myConnId = this.connection?.connectionId;
    return [...this.voicePeers.values()].map((peer) => ({
      ...peer,
      audioState:
        peer.connectionId === myConnId
          ? 'self'
          : (this.peerAudioStates.get(peer.connectionId) ?? 'connecting'),
    }));
  }

  private emitPeers(): void {
    this.callbacks?.onVoicePeersChanged(this.buildPeerList());
  }
}

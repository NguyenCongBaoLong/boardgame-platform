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
  isSpeaking?: boolean;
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

const TARGET_SAMPLE_RATE = 12000;
const CHUNK_SAMPLES = 960; // 80ms at 12kHz -> smooth over Render network jitter with low latency
const VAD_RMS_THRESHOLD = 0.01;
const VAD_ECHO_GATE_THRESHOLD = 0.038; // Higher gate while remote audio is playing on speaker
const VAD_HANGOVER_MS = 320;

// G.711 mu-law encode/decode (12-bit dynamic range in 1 byte/sample)
const MULAW_BIAS = 0x84;
const MULAW_CLIP = 32635;

function linearToMuLaw(sample: number): number {
  let pcm = Math.max(-1, Math.min(1, sample)) * 32767;
  let sign = 0;
  if (pcm < 0) {
    sign = 0x80;
    pcm = -pcm;
  }
  if (pcm > MULAW_CLIP) pcm = MULAW_CLIP;
  pcm += MULAW_BIAS;

  let exponent = 7;
  for (let mask = 0x4000; (pcm & mask) === 0 && exponent > 0; mask >>= 1) {
    exponent--;
  }
  const mantissa = (pcm >> (exponent + 3)) & 0x0f;
  return ~(sign | (exponent << 4) | mantissa) & 0xff;
}

const MULAW_DECODE_TABLE = new Float32Array(256);
for (let i = 0; i < 256; i++) {
  const mu = ~i & 0xff;
  const sign = mu & 0x80;
  const exponent = (mu >> 4) & 0x07;
  const mantissa = mu & 0x0f;
  let sample = ((mantissa << 3) + MULAW_BIAS) << exponent;
  sample -= MULAW_BIAS;
  MULAW_DECODE_TABLE[i] = (sign ? -sample : sample) / 32768;
}

function bytesToBase64(bytes: Uint8Array): string {
  let binary = '';
  for (let i = 0; i < bytes.length; i++) {
    binary += String.fromCharCode(bytes[i]);
  }
  return btoa(binary);
}

function base64ToBytes(b64: string): Uint8Array {
  const binary = atob(b64);
  const bytes = new Uint8Array(binary.length);
  for (let i = 0; i < binary.length; i++) {
    bytes[i] = binary.charCodeAt(i);
  }
  return bytes;
}

function downsampleToTarget(input: Float32Array, inputRate: number, targetRate: number): Float32Array {
  if (inputRate === targetRate) return input;
  const ratio = inputRate / targetRate;
  const outLen = Math.floor(input.length / ratio);
  const out = new Float32Array(outLen);
  // Boxcar average over each bin to prevent high-frequency aliasing distortion ("rè")
  for (let i = 0; i < outLen; i++) {
    const start = Math.floor(i * ratio);
    const end = Math.min(input.length, Math.max(start + 1, Math.floor((i + 1) * ratio)));
    let sum = 0;
    for (let j = start; j < end; j++) {
      sum += input[j];
    }
    const avg = sum / (end - start);
    out[i] = Math.abs(avg) < 0.0005 ? 0 : avg;
  }
  return out;
}

export class RoomCommClient {
  private connection: HubConnection | null = null;
  private roomKey = '';
  private playerId = '';
  private displayName = '';
  private callbacks: RoomCommCallbacks | null = null;

  private voicePeers = new Map<string, VoicePeerDto>();
  private speakingUntil = new Map<string, number>();
  private peerNextPlayTime = new Map<string, number>();

  private inVoice = false;
  private isMuted = false;
  private pttMode = false;
  private pttPressed = false;
  private remoteSpeakingUntil = 0;

  // Web Audio capture & playback
  private audioCtx: AudioContext | null = null;
  private remoteGain: GainNode | null = null;
  private remoteFilter: BiquadFilterNode | null = null;
  private remoteAudioEl: HTMLAudioElement | null = null;
  private unlockListener: (() => void) | null = null;
  private localStream: MediaStream | null = null;
  private micSource: MediaStreamAudioSourceNode | null = null;
  private processorNode: ScriptProcessorNode | null = null;
  private silentGain: GainNode | null = null;
  private sampleBuffer: number[] = [];
  private lastSpeechTime = 0;
  private speakingSweepTimer: number | null = null;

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
      this.peerNextPlayTime.delete(peerConnectionId);
      this.speakingUntil.delete(peerConnectionId);
      this.emitPeers();
    });

    conn.on('VoiceChunkReceived', (fromConnId: string, audioBase64: string, sampleRate: number) => {
      if (!this.inVoice) return;
      this.playRemoteChunk(fromConnId, audioBase64, sampleRate);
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
        if (this.inVoice) {
          await conn.invoke<VoicePeerDto[]>('JoinVoice');
          if (conn.connectionId) {
            this.voicePeers.set(conn.connectionId, {
              connectionId: conn.connectionId,
              playerId: this.playerId,
              displayName: this.displayName,
              isMuted: this.isMuted,
            });
          }
          this.emitPeers();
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

    // Create & unlock AudioContext inside user gesture so playback works on iOS/Android/Desktop!
    const AudioCtx = window.AudioContext || (window as unknown as { webkitAudioContext: typeof AudioContext }).webkitAudioContext;
    const ctx = new AudioCtx();
    if (ctx.state === 'suspended') {
      await ctx.resume();
    }

    const stream = await navigator.mediaDevices.getUserMedia({
      audio: {
        echoCancellation: true,
        noiseSuppression: true,
        autoGainControl: true,
        channelCount: 1,
      },
    });

    // On Android Chrome, showing the Mic permission dialog can suspend AudioContext — resume again!
    if (ctx.state === 'suspended') {
      try {
        await ctx.resume();
      } catch {
        // Will unlock on next tap
      }
    }

    // Route remote voice through GainNode -> Lowpass Filter (4.2kHz, removes mu-law hiss) -> MediaStreamAudioDestinationNode -> HTML <audio>
    // Keep gain at 1.0 (avoid over-amplifying speaker bleed back into the mic!)
    const remoteGain = ctx.createGain();
    remoteGain.gain.value = 1.0;
    const remoteFilter = ctx.createBiquadFilter();
    remoteFilter.type = 'lowpass';
    remoteFilter.frequency.value = 4200;
    remoteFilter.Q.value = 0.7;
    remoteGain.connect(remoteFilter);

    let remoteDestNode: MediaStreamAudioDestinationNode | null = null;
    let remoteAudioEl: HTMLAudioElement | null = null;

    if (typeof ctx.createMediaStreamDestination === 'function') {
      remoteDestNode = ctx.createMediaStreamDestination();
      remoteFilter.connect(remoteDestNode);

      remoteAudioEl = document.createElement('audio');
      remoteAudioEl.autoplay = true;
      remoteAudioEl.setAttribute('playsinline', 'true');
      remoteAudioEl.muted = false;
      remoteAudioEl.volume = 1.0;
      remoteAudioEl.srcObject = remoteDestNode.stream;
      remoteAudioEl.style.display = 'none';
      document.body.appendChild(remoteAudioEl);
      void remoteAudioEl.play().catch(() => {
        this.callbacks?.onAudioPlayBlocked?.(true);
      });
    } else {
      remoteFilter.connect(ctx.destination);
    }

    this.audioCtx = ctx;
    this.remoteGain = remoteGain;
    this.remoteFilter = remoteFilter;
    this.remoteAudioEl = remoteAudioEl;
    this.localStream = stream;

    // Auto-unlock audio on any user tap while in voice (handles Android autoplay/resume edge cases)
    const onUserTap = () => {
      void this.resumeAllRemoteAudio();
    };
    window.addEventListener('pointerdown', onUserTap, { passive: true });
    this.unlockListener = () => window.removeEventListener('pointerdown', onUserTap);
    this.inVoice = true;
    this.isMuted = false;
    this.sampleBuffer = [];
    this.lastSpeechTime = 0;

    // Capture mic PCM -> downsample to 12kHz -> G.711 mu-law -> SignalR relay (80ms chunks)
    const source = ctx.createMediaStreamSource(stream);
    const processor = ctx.createScriptProcessor(2048, 1, 1);
    const silentGain = ctx.createGain();
    silentGain.gain.value = 0;

    processor.onaudioprocess = (ev) => {
      if (!this.inVoice || this.isMuted) return;
      if (this.pttMode && !this.pttPressed) {
        this.sampleBuffer = [];
        return;
      }
      if (!this.connection || this.connection.state !== HubConnectionState.Connected) return;

      const raw = ev.inputBuffer.getChannelData(0);
      const downsampled = downsampleToTarget(raw, ctx.sampleRate, TARGET_SAMPLE_RATE);

      for (let i = 0; i < downsampled.length; i++) {
        this.sampleBuffer.push(downsampled[i]);
      }

      while (this.sampleBuffer.length >= CHUNK_SAMPLES) {
        const chunk = this.sampleBuffer.splice(0, CHUNK_SAMPLES);
        let sumSq = 0;
        for (let i = 0; i < chunk.length; i++) {
          sumSq += chunk[i] * chunk[i];
        }
        const rms = Math.sqrt(sumSq / chunk.length);
        const now = Date.now();
        // Echo gate: while remote voice is playing through speaker, require stronger mic signal
        // (bypassed when user is explicitly holding Push-to-Talk)
        const activeThreshold =
          !this.pttMode && now < this.remoteSpeakingUntil
            ? VAD_ECHO_GATE_THRESHOLD
            : VAD_RMS_THRESHOLD;

        if (rms >= activeThreshold) {
          this.lastSpeechTime = now;
        }

        if (this.pttMode || now - this.lastSpeechTime <= VAD_HANGOVER_MS) {
          if (this.connection.connectionId) {
            this.markSpeaking(this.connection.connectionId);
          }
          const encoded = new Uint8Array(chunk.length);
          for (let i = 0; i < chunk.length; i++) {
            encoded[i] = linearToMuLaw(chunk[i]);
          }
          const b64 = bytesToBase64(encoded);
          void this.connection.send('SendVoiceChunk', b64, TARGET_SAMPLE_RATE).catch(() => {
            // Ignore transient send error
          });
        }
      }
    };

    source.connect(processor);
    processor.connect(silentGain);
    silentGain.connect(ctx.destination);

    this.micSource = source;
    this.processorNode = processor;
    this.silentGain = silentGain;

    this.speakingSweepTimer = window.setInterval(() => {
      const now = Date.now();
      let changed = false;
      for (const [id, until] of this.speakingUntil.entries()) {
        if (until <= now) {
          this.speakingUntil.delete(id);
          changed = true;
        }
      }
      if (changed) this.emitPeers();
    }, 250);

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
    }

    this.callbacks?.onAudioPlayBlocked?.(ctx.state === 'suspended');
    this.emitPeers();
  }

  async setMuted(muted: boolean): Promise<void> {
    this.isMuted = muted;
    if (this.localStream) {
      for (const track of this.localStream.getAudioTracks()) {
        track.enabled = !muted;
      }
    }
    if (this.connection && this.connection.state === HubConnectionState.Connected && this.inVoice) {
      await this.connection.invoke('SetVoiceMuted', muted);
    }
  }

  setPushToTalkMode(enabled: boolean): void {
    this.pttMode = enabled;
    this.pttPressed = false;
    this.sampleBuffer = [];
  }

  setPushToTalkPressed(pressed: boolean): void {
    this.pttPressed = pressed;
    if (!pressed) {
      this.sampleBuffer = [];
    }
  }

  async resumeAllRemoteAudio(): Promise<void> {
    if (this.audioCtx && this.audioCtx.state === 'suspended') {
      try {
        await this.audioCtx.resume();
      } catch {
        // Ignore
      }
    }
    let blocked = this.audioCtx?.state === 'suspended';
    if (this.remoteAudioEl && this.remoteAudioEl.paused) {
      try {
        await this.remoteAudioEl.play();
      } catch {
        blocked = true;
      }
    }
    this.callbacks?.onAudioPlayBlocked?.(Boolean(blocked));
  }

  async leaveVoice(): Promise<void> {
    const wasInVoice = this.inVoice;
    this.inVoice = false;
    this.isMuted = false;

    if (this.speakingSweepTimer !== null) {
      window.clearInterval(this.speakingSweepTimer);
      this.speakingSweepTimer = null;
    }

    if (this.processorNode) {
      this.processorNode.onaudioprocess = null;
      this.processorNode.disconnect();
      this.processorNode = null;
    }
    if (this.micSource) {
      this.micSource.disconnect();
      this.micSource = null;
    }
    if (this.silentGain) {
      this.silentGain.disconnect();
      this.silentGain = null;
    }
    if (this.localStream) {
      for (const track of this.localStream.getTracks()) {
        track.stop();
      }
      this.localStream = null;
    }
    if (this.unlockListener) {
      this.unlockListener();
      this.unlockListener = null;
    }
    if (this.remoteAudioEl) {
      this.remoteAudioEl.pause();
      this.remoteAudioEl.srcObject = null;
      this.remoteAudioEl.remove();
      this.remoteAudioEl = null;
    }
    if (this.remoteFilter) {
      this.remoteFilter.disconnect();
      this.remoteFilter = null;
    }
    if (this.remoteGain) {
      this.remoteGain.disconnect();
      this.remoteGain = null;
    }
    if (this.audioCtx) {
      void this.audioCtx.close().catch(() => {});
      this.audioCtx = null;
    }

    this.sampleBuffer = [];
    this.peerNextPlayTime.clear();
    this.speakingUntil.clear();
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

  private playRemoteChunk(fromConnId: string, audioBase64: string, sampleRate: number): void {
    const ctx = this.audioCtx;
    const outputNode = this.remoteGain ?? ctx?.destination;
    if (!ctx || !outputNode) return;

    if (ctx.state === 'suspended') {
      void ctx.resume().then(() => {
        this.callbacks?.onAudioPlayBlocked?.(ctx.state === 'suspended');
      }).catch(() => {
        this.callbacks?.onAudioPlayBlocked?.(true);
      });
    }
    if (this.remoteAudioEl && this.remoteAudioEl.paused) {
      void this.remoteAudioEl.play().catch(() => {
        this.callbacks?.onAudioPlayBlocked?.(true);
      });
    }

    let bytes: Uint8Array;
    try {
      bytes = base64ToBytes(audioBase64);
    } catch {
      return;
    }
    if (bytes.length === 0) return;

    const srcRate = Math.max(8000, Math.min(24000, sampleRate || TARGET_SAMPLE_RATE));
    const dstRate = ctx.sampleRate;
    const dstLen = Math.max(1, Math.round((bytes.length * dstRate) / srcRate));
    const buffer = ctx.createBuffer(1, dstLen, dstRate);
    const channelData = buffer.getChannelData(0);

    // Decode G.711 mu-law and linearly upsample to AudioContext native sampleRate (fixes Android 12kHz drop!)
    const ratio = (bytes.length - 1) / Math.max(1, dstLen - 1);
    for (let i = 0; i < dstLen; i++) {
      const pos = i * ratio;
      const idx = Math.floor(pos);
      const frac = pos - idx;
      const s0 = MULAW_DECODE_TABLE[bytes[idx]] ?? 0;
      const s1 = MULAW_DECODE_TABLE[bytes[Math.min(idx + 1, bytes.length - 1)]] ?? s0;
      channelData[i] = s0 + (s1 - s0) * frac;
    }

    // Apply tiny 2ms fade-in/out at chunk edges to eliminate clicks/pops during network jitter
    const fadeSamples = Math.min(Math.floor(dstRate * 0.002), Math.floor(dstLen / 4));
    for (let i = 0; i < fadeSamples; i++) {
      const gain = i / fadeSamples;
      channelData[i] *= gain;
      channelData[dstLen - 1 - i] *= gain;
    }

    const now = ctx.currentTime;
    let nextTime = this.peerNextPlayTime.get(fromConnId) ?? 0;

    // If jitter queue backed up > 350ms, drop this stale chunk instead of resetting backwards and overlapping!
    if (nextTime > now + 0.35) {
      this.markSpeaking(fromConnId);
      return;
    }

    // Give a 75ms jitter cushion when starting a burst or recovering from a network hiccup
    if (nextTime < now + 0.005) {
      nextTime = now + 0.075;
    }

    const source = ctx.createBufferSource();
    source.buffer = buffer;
    source.connect(outputNode);
    source.start(nextTime);
    this.peerNextPlayTime.set(fromConnId, nextTime + buffer.duration);

    // Track remote playback window for echo gate
    const playEndMs = Date.now() + Math.ceil((nextTime - now + buffer.duration) * 1000) + 180;
    if (playEndMs > this.remoteSpeakingUntil) {
      this.remoteSpeakingUntil = playEndMs;
    }

    this.markSpeaking(fromConnId);
  }

  private markSpeaking(connId: string): void {
    const wasSpeaking = this.speakingUntil.has(connId);
    this.speakingUntil.set(connId, Date.now() + 350);
    if (!wasSpeaking) {
      this.emitPeers();
    }
  }

  private buildPeerList(): VoicePeerDto[] {
    const myConnId = this.connection?.connectionId;
    const now = Date.now();
    return [...this.voicePeers.values()].map((peer) => ({
      ...peer,
      audioState: peer.connectionId === myConnId ? 'self' : this.inVoice ? 'connected' : 'connecting',
      isSpeaking: (this.speakingUntil.get(peer.connectionId) ?? 0) > now,
    }));
  }

  private emitPeers(): void {
    this.callbacks?.onVoicePeersChanged(this.buildPeerList());
  }
}

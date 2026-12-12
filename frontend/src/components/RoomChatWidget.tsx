import { useEffect, useRef, useState, type FormEvent } from 'react';
import {
  RoomCommClient,
  type ChatMessageDto,
  type VoicePeerDto,
} from '../services/roomCommClient';
import '../chat.css';

interface RoomChatWidgetProps {
  roomKey: string;
  playerId: string;
  displayName: string;
}

const MAX_RECORD_SECONDS = 15;

export function RoomChatWidget({ roomKey, playerId, displayName }: RoomChatWidgetProps) {
  const clientRef = useRef<RoomCommClient | null>(null);
  const listEndRef = useRef<HTMLDivElement | null>(null);
  const recorderRef = useRef<MediaRecorder | null>(null);
  const recordTimerRef = useRef<number | null>(null);
  const recordStartRef = useRef<number>(0);

  const [isOpen, setIsOpen] = useState(false);
  const [messages, setMessages] = useState<ChatMessageDto[]>([]);
  const [unreadCount, setUnreadCount] = useState(0);
  const [textInput, setTextInput] = useState('');

  // Live Voice Chat
  const [inVoice, setInVoice] = useState(false);
  const [isMuted, setIsMuted] = useState(false);
  const [pttMode, setPttMode] = useState(false);
  const [pttHeld, setPttHeld] = useState(false);
  const [voicePeers, setVoicePeers] = useState<VoicePeerDto[]>([]);
  const [voiceError, setVoiceError] = useState<string | null>(null);
  const [audioBlocked, setAudioBlocked] = useState(false);

  // 15-second Voice Note Recording
  const [isRecording, setIsRecording] = useState(false);
  const [recordSeconds, setRecordSeconds] = useState(0);

  const isOpenRef = useRef(isOpen);
  isOpenRef.current = isOpen;

  useEffect(() => {
    const client = new RoomCommClient();
    clientRef.current = client;

    void client
      .connect(roomKey, playerId, displayName, {
        onHistory: (recent, peers) => {
          setMessages(recent);
          setVoicePeers(peers);
        },
        onMessage: (msg) => {
          setMessages((prev) => [...prev.slice(-59), msg]);
          if (!isOpenRef.current && msg.senderPlayerId !== playerId) {
            setUnreadCount((c) => c + 1);
          }
        },
        onVoicePeersChanged: (peers) => {
          setVoicePeers(peers);
        },
        onAudioPlayBlocked: (blocked) => {
          setAudioBlocked(blocked);
        },
      })
      .catch(() => {
        // Non-blocking: game works even if chat reconnects later
      });

    return () => {
      if (recordTimerRef.current !== null) window.clearInterval(recordTimerRef.current);
      if (recorderRef.current && recorderRef.current.state !== 'inactive') {
        recorderRef.current.stop();
      }
      void client.disconnect();
    };
  }, [roomKey, playerId, displayName]);

  useEffect(() => {
    if (isOpen) {
      setUnreadCount(0);
      listEndRef.current?.scrollIntoView({ behavior: 'smooth' });
    }
  }, [isOpen, messages.length]);

  const handleSendText = async (e: FormEvent) => {
    e.preventDefault();
    const trimmed = textInput.trim();
    if (!trimmed) return;
    setTextInput('');
    await clientRef.current?.sendText(trimmed);
  };

  const handleToggleVoiceJoin = async () => {
    setVoiceError(null);
    if (inVoice) {
      await clientRef.current?.leaveVoice();
      setInVoice(false);
      setIsMuted(false);
      setPttMode(false);
      setPttHeld(false);
      return;
    }

    try {
      await clientRef.current?.joinVoice();
      setInVoice(true);
      setIsMuted(false);
    } catch (err) {
      const msg =
        err instanceof Error
          ? err.message
          : 'Không thể bật Micro. Hãy cấp quyền Micro cho trình duyệt.';
      setVoiceError(msg);
    }
  };

  const handleToggleMute = async () => {
    if (!inVoice) {
      await handleToggleVoiceJoin();
      return;
    }
    const nextMuted = !isMuted;
    setIsMuted(nextMuted);
    await clientRef.current?.setMuted(nextMuted);
  };

  const handleTogglePttMode = () => {
    const next = !pttMode;
    setPttMode(next);
    setPttHeld(false);
    clientRef.current?.setPushToTalkMode(next);
  };

  const handlePttDown = () => {
    if (!inVoice || !pttMode) return;
    setPttHeld(true);
    clientRef.current?.setPushToTalkPressed(true);
  };

  const handlePttUp = () => {
    if (!pttHeld) return;
    setPttHeld(false);
    clientRef.current?.setPushToTalkPressed(false);
  };

  const stopRecording = () => {
    if (recordTimerRef.current !== null) {
      window.clearInterval(recordTimerRef.current);
      recordTimerRef.current = null;
    }
    if (recorderRef.current && recorderRef.current.state !== 'inactive') {
      recorderRef.current.stop();
    }
    setIsRecording(false);
  };

  const handleToggleRecord = async () => {
    setVoiceError(null);
    if (isRecording) {
      stopRecording();
      return;
    }

    try {
      const stream = await navigator.mediaDevices.getUserMedia({ audio: true });
      const mimeType = MediaRecorder.isTypeSupported('audio/webm;codecs=opus')
        ? 'audio/webm;codecs=opus'
        : MediaRecorder.isTypeSupported('audio/mp4')
          ? 'audio/mp4'
          : '';

      const recorder = mimeType
        ? new MediaRecorder(stream, { mimeType, audioBitsPerSecond: 24000 })
        : new MediaRecorder(stream);

      const chunks: Blob[] = [];
      recorder.ondataavailable = (ev) => {
        if (ev.data.size > 0) chunks.push(ev.data);
      };

      recorder.onstop = () => {
        for (const t of stream.getTracks()) t.stop();
        const durationSec = Math.max(0.5, (Date.now() - recordStartRef.current) / 1000);
        const blob = new Blob(chunks, { type: recorder.mimeType || 'audio/webm' });
        const reader = new FileReader();
        reader.onloadend = () => {
          if (typeof reader.result === 'string') {
            void clientRef.current?.sendVoiceNote(reader.result, durationSec);
          }
        };
        reader.readAsDataURL(blob);
      };

      recorderRef.current = recorder;
      recordStartRef.current = Date.now();
      setRecordSeconds(0);
      setIsRecording(true);
      recorder.start();

      recordTimerRef.current = window.setInterval(() => {
        const elapsed = Math.floor((Date.now() - recordStartRef.current) / 1000);
        setRecordSeconds(elapsed);
        if (elapsed >= MAX_RECORD_SECONDS) {
          stopRecording();
        }
      }, 250);
    } catch {
      setVoiceError('Không thể truy cập Micro để ghi âm. Hãy kiểm tra quyền trình duyệt.');
    }
  };

  return (
    <div className="comm-dock">
      {/* Floating Chat Panel (matches Blood Moon reference screenshot!) */}
      {isOpen && (
        <aside className="comm-panel" aria-label="Chat phòng">
          <header className="comm-header">
            <span className="comm-title">💬 CHAT PHÒNG</span>
            <button
              type="button"
              className="comm-close-btn"
              onClick={() => setIsOpen(false)}
              aria-label="Đóng chat"
            >
              ✕
            </button>
          </header>

          {/* Live Voice Mic Section */}
          <div className="comm-voice-bar">
            {!inVoice ? (
              <button
                type="button"
                className="comm-voice-join-btn"
                onClick={() => void handleToggleVoiceJoin()}
              >
                🎙️ Bật Mic nói chuyện trực tiếp
                {voicePeers.length > 0 ? ` (${voicePeers.length} đang thoại)` : ''}
              </button>
            ) : (
              <>
                <div className="comm-voice-active-row">
                  <button
                    type="button"
                    className={`comm-voice-ctrl-btn${isMuted ? ' is-muted' : ' is-live'}`}
                    onClick={() => void handleToggleMute()}
                  >
                    {isMuted ? '🔇 Đang tắt tiếng' : '🎙️ Mic đang bật'}
                  </button>
                  <button
                    type="button"
                    className="comm-voice-leave-btn"
                    onClick={() => void handleToggleVoiceJoin()}
                  >
                    📞 Rời thoại
                  </button>
                </div>
                <div className="comm-voice-active-row" style={{ marginTop: '6px' }}>
                  <button
                    type="button"
                    className={`comm-voice-ctrl-btn${pttMode ? ' is-live' : ''}`}
                    style={{ fontSize: '0.78rem' }}
                    onClick={handleTogglePttMode}
                  >
                    {pttMode ? '📻 Chế độ: Giữ để nói (Chống vọng)' : '📻 Chuyển sang Giữ để nói (Chống vọng)'}
                  </button>
                </div>
                {pttMode && (
                  <button
                    type="button"
                    className={`comm-voice-join-btn${pttHeld ? ' is-live' : ''}`}
                    style={{ marginTop: '6px', userSelect: 'none', touchAction: 'none' }}
                    onPointerDown={handlePttDown}
                    onPointerUp={handlePttUp}
                    onPointerCancel={handlePttUp}
                    onPointerLeave={handlePttUp}
                  >
                    {pttHeld ? '🔴 ĐANG NÓI... (Thả tay để ngắt)' : '🎙️ NHẤN GIỮ ĐỂ NÓI'}
                  </button>
                )}
              </>
            )}

            {audioBlocked && inVoice && (
              <button
                type="button"
                className="comm-audio-unlock-btn"
                onClick={() => void clientRef.current?.resumeAllRemoteAudio()}
              >
                🔊 Trình duyệt đang chặn loa — Bấm vào đây để nghe
              </button>
            )}

            {voicePeers.length > 0 && (
              <div className="comm-voice-peers">
                {voicePeers.map((peer) => {
                  const stateIcon =
                    peer.audioState === 'connected'
                      ? '🟢'
                      : peer.audioState === 'failed'
                        ? '🔴'
                        : peer.audioState === 'connecting' && inVoice
                          ? '⏳'
                          : '';
                  return (
                    <span
                      key={peer.connectionId}
                      className={`comm-peer-chip${peer.isMuted ? ' muted' : ''}${peer.audioState === 'failed' ? ' failed' : ''}${peer.isSpeaking ? ' speaking' : ''}`}
                      title={
                        peer.audioState === 'connected'
                          ? 'Đã kết nối âm thanh'
                          : peer.audioState === 'failed'
                            ? 'Không kết nối được P2P (do mạng NAT chặt/4G)'
                            : peer.audioState === 'connecting'
                              ? 'Đang kết nối âm thanh...'
                              : 'Bạn'
                      }
                    >
                      {peer.isMuted ? '🔇' : '🔊'} {peer.displayName}{' '}
                      {stateIcon && <span className="comm-peer-dot">{stateIcon}</span>}
                    </span>
                  );
                })}
              </div>
            )}

            {inVoice && voicePeers.some((p) => p.audioState === 'failed') && (
              <div className="comm-voice-error">
                Mạng 4G/WiFi đang chặn kết nối P2P trực tiếp. Hãy thử bấm Rời thoại rồi Bật Mic lại, hoặc dùng nút Ghi âm 15s bên dưới.
              </div>
            )}

            {voiceError && <div className="comm-voice-error">{voiceError}</div>}
          </div>

          {/* Messages Feed */}
          <div className="comm-messages">
            {messages.length === 0 ? (
              <div className="comm-empty">Chưa có tin nhắn nào. Hãy chào mọi người!</div>
            ) : (
              messages.map((msg) => {
                const isMine = msg.senderPlayerId === playerId;
                return (
                  <div key={msg.id} className={`comm-msg${isMine ? ' is-mine' : ''}`}>
                    <div className="comm-msg-meta">
                      <strong>{msg.senderName}</strong>
                      <span>
                        {new Date(msg.timestampUtc).toLocaleTimeString('vi-VN', {
                          hour: '2-digit',
                          minute: '2-digit',
                        })}
                      </span>
                    </div>
                    {msg.kind === 'voice' && msg.audioDataUrl ? (
                      <div className="comm-voice-bubble">
                        <audio controls src={msg.audioDataUrl} preload="none" />
                        {msg.durationSec && <small>{msg.durationSec}s</small>}
                      </div>
                    ) : (
                      <div className="comm-text-bubble">{msg.text}</div>
                    )}
                  </div>
                );
              })
            )}
            <div ref={listEndRef} />
          </div>

          {/* Input + 15s Voice Note Recorder */}
          <footer className="comm-footer">
            <div className="comm-hint">Có thể chat và ghi âm tối đa 15 giây.</div>
            <form className="comm-input-row" onSubmit={(e) => void handleSendText(e)}>
              <input
                type="text"
                className="comm-input"
                placeholder="Nhập tin nhắn..."
                maxLength={300}
                value={textInput}
                onChange={(e) => setTextInput(e.target.value)}
              />
              <button type="submit" className="comm-send-btn" disabled={!textInput.trim()}>
                Gửi
              </button>
            </form>
            <button
              type="button"
              className={`comm-record-btn${isRecording ? ' is-recording' : ''}`}
              onClick={() => void handleToggleRecord()}
            >
              {isRecording
                ? `⏹️ Dừng & gửi ghi âm (${recordSeconds}s / ${MAX_RECORD_SECONDS}s)`
                : '🎙️ Ghi âm'}
            </button>
          </footer>
        </aside>
      )}

      {/* Floating Bottom-Right Pill Buttons */}
      <div className="comm-fab-row">
        <button
          type="button"
          className={`comm-fab-btn comm-mic-fab${inVoice ? (pttMode ? (pttHeld ? ' is-live' : ' is-muted') : isMuted ? ' is-muted' : ' is-live') : ''}`}
          style={pttMode ? { userSelect: 'none', touchAction: 'none' } : undefined}
          onClick={() => {
            if (!pttMode) void handleToggleMute();
          }}
          onPointerDown={pttMode ? handlePttDown : undefined}
          onPointerUp={pttMode ? handlePttUp : undefined}
          onPointerCancel={pttMode ? handlePttUp : undefined}
          onPointerLeave={pttMode ? handlePttUp : undefined}
          title={
            !inVoice
              ? 'Bật Mic nói chuyện trực tiếp'
              : pttMode
                ? 'Nhấn giữ để nói (thả tay để ngắt)'
                : isMuted
                  ? 'Bấm để bật lại Mic'
                  : 'Bấm để tắt tiếng Mic'
          }
        >
          {!inVoice
            ? '🎙️ Mic'
            : pttMode
              ? pttHeld
                ? '🔴 Đang nói...'
                : '📻 Giữ để nói'
              : isMuted
                ? '🔇 Tắt Mic'
                : '🔊 Đang nói'}
        </button>

        <button
          type="button"
          className="comm-fab-btn comm-chat-fab"
          onClick={() => setIsOpen((v) => !v)}
        >
          💬 Chat
          {unreadCount > 0 && <span className="comm-unread-badge">{unreadCount}</span>}
        </button>
      </div>
    </div>
  );
}

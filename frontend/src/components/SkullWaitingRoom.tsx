import { useState } from 'react';
import { RulesModal } from './RulesModal';
import type { SkullPlayerViewState } from '../types/skull';
import '../skull.css';

interface SkullWaitingRoomProps {
  state: SkullPlayerViewState;
  signalRConnected: boolean;
  errorMessage: string | null;
  onStartGame: () => Promise<void>;
  onAddBot: () => Promise<void>;
  onRemoveBot: (botId: string) => Promise<void>;
  onLeaveRoom: () => void;
}

export function SkullWaitingRoom({
  state,
  signalRConnected,
  errorMessage,
  onStartGame,
  onAddBot,
  onRemoveBot,
  onLeaveRoom,
}: SkullWaitingRoomProps) {
  const [copied, setCopied] = useState(false);
  const [showRules, setShowRules] = useState(false);

  const me = state.players.find((p) => p.id === state.viewerPlayerId);
  const isHost = Boolean(me?.isHost);
  const canStart = isHost && state.players.length >= 3 && state.players.length <= 6;

  const handleCopyCode = async () => {
    try {
      await navigator.clipboard.writeText(state.roomCode);
      setCopied(true);
      window.setTimeout(() => setCopied(false), 1800);
    } catch {
      // Ignore
    }
  };

  return (
    <div className="sk-screen">
      <div className="sk-waiting-card">
        <header className="sk-waiting-header">
          <div>
            <div className="sk-eyebrow">BLUFFING • SKULL &amp; ROSES</div>
            <h1>💀 SKULL — PHÒNG CHỜ</h1>
          </div>
          <div className="sk-header-actions">
            <span className={`sk-conn-pill${signalRConnected ? ' ok' : ''}`}>
              {signalRConnected ? '● Đã kết nối' : '○ Đang nối...'}
            </span>
            <button type="button" className="sk-btn-ghost" onClick={() => setShowRules(true)}>
              📖 Luật chơi
            </button>
            <button type="button" className="sk-btn-ghost danger" onClick={onLeaveRoom}>
              🚪 Rời phòng
            </button>
          </div>
        </header>

        <div className="sk-code-banner">
          <div>
            <span className="sk-code-label">MÃ PHÒNG SKULL</span>
            <strong className="sk-code-value">{state.roomCode}</strong>
          </div>
          <button type="button" className="sk-btn-gold" onClick={() => void handleCopyCode()}>
            {copied ? '✅ Đã sao chép!' : '📋 Sao chép mã'}
          </button>
        </div>

        <div className="sk-setup-preview">
          <strong>🌹 Luật nhanh:</strong> Mỗi người có <strong>3 🌸 Hoa Hồng</strong> &amp;{' '}
          <strong>1 💀 Đầu Lâu</strong>. Cược số Hoa có thể lật mà không trúng Đầu Lâu — ai thắng{' '}
          <strong>2 lần thử thách</strong> (hoặc sống sót cuối cùng) sẽ vô địch!
        </div>

        <div className="sk-players-section">
          <div className="sk-section-head">
            <h2>Người chơi ({state.players.length}/6 — cần tối thiểu 3)</h2>
            {isHost && state.players.length < 6 && (
              <button type="button" className="sk-btn-ghost" onClick={() => void onAddBot()}>
                🤖 + Thêm Máy
              </button>
            )}
          </div>

          <div className="sk-waiting-grid">
            {state.players.map((p, idx) => (
              <div
                key={p.id}
                className={`sk-waiting-slot${p.id === state.viewerPlayerId ? ' is-me' : ''}`}
              >
                <span className="sk-slot-num">#{idx + 1}</span>
                <span className="sk-slot-name">
                  {p.isBot ? '🤖 ' : p.isHost ? '👑 ' : '🌹 '}
                  {p.displayName}
                  {p.id === state.viewerPlayerId ? ' (Bạn)' : ''}
                </span>
                {isHost && p.isBot && (
                  <button
                    type="button"
                    className="sk-remove-bot-btn"
                    onClick={() => void onRemoveBot(p.id)}
                    title="Xoá máy"
                  >
                    ✕
                  </button>
                )}
              </div>
            ))}
          </div>
        </div>

        {errorMessage && <div className="sk-error-banner">⚠️ {errorMessage}</div>}

        <footer className="sk-waiting-footer">
          {isHost ? (
            <button
              type="button"
              className="sk-btn-primary"
              disabled={!canStart}
              onClick={() => void onStartGame()}
            >
              {canStart
                ? `💀 Bắt đầu Skull (${state.players.length} người)`
                : `Cần thêm ${3 - state.players.length} người nữa (hoặc bấm + Thêm Máy)`}
            </button>
          ) : (
            <div className="sk-wait-hint">⏳ Đang chờ chủ phòng bắt đầu ván đấu...</div>
          )}
        </footer>
      </div>

      {showRules && <RulesModal initialGame="skull" onClose={() => setShowRules(false)} />}
    </div>
  );
}

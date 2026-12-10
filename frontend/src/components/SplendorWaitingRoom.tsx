import { useState } from 'react';
import { RulesModal } from './RulesModal';
import type { SplendorPlayerViewState } from '../types/splendor';
import '../splendor.css';

interface SplendorWaitingRoomProps {
  state: SplendorPlayerViewState;
  signalRConnected: boolean;
  errorMessage: string | null;
  onStartGame: () => Promise<void>;
  onAddBot: () => Promise<void>;
  onRemoveBot: (botId: string) => Promise<void>;
  onLeaveRoom: () => void;
}

export function SplendorWaitingRoom({
  state,
  signalRConnected,
  errorMessage,
  onStartGame,
  onAddBot,
  onRemoveBot,
  onLeaveRoom,
}: SplendorWaitingRoomProps) {
  const [copied, setCopied] = useState(false);
  const [showRules, setShowRules] = useState(false);

  const me = state.players.find((p) => p.id === state.viewerPlayerId);
  const isHost = Boolean(me?.isHost);
  const canStart = isHost && state.players.length >= 2 && state.players.length <= 4;

  const handleCopyCode = async () => {
    try {
      await navigator.clipboard.writeText(state.roomCode);
      setCopied(true);
      window.setTimeout(() => setCopied(false), 1800);
    } catch {
      // Ignore
    }
  };

  const count = Math.max(2, Math.min(4, state.players.length));
  const gemsPerColor = count === 2 ? 4 : count === 3 ? 5 : 7;

  return (
    <div className="sp-screen">
      <div className="sp-waiting-card">
        <header className="sp-waiting-header">
          <div>
            <div className="sp-eyebrow">RENAISSANCE GEM MERCHANTS</div>
            <h1>💎 SPLENDOR — PHÒNG CHỜ</h1>
          </div>
          <div className="sp-header-actions">
            <span className={`sp-conn-pill${signalRConnected ? ' ok' : ''}`}>
              {signalRConnected ? '● Đã kết nối' : '○ Đang nối...'}
            </span>
            <button type="button" className="sp-btn-ghost" onClick={() => setShowRules(true)}>
              📖 Luật chơi
            </button>
            <button type="button" className="sp-btn-ghost danger" onClick={onLeaveRoom}>
              🚪 Rời phòng
            </button>
          </div>
        </header>

        <div className="sp-code-banner">
          <div>
            <span className="sp-code-label">MÃ PHÒNG SPLENDOR</span>
            <strong className="sp-code-value">{state.roomCode}</strong>
          </div>
          <button type="button" className="sp-btn-gold" onClick={() => void handleCopyCode()}>
            {copied ? '✅ Đã sao chép!' : '📋 Sao chép mã'}
          </button>
        </div>

        <div className="sp-setup-preview">
          <strong>⚖️ Thiết lập ({count} người chơi):</strong> {gemsPerColor} viên đá mỗi màu · 5
          đồng Vàng · {count + 1} thẻ Quý tộc · Chạm <strong>15 điểm Uy tín</strong> để kích hoạt
          vòng cuối!
        </div>

        <div className="sp-players-section">
          <div className="sp-section-head">
            <h2>Thương nhân ({state.players.length}/4 — cần tối thiểu 2)</h2>
            {isHost && state.players.length < 4 && (
              <button type="button" className="sp-btn-ghost" onClick={() => void onAddBot()}>
                🤖 + Thêm Máy
              </button>
            )}
          </div>

          <div className="sp-waiting-grid">
            {state.players.map((p, idx) => (
              <div
                key={p.id}
                className={`sp-waiting-slot${p.id === state.viewerPlayerId ? ' is-me' : ''}`}
              >
                <span className="sp-slot-num">#{idx + 1}</span>
                <span className="sp-slot-name">
                  {p.isBot ? '🤖 ' : p.isHost ? '👑 ' : '💎 '}
                  {p.displayName}
                  {p.id === state.viewerPlayerId ? ' (Bạn)' : ''}
                </span>
                {isHost && p.isBot && (
                  <button
                    type="button"
                    className="sp-remove-bot-btn"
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

        {errorMessage && <div className="sp-error-banner">⚠️ {errorMessage}</div>}

        <footer className="sp-waiting-footer">
          {isHost ? (
            <button
              type="button"
              className="sp-btn-primary"
              disabled={!canStart}
              onClick={() => void onStartGame()}
            >
              {canStart
                ? `💎 Bắt đầu Splendor (${state.players.length} người)`
                : 'Cần ít nhất 2 người (hoặc bấm + Thêm Máy)'}
            </button>
          ) : (
            <div className="sp-wait-hint">⏳ Đang chờ chủ phòng bắt đầu ván đấu...</div>
          )}
        </footer>
      </div>

      {showRules && <RulesModal initialGame="splendor" onClose={() => setShowRules(false)} />}
    </div>
  );
}

import { useState } from 'react';
import { RulesModal } from './RulesModal';
import type { SideEffectsPlayerViewState } from '../types/sideEffects';
import '../sideEffects.css';

interface SideEffectsWaitingRoomProps {
  state: SideEffectsPlayerViewState;
  signalRConnected: boolean;
  errorMessage: string | null;
  onStartGame: () => Promise<void>;
  onAddBot: () => Promise<void>;
  onRemoveBot: (botId: string) => Promise<void>;
  onLeaveRoom: () => void;
}

export function SideEffectsWaitingRoom({
  state,
  signalRConnected,
  errorMessage,
  onStartGame,
  onAddBot,
  onRemoveBot,
  onLeaveRoom,
}: SideEffectsWaitingRoomProps) {
  const [copied, setCopied] = useState(false);
  const [showRules, setShowRules] = useState(false);

  const me = state.players.find((p) => p.id === state.viewerPlayerId);
  const isHost = Boolean(me?.isHost);
  const canStart = isHost && state.players.length >= 2 && state.players.length <= 8;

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
    <div className="se-screen">
      <div className="se-waiting-card">
        <header className="se-waiting-header">
          <div>
            <div className="se-eyebrow">PILLBOX GAMES • PSYCHE &amp; PHARMACY</div>
            <h1>💊 SIDE EFFECTS — PHÒNG CHỜ</h1>
          </div>
          <div className="se-header-actions">
            <span className={`se-conn-pill${signalRConnected ? ' ok' : ''}`}>
              {signalRConnected ? '● Đã kết nối' : '○ Đang nối...'}
            </span>
            <button type="button" className="se-btn-ghost" onClick={() => setShowRules(true)}>
              📖 Luật chơi
            </button>
            <button type="button" className="se-btn-ghost danger" onClick={onLeaveRoom}>
              🚪 Rời phòng
            </button>
          </div>
        </header>

        <div className="se-code-banner">
          <div>
            <span className="se-code-label">MÃ PHÒNG SIDE EFFECTS</span>
            <strong className="se-code-value">{state.roomCode}</strong>
          </div>
          <button type="button" className="se-btn-accent" onClick={() => void handleCopyCode()}>
            {copied ? '✅ Đã sao chép!' : '📋 Sao chép mã'}
          </button>
        </div>

        <div className="se-setup-preview">
          <strong>🧠 Luật nhanh:</strong> Mỗi người khởi đầu với{' '}
          <strong>{state.players.length >= 6 ? '3' : '4'} Hội chứng tâm lý</strong>. Uống Thuốc hoặc
          dùng Trị Liệu để chữa hết tất cả trước để thắng — nhưng cẩn thận đối thủ lợi dụng{' '}
          <strong>☣️ Tác dụng phụ</strong> của thuốc để gán thêm bệnh mới lên bạn!
        </div>

        <div className="se-players-section">
          <div className="se-section-head">
            <h2>Bệnh nhân ({state.players.length}/8 — cần tối thiểu 2)</h2>
            {isHost && state.players.length < 8 && (
              <button type="button" className="se-btn-ghost" onClick={() => void onAddBot()}>
                🤖 + Thêm Máy
              </button>
            )}
          </div>

          <div className="se-waiting-grid">
            {state.players.map((p, idx) => (
              <div
                key={p.id}
                className={`se-waiting-slot${p.id === state.viewerPlayerId ? ' is-me' : ''}`}
              >
                <span className="se-slot-num">#{idx + 1}</span>
                <span className="se-slot-name">
                  {p.isBot ? '🤖 ' : p.isHost ? '👑 ' : '💊 '}
                  {p.displayName}
                  {p.id === state.viewerPlayerId ? ' (Bạn)' : ''}
                </span>
                {isHost && p.isBot && (
                  <button
                    type="button"
                    className="se-remove-bot-btn"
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

        {errorMessage && <div className="se-error-banner">⚠️ {errorMessage}</div>}

        <footer className="se-waiting-footer">
          {isHost ? (
            <button
              type="button"
              className="se-btn-primary"
              disabled={!canStart}
              onClick={() => void onStartGame()}
            >
              {canStart
                ? `💊 Bắt đầu Side Effects (${state.players.length} người)`
                : 'Cần ít nhất 2 người (hoặc bấm + Thêm Máy)'}
            </button>
          ) : (
            <div className="se-wait-hint">⏳ Đang chờ chủ phòng bắt đầu ván đấu...</div>
          )}
        </footer>
      </div>

      {showRules && <RulesModal initialGame="side-effects" onClose={() => setShowRules(false)} />}
    </div>
  );
}

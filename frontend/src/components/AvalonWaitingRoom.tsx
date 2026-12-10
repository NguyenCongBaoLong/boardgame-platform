import { useState } from 'react';
import { RulesModal } from './RulesModal';
import type { AvalonPlayerViewState } from '../types/avalon';
import '../avalon.css';

interface AvalonWaitingRoomProps {
  state: AvalonPlayerViewState;
  signalRConnected: boolean;
  errorMessage: string | null;
  onStartGame: () => Promise<void>;
  onAddBot: () => Promise<void>;
  onRemoveBot: (botId: string) => Promise<void>;
  onLeaveRoom: () => void;
}

const ROLE_PREVIEW: Record<number, string> = {
  5: '3 Thiện (Merlin, Percival, Cận Vệ) vs 2 Ác (Sát Thủ, Morgana)',
  6: '4 Thiện (Merlin, Percival, 2 Cận Vệ) vs 2 Ác (Sát Thủ, Morgana)',
  7: '4 Thiện (Merlin, Percival, 2 Cận Vệ) vs 3 Ác (Sát Thủ, Morgana, Mordred)',
  8: '5 Thiện (Merlin, Percival, 3 Cận Vệ) vs 3 Ác (Sát Thủ, Morgana, Mordred)',
  9: '6 Thiện (Merlin, Percival, 4 Cận Vệ) vs 3 Ác (Sát Thủ, Morgana, Mordred)',
  10: '6 Thiện (Merlin, Percival, 4 Cận Vệ) vs 4 Ác (Sát Thủ, Morgana, Mordred, Oberon)',
};

export function AvalonWaitingRoom({
  state,
  signalRConnected,
  errorMessage,
  onStartGame,
  onAddBot,
  onRemoveBot,
  onLeaveRoom,
}: AvalonWaitingRoomProps) {
  const [copied, setCopied] = useState(false);
  const [showRules, setShowRules] = useState(false);

  const me = state.players.find((p) => p.id === state.viewerPlayerId);
  const isHost = Boolean(me?.isHost);
  const canStart = isHost && state.players.length >= 5 && state.players.length <= 10;

  const handleCopyCode = async () => {
    try {
      await navigator.clipboard.writeText(state.roomCode);
      setCopied(true);
      window.setTimeout(() => setCopied(false), 1800);
    } catch {
      // Ignore clipboard failure
    }
  };

  const previewCount = Math.max(5, Math.min(10, state.players.length));

  return (
    <div className="av-screen">
      <div className="av-waiting-card">
        <header className="av-waiting-header">
          <div>
            <div className="av-eyebrow">THE RESISTANCE • CAMELOT</div>
            <h1>🏰 AVALON — PHÒNG CHỜ</h1>
          </div>
          <div className="av-header-actions">
            <span className={`av-conn-pill${signalRConnected ? ' ok' : ''}`}>
              {signalRConnected ? '● Đã kết nối' : '○ Đang nối...'}
            </span>
            <button type="button" className="av-btn-ghost" onClick={() => setShowRules(true)}>
              📖 Luật chơi
            </button>
            <button type="button" className="av-btn-ghost danger" onClick={onLeaveRoom}>
              🚪 Rời phòng
            </button>
          </div>
        </header>

        <div className="av-code-banner">
          <div>
            <span className="av-code-label">MÃ PHÒNG AVALON</span>
            <strong className="av-code-value">{state.roomCode}</strong>
          </div>
          <button type="button" className="av-btn-gold" onClick={() => void handleCopyCode()}>
            {copied ? '✅ Đã sao chép!' : '📋 Sao chép mã'}
          </button>
        </div>

        <div className="av-setup-preview">
          <strong>⚖️ Bộ vai trò ({previewCount} người):</strong>{' '}
          <span>{ROLE_PREVIEW[previewCount]}</span>
        </div>

        <div className="av-players-section">
          <div className="av-section-head">
            <h2>Hiệp sĩ tại bàn tròn ({state.players.length}/10 — cần tối thiểu 5)</h2>
            {isHost && state.players.length < 10 && (
              <button type="button" className="av-btn-ghost" onClick={() => void onAddBot()}>
                🤖 + Thêm Máy
              </button>
            )}
          </div>

          <div className="av-waiting-grid">
            {state.players.map((p, idx) => (
              <div key={p.id} className={`av-waiting-slot${p.id === state.viewerPlayerId ? ' is-me' : ''}`}>
                <span className="av-slot-num">#{idx + 1}</span>
                <span className="av-slot-name">
                  {p.isBot ? '🤖 ' : p.isHost ? '👑 ' : '🛡️ '}
                  {p.displayName}
                  {p.id === state.viewerPlayerId ? ' (Bạn)' : ''}
                </span>
                {isHost && p.isBot && (
                  <button
                    type="button"
                    className="av-remove-bot-btn"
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

        {errorMessage && <div className="av-error-banner">⚠️ {errorMessage}</div>}

        <footer className="av-waiting-footer">
          {isHost ? (
            <button
              type="button"
              className="av-btn-primary"
              disabled={!canStart}
              onClick={() => void onStartGame()}
            >
              {canStart
                ? `⚔️ Bắt đầu Avalon (${state.players.length} người)`
                : `Cần thêm ${5 - state.players.length} người nữa (hoặc bấm + Thêm Máy)`}
            </button>
          ) : (
            <div className="av-wait-hint">⏳ Đang chờ chủ phòng bắt đầu ván đấu...</div>
          )}
        </footer>
      </div>

      {showRules && <RulesModal initialGame="avalon" onClose={() => setShowRules(false)} />}
    </div>
  );
}

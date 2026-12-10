import { useState } from 'react';
import type { NanaPlayerViewState } from '../types/nana';
import { RulesModal } from './RulesModal';
import '../nana.css';

interface NanaWaitingRoomProps {
  state: NanaPlayerViewState;
  signalRConnected: boolean;
  errorMessage: string | null;
  onStartGame: () => Promise<void>;
  onAddBot: () => Promise<void>;
  onRemoveBot: (botPlayerId: string) => Promise<void>;
  onLeaveRoom: () => Promise<void>;
}

export function NanaWaitingRoom({
  state,
  signalRConnected,
  errorMessage,
  onStartGame,
  onAddBot,
  onRemoveBot,
  onLeaveRoom,
}: NanaWaitingRoomProps) {
  const [copied, setCopied] = useState(false);
  const [starting, setStarting] = useState(false);
  const [showRules, setShowRules] = useState(false);

  const me = state.players.find((p) => p.playerId === state.viewerPlayerId);
  const isHost = Boolean(me?.isHost);
  const canStart =
    isHost && state.players.length >= 3 && state.players.length <= 6 && signalRConnected && !starting;

  const handleCopy = async () => {
    try {
      await navigator.clipboard.writeText(state.roomCode);
      setCopied(true);
      setTimeout(() => setCopied(false), 1800);
    } catch {
      // Ignore
    }
  };

  const handleStart = async () => {
    setStarting(true);
    try {
      await onStartGame();
    } finally {
      setStarting(false);
    }
  };

  return (
    <main className="lobby-page na-theme-bg">
      <section className="lobby-card">
        <header className="waiting-header">
          <div>
            <p className="eyebrow">Phòng chờ — 🍀 Nana (Trio)</p>
            <h1>
              Mã phòng: <span className="room-code-badge">{state.roomCode}</span>
            </h1>
          </div>
          <div className="waiting-header-actions">
            <button type="button" className="secondary-button" onClick={() => setShowRules(true)}>
              📖 Luật chơi
            </button>
            <button type="button" className="secondary-button" onClick={() => void handleCopy()}>
              {copied ? 'Đã copy!' : 'Copy mã'}
            </button>
            <button type="button" className="ghost-button" onClick={() => void onLeaveRoom()}>
              Rời phòng
            </button>
          </div>
        </header>

        <div className="connection-strip">
          <span className={`status-badge ${signalRConnected ? 'status-connected' : 'status-error'}`}>
            <span className="status-dot" aria-hidden="true" />
            {signalRConnected ? 'SignalR Nana đã kết nối' : 'Đang kết nối lại...'}
          </span>
          <span className="version-tag">
            Người chơi: {state.players.length}/6 (tối thiểu 3) · v{state.stateVersion}
          </span>
        </div>

        {errorMessage && (
          <div className="alert-error" role="alert">
            {errorMessage}
          </div>
        )}

        <section className="player-list-panel">
          <div className="waiting-list-header">
            <h2>Danh sách người chơi</h2>
            {isHost && state.players.length < 6 && (
              <button
                type="button"
                className="secondary-button"
                disabled={!signalRConnected || starting}
                onClick={() => void onAddBot()}
              >
                🤖 + Thêm máy
              </button>
            )}
          </div>
          <ul className="waiting-player-list">
            {state.players.map((player) => (
              <li key={player.playerId} className="waiting-player-item">
                <div className="waiting-player-name">
                  <span className={`presence-dot ${player.isConnected ? 'online' : 'offline'}`} />
                  <strong>{player.displayName}</strong>
                  {player.playerId === state.viewerPlayerId && <span className="pill">Bạn</span>}
                  {player.isHost && <span className="pill pill-host">Chủ phòng</span>}
                  {player.isBot && <span className="pill pill-bot">🤖 Máy</span>}
                </div>
                <div className="waiting-player-right">
                  <span className="player-ready-text">
                    {player.isBot ? 'Tự động' : player.isConnected ? 'Sẵn sàng' : 'Đang kết nối lại'}
                  </span>
                  {isHost && player.isBot && (
                    <button
                      type="button"
                      className="ghost-button remove-bot-btn"
                      title="Xóa máy"
                      onClick={() => void onRemoveBot(player.playerId)}
                    >
                      ✕
                    </button>
                  )}
                </div>
              </li>
            ))}
          </ul>
        </section>

        <footer className="waiting-footer">
          {isHost ? (
            <button
              type="button"
              className="primary-button start-button"
              disabled={!canStart}
              onClick={() => void handleStart()}
            >
              {starting
                ? 'Đang chia bài...'
                : state.players.length < 3
                  ? `Cần đủ 3 người (hiện có ${state.players.length}/3 — bấm + Thêm máy)`
                  : '🍀 Bắt đầu ván Nana (Trio)!'}
            </button>
          ) : (
            <p className="waiting-hint">Đang chờ chủ phòng bắt đầu ván Nana...</p>
          )}
        </footer>
      </section>

      {showRules && <RulesModal initialGame="nana" onClose={() => setShowRules(false)} />}
    </main>
  );
}

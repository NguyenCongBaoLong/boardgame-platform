import { useState } from 'react';
import type { PlayerViewState } from '../types/game';
import { RulesModal } from './RulesModal';

interface WaitingRoomProps {
  state: PlayerViewState;
  signalRConnected: boolean;
  errorMessage: string | null;
  onStartGame: () => Promise<void>;
  onAddBot: () => Promise<void>;
  onRemoveBot: (botPlayerId: string) => Promise<void>;
  onLeaveRoom: () => Promise<void>;
}

export function WaitingRoom({
  state,
  signalRConnected,
  errorMessage,
  onStartGame,
  onAddBot,
  onRemoveBot,
  onLeaveRoom,
}: WaitingRoomProps) {
  const [copied, setCopied] = useState(false);
  const [starting, setStarting] = useState(false);
  const [showRules, setShowRules] = useState(false);

  const me = state.players.find((p) => p.playerId === state.viewerPlayerId);
  const isHost = Boolean(me?.isHost);
  const canStart = isHost && state.players.length >= 2 && signalRConnected && !starting;

  const handleCopy = async () => {
    try {
      await navigator.clipboard.writeText(state.roomCode);
      setCopied(true);
      setTimeout(() => setCopied(false), 1800);
    } catch {
      // Clipboard API may be unavailable on non-HTTPS origins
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
    <main className="lobby-page">
      <section className="lobby-card">
        <header className="waiting-header">
          <div>
            <p className="eyebrow">Phòng chờ — Exploding Kittens</p>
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
            {signalRConnected ? 'SignalR đã kết nối' : 'Đang kết nối lại SignalR...'}
          </span>
          <span className="version-tag">
            Người chơi: {state.players.length}/5 · v{state.stateVersion}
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
            {isHost && state.players.length < 5 && (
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
                  <span
                    className={`presence-dot ${player.isConnected ? 'online' : 'offline'}`}
                    title={player.isConnected ? 'Đang trực tuyến' : 'Mất kết nối'}
                  />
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
            <>
              <button
                type="button"
                className="primary-button start-button"
                disabled={!canStart}
                onClick={() => void handleStart()}
              >
                {starting
                  ? 'Đang chia bài...'
                  : state.players.length < 2
                    ? 'Cần ít nhất 2 người chơi để bắt đầu'
                    : 'Bắt đầu ván Mèo Nổ'}
              </button>
            </>
          ) : (
            <p className="waiting-hint">Đang chờ chủ phòng bắt đầu ván chơi...</p>
          )}
        </footer>
      </section>

      {showRules && (
        <RulesModal initialGame="exploding-kittens" onClose={() => setShowRules(false)} />
      )}
    </main>
  );
}

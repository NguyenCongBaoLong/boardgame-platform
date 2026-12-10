import { useCallback, useEffect, useRef, useState, type FormEvent } from 'react';
import { checkBackendHealth, getApiBaseUrl, type HealthCheckResult } from '../services/healthApi';
import type { GameKind } from '../services/roomApi';
import { RulesModal } from './RulesModal';

type ConnectionStatus = 'checking' | 'connected' | 'error';

interface LobbyScreenProps {
  busy: boolean;
  errorMessage: string | null;
  onCreateRoom: (displayName: string, gameType: GameKind) => Promise<void>;
  onJoinRoom: (roomCode: string, displayName: string, gameType: GameKind) => Promise<void>;
}

export function LobbyScreen({
  busy,
  errorMessage,
  onCreateRoom,
  onJoinRoom,
}: LobbyScreenProps) {
  const [status, setStatus] = useState<ConnectionStatus>('checking');
  const [healthResult, setHealthResult] = useState<HealthCheckResult | null>(null);
  const [healthError, setHealthError] = useState<string | null>(null);
  const [displayName, setDisplayName] = useState('');
  const [roomCode, setRoomCode] = useState('');
  const [selectedGame, setSelectedGame] = useState<GameKind>('exploding-kittens');
  const [showRules, setShowRules] = useState(false);
  const abortRef = useRef<AbortController | null>(null);

  const runHealthCheck = useCallback(async () => {
    abortRef.current?.abort();
    const controller = new AbortController();
    abortRef.current = controller;

    setStatus('checking');
    setHealthError(null);

    try {
      const result = await checkBackendHealth(controller.signal);
      setHealthResult(result);
      setStatus('connected');
    } catch (error) {
      if (controller.signal.aborted) {
        return;
      }
      setHealthResult(null);
      setHealthError(error instanceof Error ? error.message : 'Không thể kết nối tới backend.');
      setStatus('error');
    }
  }, []);

  useEffect(() => {
    void runHealthCheck();
    return () => {
      abortRef.current?.abort();
    };
  }, [runHealthCheck]);

  const handleCreate = async (e: FormEvent) => {
    e.preventDefault();
    if (!displayName.trim() || busy) return;
    await onCreateRoom(displayName.trim(), selectedGame);
  };

  const handleJoin = async (e: FormEvent) => {
    e.preventDefault();
    if (!displayName.trim() || !roomCode.trim() || busy) return;
    await onJoinRoom(roomCode.trim().toUpperCase(), displayName.trim(), selectedGame);
  };

  const statusLabel =
    status === 'checking'
      ? 'Đang kiểm tra kết nối...'
      : status === 'connected'
        ? 'Đã kết nối Backend'
        : 'Mất kết nối Backend';

  return (
    <main className="lobby-page">
      <section className="lobby-card">
        <header className="lobby-header">
          <p className="eyebrow">Board Game Platform</p>
          <h1>🎲 Chọn trò chơi & Vào phòng</h1>
          <p className="subtitle">
            Chơi bài trực tuyến thời gian thực cùng bạn bè trên điện thoại và máy tính.
          </p>
        </header>

        <div className="game-selector-grid" role="radiogroup" aria-label="Chọn trò chơi">
          <button
            type="button"
            className={`game-choice-card${selectedGame === 'exploding-kittens' ? ' is-active' : ''}`}
            onClick={() => setSelectedGame('exploding-kittens')}
            aria-pressed={selectedGame === 'exploding-kittens'}
          >
            <span className="game-choice-title">💣 Exploding Kittens</span>
            <span className="game-choice-meta">Mèo Nổ · 2–5 người chơi</span>
          </button>

          <button
            type="button"
            className={`game-choice-card${selectedGame === 'bang' ? ' is-active' : ''}`}
            onClick={() => setSelectedGame('bang')}
            aria-pressed={selectedGame === 'bang'}
          >
            <span className="game-choice-title">🤠 BANG!</span>
            <span className="game-choice-meta">Miền Tây · 4–7 người · 8 nhân vật</span>
          </button>

          <button
            type="button"
            className={`game-choice-card${selectedGame === 'uno' ? ' is-active' : ''}`}
            onClick={() => setSelectedGame('uno')}
            aria-pressed={selectedGame === 'uno'}
          >
            <span className="game-choice-title">🎨 UNO!</span>
            <span className="game-choice-meta">Kinh điển · 2–8 người · Có máy AI</span>
          </button>

          <button
            type="button"
            className={`game-choice-card${selectedGame === 'ninja' ? ' is-active' : ''}`}
            onClick={() => setSelectedGame('ninja')}
            aria-pressed={selectedGame === 'ninja'}
          >
            <span className="game-choice-title">🥷 Night of the Ninja</span>
            <span className="game-choice-meta">Ẩn vai Draft · 4–11 người · Có máy AI</span>
          </button>

          <button
            type="button"
            className={`game-choice-card${selectedGame === 'nana' ? ' is-active' : ''}`}
            onClick={() => setSelectedGame('nana')}
            aria-pressed={selectedGame === 'nana'}
          >
            <span className="game-choice-title">🍀 Nana (Trio)</span>
            <span className="game-choice-meta">Trí nhớ & Suy luận · 3–6 người · Có máy AI</span>
          </button>

          <button
            type="button"
            className={`game-choice-card${selectedGame === 'avalon' ? ' is-active' : ''}`}
            onClick={() => setSelectedGame('avalon')}
            aria-pressed={selectedGame === 'avalon'}
          >
            <span className="game-choice-title">🏰 Avalon</span>
            <span className="game-choice-meta">Ẩn vai Camelot · 5–10 người · Có máy AI</span>
          </button>

          <button
            type="button"
            className={`game-choice-card${selectedGame === 'splendor' ? ' is-active' : ''}`}
            onClick={() => setSelectedGame('splendor')}
            aria-pressed={selectedGame === 'splendor'}
          >
            <span className="game-choice-title">💎 Splendor</span>
            <span className="game-choice-meta">Đá quý chiến thuật · 2–4 người · Có máy AI</span>
          </button>

          <button
            type="button"
            className={`game-choice-card${selectedGame === 'skull' ? ' is-active' : ''}`}
            onClick={() => setSelectedGame('skull')}
            aria-pressed={selectedGame === 'skull'}
          >
            <span className="game-choice-title">💀 Skull</span>
            <span className="game-choice-meta">Lừa gạt &amp; Cược · 3–6 người · Có máy AI</span>
          </button>

          <button
            type="button"
            className={`game-choice-card${selectedGame === 'side-effects' ? ' is-active' : ''}`}
            onClick={() => setSelectedGame('side-effects')}
            aria-pressed={selectedGame === 'side-effects'}
          >
            <span className="game-choice-title">💊 Side Effects</span>
            <span className="game-choice-meta">Thuốc &amp; Tác dụng phụ · 2–8 người · Có máy AI</span>
          </button>
        </div>

        <button
          type="button"
          className="secondary-button rules-open-wide"
          onClick={() => setShowRules(true)}
        >
          📖 Xem luật chơi{' '}
          {selectedGame === 'bang'
            ? 'BANG!'
            : selectedGame === 'uno'
              ? 'UNO!'
              : selectedGame === 'ninja'
                ? 'Night of the Ninja'
                : selectedGame === 'nana'
                  ? 'Nana (Trio)'
                  : selectedGame === 'avalon'
                    ? 'Avalon'
                    : selectedGame === 'splendor'
                      ? 'Splendor'
                      : selectedGame === 'skull'
                        ? 'Skull'
                        : selectedGame === 'side-effects'
                          ? 'Side Effects'
                          : 'Mèo Nổ'}
        </button>

        <section className="health-panel" aria-live="polite">
          <div className="health-row">
            <span className={`status-badge status-${status}`}>
              <span className="status-dot" aria-hidden="true" />
              {statusLabel}
            </span>

            <button
              type="button"
              className="secondary-button"
              onClick={() => void runHealthCheck()}
              disabled={status === 'checking'}
            >
              {status === 'checking' ? 'Đang ping...' : 'Kiểm tra kết nối'}
            </button>
          </div>

          <dl className="health-details">
            <div>
              <dt>API Base URL</dt>
              <dd>
                <code>{getApiBaseUrl()}</code>
              </dd>
            </div>

            {status === 'connected' && healthResult && (
              <>
                <div>
                  <dt>Độ trễ</dt>
                  <dd>{healthResult.latencyMs} ms</dd>
                </div>
                <div>
                  <dt>Server UTC</dt>
                  <dd>{new Date(healthResult.data.timestampUtc).toLocaleTimeString('vi-VN')}</dd>
                </div>
              </>
            )}

            {status === 'error' && healthError && (
              <div className="error-row">
                <dt>Chi tiết lỗi</dt>
                <dd>{healthError}</dd>
              </div>
            )}
          </dl>
        </section>

        {errorMessage && (
          <div className="alert-error" role="alert">
            {errorMessage}
          </div>
        )}

        <div className="lobby-forms">
          <label className="field-label">
            Tên hiển thị của bạn
            <input
              type="text"
              className="text-input"
              placeholder="Ví dụ: Minh, Linh, Mèo Con..."
              maxLength={24}
              value={displayName}
              onChange={(e) => setDisplayName(e.target.value)}
              disabled={busy}
            />
          </label>

          <div className="lobby-actions-grid">
            <form className="action-box" onSubmit={handleCreate}>
              <h2>Tạo phòng mới</h2>
              <p>Làm chủ phòng và mời bạn bè vào bằng mã 6 ký tự.</p>
              <button
                type="submit"
                className="primary-button"
                disabled={busy || !displayName.trim()}
              >
                {busy ? 'Đang xử lý...' : 'Tạo phòng'}
              </button>
            </form>

            <form className="action-box" onSubmit={handleJoin}>
              <h2>Vào phòng có sẵn</h2>
              <input
                type="text"
                className="text-input code-input"
                placeholder="Nhập mã phòng (VD: ABC123)"
                maxLength={8}
                value={roomCode}
                onChange={(e) => setRoomCode(e.target.value.toUpperCase())}
                disabled={busy}
              />
              <button
                type="submit"
                className="primary-button"
                disabled={busy || !displayName.trim() || !roomCode.trim()}
              >
                {busy ? 'Đang vào...' : 'Vào phòng'}
              </button>
            </form>
          </div>
        </div>
      </section>

      {showRules && (
        <RulesModal initialGame={selectedGame} onClose={() => setShowRules(false)} />
      )}
    </main>
  );
}

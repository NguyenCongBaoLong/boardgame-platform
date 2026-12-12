import { useCallback, useEffect, useState, type FormEvent } from 'react';
import { checkBackendHealth, getApiBaseUrl, type HealthCheckResult } from '../services/healthApi';
import { loadUserPrefs, saveUserPrefs } from '../services/partyApi';
import { RulesModal } from './RulesModal';

type ConnectionStatus = 'checking' | 'connected' | 'error';

interface LobbyScreenProps {
  busy: boolean;
  errorMessage: string | null;
  onCreateParty: (displayName: string) => Promise<void>;
  onJoinParty: (roomCode: string, displayName: string) => Promise<void>;
}

export function LobbyScreen({
  busy,
  errorMessage,
  onCreateParty,
  onJoinParty,
}: LobbyScreenProps) {
  const [status, setStatus] = useState<ConnectionStatus>('checking');
  const [healthResult, setHealthResult] = useState<HealthCheckResult | null>(null);
  const [healthError, setHealthError] = useState<string | null>(null);

  const [initialPrefs] = useState(() => loadUserPrefs());
  const [displayName, setDisplayName] = useState(initialPrefs.displayName);
  const [roomCode, setRoomCode] = useState(initialPrefs.lastRoomCode);
  const [showRules, setShowRules] = useState(false);

  const runHealthCheck = useCallback(async () => {
    setStatus('checking');
    setHealthError(null);
    try {
      const result = await checkBackendHealth();
      setHealthResult(result);
      setStatus('connected');
    } catch (error) {
      setHealthResult(null);
      setStatus('error');
      setHealthError(
        error instanceof Error ? error.message : 'Không thể kết nối tới backend.'
      );
    }
  }, []);

  useEffect(() => {
    void runHealthCheck();
  }, [runHealthCheck]);

  const handleCreate = (event: FormEvent) => {
    event.preventDefault();
    const trimmed = displayName.trim();
    if (!trimmed || busy) return;
    saveUserPrefs({ displayName: trimmed });
    void onCreateParty(trimmed);
  };

  const handleJoin = (event: FormEvent) => {
    event.preventDefault();
    const trimmed = displayName.trim();
    const code = roomCode.trim().toUpperCase();
    if (!trimmed || !code || busy) return;
    saveUserPrefs({ displayName: trimmed, lastRoomCode: code });
    void onJoinParty(code, trimmed);
  };

  const statusLabel =
    status === 'checking'
      ? 'Đang đánh thức server...'
      : status === 'connected'
        ? 'Backend sẵn sàng'
        : 'Chưa kết nối được Backend';

  return (
    <main className="lobby-page">
      <section className="lobby-card">
        <header className="lobby-header">
          <p className="eyebrow">Board Game Platform · 13 Trò Chơi</p>
          <h1>🎲 Tạo phòng &amp; Chơi cùng bạn bè</h1>
          <p className="subtitle">
            Tạo 1 phòng chung rồi thoải mái chọn game, thêm máy, bật mic nói chuyện — bạn bè chỉ
            cần nhập mã là vào thẳng phòng!
          </p>
        </header>

        <section className="health-panel" aria-live="polite">
          <div className="health-row">
            <span className={`status-badge status-${status}`}>
              <span className="status-dot" aria-hidden="true" />
              {statusLabel}
            </span>

            <div style={{ display: 'flex', gap: '8px', flexWrap: 'wrap' }}>
              <button
                type="button"
                className="secondary-button"
                onClick={() => setShowRules(true)}
              >
                📖 Luật 13 trò chơi
              </button>
              <button
                type="button"
                className="secondary-button"
                onClick={() => void runHealthCheck()}
                disabled={status === 'checking'}
              >
                {status === 'checking' ? 'Đang ping...' : 'Kiểm tra kết nối'}
              </button>
            </div>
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
              placeholder="Ví dụ: Minh, Linh, Bảo Long..."
              maxLength={24}
              value={displayName}
              onChange={(e) => {
                setDisplayName(e.target.value);
                saveUserPrefs({ displayName: e.target.value });
              }}
              disabled={busy}
            />
          </label>

          <div className="lobby-actions-grid">
            <form className="action-box" onSubmit={handleCreate}>
              <h2>✨ Tạo phòng mới</h2>
              <p>Tạo phòng chung trước, sau đó chọn game, thêm máy và mời bạn bè vào.</p>
              <button
                type="submit"
                className="primary-button"
                disabled={busy || !displayName.trim()}
              >
                {busy ? 'Đang tạo phòng...' : 'Tạo phòng ngay'}
              </button>
            </form>

            <form className="action-box" onSubmit={handleJoin}>
              <h2>🔑 Vào phòng bằng mã</h2>
              <p>Chỉ cần nhập mã phòng — hệ thống tự đưa bạn vào đúng sảnh hoặc ván đang chơi!</p>
              <input
                type="text"
                className="text-input code-input"
                placeholder="Nhập mã phòng (VD: K7M9P)"
                maxLength={8}
                value={roomCode}
                onChange={(e) => setRoomCode(e.target.value.toUpperCase())}
                disabled={busy}
              />
              {initialPrefs.lastRoomCode && (
                <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', gap: '8px', fontSize: '0.82rem', opacity: 0.85, marginTop: '-2px' }}>
                  <span>🕒 Phòng gần nhất: <strong>{initialPrefs.lastRoomCode}</strong></span>
                  {roomCode !== initialPrefs.lastRoomCode && (
                    <button
                      type="button"
                      className="secondary-button"
                      style={{ padding: '2px 8px', fontSize: '0.78rem' }}
                      onClick={() => setRoomCode(initialPrefs.lastRoomCode)}
                    >
                      Điền lại
                    </button>
                  )}
                </div>
              )}
              <button
                type="submit"
                className="primary-button"
                disabled={busy || !displayName.trim() || !roomCode.trim()}
              >
                {busy ? 'Đang vào phòng...' : 'Vào phòng'}
              </button>
            </form>
          </div>
        </div>
      </section>

      {showRules && <RulesModal initialGame="exploding-kittens" onClose={() => setShowRules(false)} />}
    </main>
  );
}

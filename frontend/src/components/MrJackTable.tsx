import { useEffect, useState } from 'react';
import type { MrJackPlayerViewState } from '../types/mrJack';
import { RulesModal } from './RulesModal';
import '../mrJack.css';

interface MrJackTableProps {
  state: MrJackPlayerViewState;
  signalRConnected: boolean;
  errorMessage: string | null;
  onMoveCharacter: (charId: string, targetRow: number, targetCol: number) => Promise<void>;
  onToggleLamp: (row: number, col: number) => Promise<void>;
  onSkipLewisLamp: () => Promise<void>;
  onAccuseCharacter: (suspectCharId: string) => Promise<void>;
  onRestartGame: () => Promise<void>;
  onLeaveRoom: () => void;
}

export function MrJackTable({
  state,
  signalRConnected,
  errorMessage,
  onMoveCharacter,
  onToggleLamp,
  onSkipLewisLamp,
  onAccuseCharacter,
  onRestartGame,
  onLeaveRoom,
}: MrJackTableProps) {
  const [selectedCharId, setSelectedCharId] = useState<string | null>(null);
  const [accuseMode, setAccuseMode] = useState(false);
  const [showRules, setShowRules] = useState(false);
  const [showLog, setShowLog] = useState(false);

  const me = state.players.find((p) => p.id === state.viewerPlayerId);
  const isHost = Boolean(me?.isHost);
  const buildings = new Set(state.buildings);
  const lamps = new Set(state.lamps);
  const subways = new Set(state.subways);
  const piers = new Set(state.piers);
  const availableSet = new Set(state.availableCharIdsThisRound);
  const secretJack = state.characters.find((c) => c.id === state.secretJackCharacterId);

  useEffect(() => {
    setSelectedCharId(null);
    setAccuseMode(false);
  }, [state.roundNumber, state.turnInRound, state.phase]);

  const handleCellClick = (r: number, c: number) => {
    if (!state.isMyTurn) return;

    if (state.pendingLewisLampToggle) {
      void onToggleLamp(r, c);
      return;
    }

    const chHere = state.characters.find((x) => x.row === r && x.col === c);

    if (accuseMode && chHere && state.mySide === 'Detective') {
      void onAccuseCharacter(chHere.id);
      return;
    }

    if (chHere) {
      if (availableSet.has(chHere.id)) {
        setSelectedCharId((prev) => (prev === chHere.id ? null : chHere.id));
      }
      return;
    }

    if (selectedCharId) {
      void onMoveCharacter(selectedCharId, r, c);
    }
  };

  return (
    <div className="mj-screen">
      <header className="mj-topbar">
        <div className="mj-top-left">
          <span className="mj-brand">🕵️ MR. JACK IN NY</span>
          <span className="mj-pill">Phòng: {state.roomCode}</span>
          <span className="mj-pill">Vòng {state.roundNumber}/{state.maxRounds}</span>
          <span className={`mj-pill${signalRConnected ? ' ok' : ''}`}>{signalRConnected ? '● Live' : '○ Mất nối'}</span>
        </div>
        <div className="mj-top-right">
          <button type="button" className="mj-btn-ghost" onClick={() => setShowLog((v) => !v)}>📜 Nhật ký</button>
          <button type="button" className="mj-btn-ghost" onClick={() => setShowRules(true)}>📖 Luật</button>
          <button type="button" className="mj-btn-ghost danger" onClick={onLeaveRoom}>🚪 Thoát</button>
        </div>
      </header>

      <main className="mj-main">
        <section className="mj-role-strip">
          <div className="mj-role-box">
            <strong>
              {state.mySide === 'Detective'
                ? '🕵️ Bạn là THÁM TỬ — Tìm và Kết tội đúng Mr. Jack trước hết 8 vòng!'
                : '🎩 Bạn là MR. JACK — Ẩn mình khỏi ánh đèn, lên tàu (⛵) khi trong bóng tối hoặc sống sót hết 8 vòng!'}
            </strong>
            {secretJack && (
              <span className="mj-secret-pill">
                🎭 Thân phận bí mật của Mr. Jack: <strong>{secretJack.icon} {secretJack.name}</strong>
              </span>
            )}
          </div>
          {state.lastWitnessSawJack !== null && (
            <div className={`mj-witness-pill ${state.lastWitnessSawJack ? 'visible' : 'dark'}`}>
              {state.lastWitnessSawJack
                ? '💡 Nhân chứng vòng trước: NHÌN THẤY Mr. Jack!'
                : '🌑 Nhân chứng vòng trước: Mr. Jack TRONG BÓNG TỐI!'}
            </div>
          )}
        </section>

        {errorMessage && <div className="mj-error">⚠️ {errorMessage}</div>}

        <section className="mj-phase-bar">
          {state.phase === 'GameOver' ? (
            <div className="mj-gameover">
              <strong>{state.winReason}</strong>
              {isHost && (
                <button type="button" className="mj-btn-gold" onClick={() => void onRestartGame()}>
                  🔄 Chơi ván mới
                </button>
              )}
            </div>
          ) : (
            <div className="mj-turn-row">
              <span>
                {state.isMyTurn
                  ? state.pendingLewisLampToggle
                    ? '💡 KỸ NĂNG LEWIS: Chạm 1 ô đèn 💡 để TẮT hoặc 1 ô trống để BẬT đèn đường!'
                    : accuseMode
                      ? '🎯 CHẾ ĐỘ KẾT TỘI: Chạm trực tiếp vào nhân vật nghi phạm trên bản đồ để bắt!'
                      : '✨ Lượt của bạn! Chọn 1 nhân vật còn sáng bên dưới rồi chạm ô đích (hoặc đi tàu 🚇 → 🚇).'
                  : `⏳ Đang chờ ${state.activeTurnSide === 'Detective' ? '🕵️ Thám Tử' : '🎩 Mr. Jack'} đi lượt...`}
              </span>
              {state.isMyTurn && state.pendingLewisLampToggle && (
                <button
                  type="button"
                  className="mj-btn-ghost"
                  onClick={() => void onSkipLewisLamp()}
                >
                  ⏭️ Bỏ qua đèn
                </button>
              )}
              {state.isMyTurn && !state.pendingLewisLampToggle && state.mySide === 'Detective' && (
                <button
                  type="button"
                  className={accuseMode ? 'mj-btn-ghost danger' : 'mj-btn-gold'}
                  onClick={() => setAccuseMode((v) => !v)}
                >
                  {accuseMode ? '✕ Hủy Kết tội' : '🔍 Kết tội Mr. Jack!'}
                </button>
              )}
            </div>
          )}
        </section>

        {/* Available Characters this Round */}
        <section className="mj-pool-row">
          {state.characters.map((ch) => {
            const avail = availableSet.has(ch.id);
            const selected = selectedCharId === ch.id;
            return (
              <button
                key={ch.id}
                type="button"
                disabled={!state.isMyTurn || (!avail && !accuseMode)}
                className={[
                  'mj-char-chip',
                  avail ? 'avail' : 'used',
                  selected ? 'selected' : '',
                  ch.isClearedInnocent ? 'innocent' : '',
                ]
                  .filter(Boolean)
                  .join(' ')}
                onClick={() => {
                  if (accuseMode && state.mySide === 'Detective') {
                    void onAccuseCharacter(ch.id);
                  } else if (avail) {
                    setSelectedCharId((p) => (p === ch.id ? null : ch.id));
                  }
                }}
              >
                <span>{ch.icon} {ch.name}</span>
                <small>{ch.isClearedInnocent ? '✅ Vô tội' : avail ? `Đi ${ch.maxSteps} ô` : 'Đã đi'}</small>
              </button>
            );
          })}
        </section>

        {/* 7x9 Manhattan Map */}
        <section className="mj-board-wrap">
          <div className="mj-grid" style={{ gridTemplateColumns: `repeat(${state.cols}, minmax(0, 1fr))` }}>
            {Array.from({ length: state.rows }).map((_, r) =>
              Array.from({ length: state.cols }).map((__, c) => {
                const key = `${r},${c}`;
                const isBld = buildings.has(key);
                const isLamp = lamps.has(key);
                const isSub = subways.has(key);
                const isPier = piers.has(key);
                const isLit =
                  isLamp ||
                  lamps.has(`${r - 1},${c}`) ||
                  lamps.has(`${r + 1},${c}`) ||
                  lamps.has(`${r},${c - 1}`) ||
                  lamps.has(`${r},${c + 1}`);
                const ch = state.characters.find((x) => x.row === r && x.col === c);
                const isSelected = ch && ch.id === selectedCharId;
                return (
                  <button
                    key={key}
                    type="button"
                    className={[
                      'mj-cell',
                      isLit && !isBld ? 'lit' : '',
                      isBld ? 'building' : '',
                      isLamp ? 'lamp' : '',
                      isSub ? 'subway' : '',
                      isPier ? 'pier' : '',
                      isSelected ? 'selected' : '',
                    ]
                      .filter(Boolean)
                      .join(' ')}
                    onClick={() => handleCellClick(r, c)}
                  >
                    {!ch && isBld && <span>🏢</span>}
                    {!ch && isLamp && <span>💡</span>}
                    {!ch && isSub && <span>🚇</span>}
                    {!ch && isPier && <span>⛵</span>}
                    {ch && (
                      <span className={`mj-token${ch.isClearedInnocent ? ' innocent' : ''}`}>
                        {ch.icon}
                        {ch.id === state.secretJackCharacterId && <small className="mj-jack-mark">★</small>}
                      </span>
                    )}
                  </button>
                );
              })
            )}
          </div>
          <div className="mj-legend">
            <span>💡 Đèn đường (chiếu sáng 4 ô kề)</span>
            <span>🚇 Tàu điện ngầm (dịch chuyển giữa các ga)</span>
            <span>⛵ Bến tàu (Mr. Jack thoát khi trong bóng tối từ Vòng 2+)</span>
          </div>
        </section>

        {showLog && (
          <section className="mj-log-box">
            <h4>📜 Nhật ký điều tra</h4>
            {[...state.actionLog].reverse().map((line, i) => (
              <div key={i} className="mj-log-line">{line}</div>
            ))}
          </section>
        )}
      </main>

      {showRules && <RulesModal initialGame="mr-jack" onClose={() => setShowRules(false)} />}
    </div>
  );
}

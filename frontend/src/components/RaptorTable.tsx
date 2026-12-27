import { useState } from 'react';
import { getRaptorCardPower, type RaptorPlayerViewState, type RaptorUnit } from '../types/raptor';
import { RulesModal } from './RulesModal';
import '../raptor.css';

interface RaptorTableProps {
  state: RaptorPlayerViewState;
  signalRConnected: boolean;
  errorMessage: string | null;
  onChooseCard: (cardNumber: number) => Promise<void>;
  onPerformAction: (actionType: string, unitId?: string | null, r?: number | null, c?: number | null) => Promise<void>;
  onEndActions: () => Promise<void>;
  onRestartGame: () => Promise<void>;
  onLeaveRoom: () => void;
}

export function RaptorTable({
  state,
  signalRConnected,
  errorMessage,
  onChooseCard,
  onPerformAction,
  onEndActions,
  onRestartGame,
  onLeaveRoom,
}: RaptorTableProps) {
  const [selectedUnitId, setSelectedUnitId] = useState<string | null>(null);
  const [showRules, setShowRules] = useState(false);
  const [showLog, setShowLog] = useState(false);

  const me = state.players.find((p) => p.id === state.viewerPlayerId);
  const isHost = Boolean(me?.isHost);
  const rocks = new Set(state.rocks);
  const fires = new Set(state.fires);
  const selectedUnit = state.units.find((u) => u.id === selectedUnitId) ?? null;

  const isMyUnit = (u: RaptorUnit) =>
    state.mySide === 'Raptors' ? u.kind === 'Mother' || u.kind === 'Baby' : u.kind === 'Scientist';

  const handleCellClick = (r: number, c: number) => {
    if (!state.isMyActionTurn) return;
    const unitHere = state.units.find((u) => u.row === r && u.col === c);
    const key = `${r},${c}`;

    if (unitHere) {
      if (isMyUnit(unitHere)) {
        setSelectedUnitId((prev) => (prev === unitHere.id ? null : unitHere.id));
        return;
      }
      // Clicking enemy unit while holding action turn: smart contextual attack!
      if (state.mySide === 'Raptors' && unitHere.kind === 'Scientist') {
        void onPerformAction('KillScientist', unitHere.id);
        return;
      }
      if (state.mySide === 'Scientists') {
        if (unitHere.kind === 'Mother' && selectedUnit?.kind === 'Scientist') {
          void onPerformAction('ShootMother', selectedUnit.id);
          return;
        }
        if (unitHere.kind === 'Baby') {
          void onPerformAction(unitHere.isSleeping ? 'CaptureBaby' : 'SleepBaby', unitHere.id);
          return;
        }
      }
      return;
    }

    if (fires.has(key) && state.mySide === 'Raptors') {
      void onPerformAction('ExtinguishFire', null, r, c);
      return;
    }

    if (selectedUnit && !rocks.has(key)) {
      void onPerformAction('Move', selectedUnit.id, r, c);
    }
  };

  return (
    <div className="rp-screen">
      <header className="rp-topbar">
        <div className="rp-top-left">
          <span className="rp-brand">🦖 RAPTOR</span>
          <span className="rp-pill">Phòng: {state.roomCode}</span>
          <span className="rp-pill">Vòng {state.roundNumber}</span>
          <span className={`rp-pill${signalRConnected ? ' ok' : ''}`}>
            {signalRConnected ? '● Live' : '○ Mất nối'}
          </span>
        </div>
        <div className="rp-top-right">
          <button type="button" className="rp-btn-ghost" onClick={() => setShowLog((v) => !v)}>
            📜 Nhật ký
          </button>
          <button type="button" className="rp-btn-ghost" onClick={() => setShowRules(true)}>
            📖 Luật
          </button>
          <button type="button" className="rp-btn-ghost danger" onClick={onLeaveRoom}>
            🚪 Thoát
          </button>
        </div>
      </header>

      <main className="rp-main">
        {/* Scoreboard */}
        <section className="rp-scoreboard">
          <div className={`rp-side-card raptors${state.mySide === 'Raptors' ? ' is-me' : ''}`}>
            <strong>🦖 Phe Khủng Long {state.mySide === 'Raptors' ? '(Bạn)' : ''}</strong>
            <div className="rp-stats">
              <span>🏃‍♂️ Con thoát: <strong>{state.babiesEscaped}/3</strong></span>
              <span>💉 Mẹ trúng mê: <strong>{state.motherSleepTokens}/5</strong></span>
            </div>
          </div>
          <div className={`rp-side-card scientists${state.mySide === 'Scientists' ? ' is-me' : ''}`}>
            <strong>🔬 Phe Nhà Khoa Học {state.mySide === 'Scientists' ? '(Bạn)' : ''}</strong>
            <div className="rp-stats">
              <span>🕸️ Con bị bắt: <strong>{state.babiesCaptured}/3</strong></span>
              <span>🪖 Viện binh còn: <strong>{state.scientistsReserve}</strong></span>
            </div>
          </div>
        </section>

        {errorMessage && <div className="rp-error">⚠️ {errorMessage}</div>}

        {/* Phase Banner */}
        <section className="rp-phase-bar">
          {state.phase === 'GameOver' ? (
            <div className="rp-gameover">
              <strong>{state.winReason}</strong>
              {isHost && (
                <button type="button" className="rp-btn-gold" onClick={() => void onRestartGame()}>
                  🔄 Chơi ván mới
                </button>
              )}
            </div>
          ) : state.phase === 'ChoosingCards' ? (
            <div>
              <strong>🃏 Giai đoạn chọn bài (1–9):</strong>{' '}
              {state.myChosenCard !== null
                ? `Bạn đã úp lá #${state.myChosenCard}. Đang chờ đối thủ...`
                : 'Chọn 1 lá bài bí mật bên dưới! Số nhỏ dùng Kỹ năng, số lớn nhận Điểm Hành Động (AP = hiệu 2 số).'}
            </div>
          ) : (
            <div className="rp-action-header">
              <span>
                {state.isMyActionTurn
                  ? `⚡ Lượt hành động của bạn! Còn ${state.remainingAp} AP — Chạm quân của bạn rồi chạm ô đích/mục tiêu.`
                  : `⏳ Đối thủ đang dùng ${state.remainingAp} AP...`}
              </span>
              {state.isMyActionTurn && (
                <div className="rp-action-btns">
                  {selectedUnit?.kind === 'Baby' &&
                    !selectedUnit.isSleeping &&
                    (selectedUnit.col === 0 || selectedUnit.col === state.cols - 1) && (
                      <button
                        type="button"
                        className="rp-btn-gold"
                        onClick={() => void onPerformAction('EscapeBaby', selectedUnit.id)}
                      >
                        🏃‍♂️ Cho Con này Trốn Thoát!
                      </button>
                    )}
                  {selectedUnit?.kind === 'Baby' && selectedUnit.isSleeping && state.mySide === 'Raptors' && (
                    <button
                      type="button"
                      className="rp-btn-gold"
                      onClick={() => void onPerformAction('WakeBaby', selectedUnit.id)}
                    >
                      💚 Đánh thức Con này
                    </button>
                  )}
                  <button type="button" className="rp-btn-ghost" onClick={() => void onEndActions()}>
                    ⏭️ Kết thúc hành động
                  </button>
                </div>
              )}
            </div>
          )}
        </section>

        {/* 6x9 Jungle Grid */}
        <section className="rp-board-wrap">
          <div className="rp-grid" style={{ gridTemplateColumns: `repeat(${state.cols}, minmax(0, 1fr))` }}>
            {Array.from({ length: state.rows }).map((_, r) =>
              Array.from({ length: state.cols }).map((__, c) => {
                const key = `${r},${c}`;
                const isRock = rocks.has(key);
                const isFire = fires.has(key);
                const isEscapeCol = c === 0 || c === state.cols - 1;
                const unit = state.units.find((u) => u.row === r && u.col === c);
                const isSelected = unit && unit.id === selectedUnitId;

                return (
                  <button
                    key={key}
                    type="button"
                    className={[
                      'rp-cell',
                      isEscapeCol ? 'escape-edge' : '',
                      isRock ? 'rock' : '',
                      isFire ? 'fire' : '',
                      isSelected ? 'selected' : '',
                    ]
                      .filter(Boolean)
                      .join(' ')}
                    onClick={() => handleCellClick(r, c)}
                  >
                    {isRock && <span className="rp-token">🪨</span>}
                    {isFire && !isRock && <span className="rp-token">🔥</span>}
                    {unit && (
                      <span className={`rp-unit ${unit.kind.toLowerCase()}${unit.isSleeping ? ' sleeping' : ''}`}>
                        {unit.kind === 'Mother' ? '🦖' : unit.kind === 'Baby' ? '🦎' : '🔬'}
                        {unit.isSleeping && <small className="rp-zzz">💤</small>}
                      </span>
                    )}
                  </button>
                );
              })
            )}
          </div>
          <div className="rp-legend">
            <span>🦖 Mẹ (chạy thẳng mọi ô)</span>
            <span>🦎 Con (đi 1 ô · thoát ở cột mép vàng)</span>
            <span>🔬 Nhà Khoa Học (bắn thẳng Mẹ / gây mê &amp; bắt Con)</span>
          </div>
        </section>

        {/* Hand of 3 Cards */}
        {state.mySide && (
          <section className="rp-hand-section">
            <h3>🃏 Bài trên tay bạn ({state.mySide === 'Raptors' ? 'Phe Khủng Long' : 'Phe Nhà Khoa Học'})</h3>
            <div className="rp-cards-row">
              {state.myHand.map((num) => (
                <button
                  key={num}
                  type="button"
                  className={`rp-card ${state.mySide === 'Raptors' ? 'raptor-theme' : 'scientist-theme'}`}
                  disabled={state.phase !== 'ChoosingCards' || state.myChosenCard !== null}
                  onClick={() => void onChooseCard(num)}
                >
                  <div className="rp-card-art-wrap">
                    <img
                      src={
                        state.mySide === 'Raptors'
                          ? '/assets/raptor/raptor-card.svg'
                          : '/assets/raptor/scientist-card.svg'
                      }
                      alt=""
                      className="rp-card-art"
                    />
                    <strong className="rp-card-num">#{num}</strong>
                  </div>
                  <span className="rp-card-desc">{getRaptorCardPower(state.mySide!, num)}</span>
                </button>
              ))}
            </div>
          </section>
        )}

        {showLog && (
          <section className="rp-log-box">
            <h4>📜 Nhật ký</h4>
            {[...state.actionLog].reverse().map((line, i) => (
              <div key={i} className="rp-log-line">{line}</div>
            ))}
          </section>
        )}
      </main>

      {showRules && <RulesModal initialGame="raptor" onClose={() => setShowRules(false)} />}
    </div>
  );
}

import { useEffect, useState, type CSSProperties } from 'react';
import type { SevenRoninPlayerViewState } from '../types/sevenRonin';
import { RulesModal } from './RulesModal';
import '../sevenRonin.css';

interface SevenRoninTableProps {
  state: SevenRoninPlayerViewState;
  signalRConnected: boolean;
  errorMessage: string | null;
  onSubmitRoninDeployment: (warriorToArea: Record<string, number>) => Promise<void>;
  onSubmitNinjaDeployment: (areaToNinjaCount: Record<number, number>) => Promise<void>;
  onRestartGame: () => Promise<void>;
  onLeaveRoom: () => void;
}

export function SevenRoninTable({
  state,
  signalRConnected,
  errorMessage,
  onSubmitRoninDeployment,
  onSubmitNinjaDeployment,
  onRestartGame,
  onLeaveRoom,
}: SevenRoninTableProps) {
  const [roninAssign, setRoninAssign] = useState<Record<string, number>>({});
  const [ninjaCounts, setNinjaCounts] = useState<Record<number, number>>({ 0: 0, 1: 0, 2: 0, 3: 0, 4: 0, 5: 0 });
  const [showRules, setShowRules] = useState(false);
  const [showLog, setShowLog] = useState(false);

  const me = state.players.find((p) => p.id === state.viewerPlayerId);
  const isHost = Boolean(me?.isHost);
  const maxNinjas = Math.min(7, state.ninjasRemaining);
  const totalNinjasPicked = Object.values(ninjaCounts).reduce((a, b) => a + b, 0);

  useEffect(() => {
    const initial: Record<string, number> = {};
    state.warriors.filter((w) => w.isAlive).forEach((w, idx) => {
      initial[w.id] = idx % 6;
    });
    setRoninAssign(initial);
    setNinjaCounts({ 0: 0, 1: 0, 2: 0, 3: 0, 4: 0, 5: 0 });
  }, [state.roundNumber, state.phase]);

  const adjustNinja = (areaIdx: number, delta: number) => {
    setNinjaCounts((prev) => {
      const curr = prev[areaIdx] ?? 0;
      const next = Math.max(0, curr + delta);
      const sumOthers = Object.entries(prev).reduce((acc, [k, v]) => (Number(k) === areaIdx ? acc : acc + v), 0);
      if (sumOthers + next > maxNinjas) return prev;
      return { ...prev, [areaIdx]: next };
    });
  };

  return (
    <div className="sr-screen">
      <header className="sr-topbar">
        <div className="sr-top-left">
          <span className="sr-brand">⚔️ 7 RONIN</span>
          <span className="sr-pill">Phòng: {state.roomCode}</span>
          <span className="sr-pill">Vòng {state.roundNumber}/{state.maxRounds}</span>
          <span className={`sr-pill${signalRConnected ? ' ok' : ''}`}>{signalRConnected ? '● Live' : '○ Mất nối'}</span>
        </div>
        <div className="sr-top-right">
          <button type="button" className="sr-btn-ghost" onClick={() => setShowLog((v) => !v)}>📜 Nhật ký</button>
          <button type="button" className="sr-btn-ghost" onClick={() => setShowRules(true)}>📖 Luật</button>
          <button type="button" className="sr-btn-ghost danger" onClick={onLeaveRoom}>🚪 Thoát</button>
        </div>
      </header>

      <main className="sr-main">
        <section className="sr-stats-row">
          <div className={`sr-stat-box${state.mySide === 'Ronin' ? ' is-me' : ''}`}>
            <strong>⚔️ Phe 7 Ronin {state.mySide === 'Ronin' ? '(Bạn)' : ''}</strong>
            <span>Ronin sống: <strong>{state.aliveRoninCount}/7</strong> · Dân làng: <strong>{state.totalVillagersAlive}</strong></span>
          </div>
          <div className={`sr-stat-box${state.mySide === 'Ninja' ? ' is-me' : ''}`}>
            <strong>🥷 Phe 40 Ninja {state.mySide === 'Ninja' ? '(Bạn)' : ''}</strong>
            <span>Quân còn lại: <strong>{state.ninjasRemaining}/40</strong> · Tối đa/vòng: <strong>{maxNinjas}</strong></span>
          </div>
        </section>

        {errorMessage && <div className="sr-error">⚠️ {errorMessage}</div>}

        {state.phase === 'GameOver' && (
          <section className="sr-gameover">
            <strong>{state.winReason}</strong>
            {isHost && (
              <button type="button" className="sr-btn-gold" onClick={() => void onRestartGame()}>
                🔄 Chơi ván mới
              </button>
            )}
          </section>
        )}

        {/* 6 Village Areas */}
        <section className="sr-areas-grid">
          {state.areas.map((area) => (
            <div
              key={area.index}
              className={`sr-area-card has-art${area.villagers <= 0 ? ' ruined' : ''}`}
              style={{ '--area-art': `url('/assets/seven-ronin/area-${area.index % 6}.svg')` } as CSSProperties}
            >
              <div className="sr-area-head">
                <strong>{area.icon} {area.name}</strong>
                <span className="sr-villagers">👥 {area.villagers} dân</span>
              </div>
              <p className="sr-area-eff">{area.effectDesc}</p>
              {area.lastBattleNote && <div className="sr-battle-note">{area.lastBattleNote}</div>}

              {state.phase === 'Deploying' && state.mySide === 'Ninja' && !state.myHasSubmitted && (
                <div className="sr-ninja-ctrl">
                  <button type="button" onClick={() => adjustNinja(area.index, -1)}>−</button>
                  <span>🥷 {ninjaCounts[area.index] ?? 0}</span>
                  <button type="button" onClick={() => adjustNinja(area.index, 1)}>+</button>
                </div>
              )}
            </div>
          ))}
        </section>

        {/* Deployment Controls */}
        {state.phase === 'Deploying' && state.mySide && (
          <section className="sr-deploy-panel">
            {state.myHasSubmitted ? (
              <p className="sr-wait">✅ Bạn đã nộp đội hình bí mật Vòng {state.roundNumber}! Đang chờ đối thủ...</p>
            ) : state.mySide === 'Ronin' ? (
              <>
                <h3>⚔️ Bí mật bố trí các võ sĩ Ronin vào 6 khu vực làng:</h3>
                <div className="sr-ronin-list">
                  {state.warriors.map((w) => (
                    <div key={w.id} className={`sr-ronin-row${!w.isAlive ? ' dead' : ''}`}>
                      <div>
                        <strong>{w.name}</strong> <small>(⚔️{w.power} · ❤️{w.hp}/{w.maxHp})</small>
                        <div className="sr-ronin-ab">{w.ability}</div>
                      </div>
                      {w.isAlive ? (
                        <select
                          value={roninAssign[w.id] ?? 0}
                          onChange={(e) => setRoninAssign((p) => ({ ...p, [w.id]: Number(e.target.value) }))}
                        >
                          {state.areas.map((a) => (
                            <option key={a.index} value={a.index}>
                              {a.icon} {a.name}
                            </option>
                          ))}
                        </select>
                      ) : (
                        <span className="sr-dead-tag">💀 Đã hy sinh</span>
                      )}
                    </div>
                  ))}
                </div>
                <button
                  type="button"
                  className="sr-btn-gold"
                  onClick={() => void onSubmitRoninDeployment(roninAssign)}
                >
                  ✅ Chốt đội hình phòng thủ Vòng {state.roundNumber}
                </button>
              </>
            ) : (
              <div className="sr-ninja-submit-bar">
                <span>
                  🥷 Đã phân bổ <strong>{totalNinjasPicked}/{maxNinjas}</strong> Ninja vào các khu vực ở trên.
                </span>
                <button
                  type="button"
                  className="sr-btn-gold"
                  disabled={totalNinjasPicked <= 0}
                  onClick={() => void onSubmitNinjaDeployment(ninjaCounts)}
                >
                  ✅ Chốt đội hình tập kích Vòng {state.roundNumber}
                </button>
              </div>
            )}
          </section>
        )}

        {showLog && (
          <section className="sr-log-box">
            <h4>📜 Nhật ký giao tranh</h4>
            {[...state.actionLog].reverse().map((line, i) => (
              <div key={i} className="sr-log-line">{line}</div>
            ))}
          </section>
        )}
      </main>

      {showRules && <RulesModal initialGame="seven-ronin" onClose={() => setShowRules(false)} />}
    </div>
  );
}

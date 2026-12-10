import { useEffect, useState } from 'react';
import { RulesModal } from './RulesModal';
import {
  ACTION_DESC,
  DISORDER_META,
  type DisorderKind,
  type SideEffectsCard,
  type SideEffectsPlayerViewState,
} from '../types/sideEffects';
import '../sideEffects.css';

interface SideEffectsTableProps {
  state: SideEffectsPlayerViewState;
  signalRConnected: boolean;
  errorMessage: string | null;
  onPlayCard: (
    cardId: string,
    targetPlayerId: string | null,
    targetDisorder: DisorderKind | null
  ) => Promise<void>;
  onEndTurn: () => Promise<void>;
  onDiscardCard: (cardId: string) => Promise<void>;
  onRestartGame: () => Promise<void>;
  onLeaveRoom: () => void;
}

export function SideEffectsTable({
  state,
  signalRConnected,
  errorMessage,
  onPlayCard,
  onEndTurn,
  onDiscardCard,
  onRestartGame,
  onLeaveRoom,
}: SideEffectsTableProps) {
  const [selectedCard, setSelectedCard] = useState<SideEffectsCard | null>(null);
  const [showRules, setShowRules] = useState(false);
  const [showLog, setShowLog] = useState(false);

  const me = state.players.find((p) => p.id === state.viewerPlayerId);
  const isHost = Boolean(me?.isHost);
  const canPlay = state.isMyTurn && state.phase === 'PlayerTurn' && state.playsRemaining > 0;
  const currentPlayerName =
    state.players.find((p) => p.id === state.currentPlayerId)?.displayName ?? 'Người chơi';

  useEffect(() => {
    setSelectedCard(null);
  }, [state.currentPlayerId, state.turnNumber, state.phase, state.playsRemaining]);

  const handleHandCardClick = (card: SideEffectsCard) => {
    if (state.phase === 'DiscardExcess' && state.isMyTurn) {
      void onDiscardCard(card.id);
      return;
    }
    if (!canPlay) return;

    // GroupTherapy needs no target -> play immediately
    if (card.kind === 'GroupTherapy') {
      void onPlayCard(card.id, null, null);
      return;
    }

    setSelectedCard(card);
  };

  const renderTargetModal = () => {
    if (!selectedCard || !me) return null;
    const opponents = state.players.filter((p) => p.id !== me.id);

    const options: Array<{
      label: string;
      sub?: string;
      targetPlayerId: string | null;
      targetDisorder: DisorderKind | null;
    }> = [];

    if (selectedCard.kind === 'Drug') {
      for (const slot of me.psyche) {
        if (
          !slot.isTreated &&
          (selectedCard.treatsAnyDisorder || selectedCard.treatsDisorders.includes(slot.disorder))
        ) {
          const meta = DISORDER_META[slot.disorder];
          options.push({
            label: `💊 Trị ${meta.icon} ${meta.name}`,
            sub: `Tác dụng phụ: ${selectedCard.sideEffects.map((d) => DISORDER_META[d].name).join(', ')}`,
            targetPlayerId: null,
            targetDisorder: slot.disorder,
          });
        }
      }
    } else if (selectedCard.kind === 'Therapy') {
      for (const slot of me.psyche) {
        const meta = DISORDER_META[slot.disorder];
        options.push({
          label: `🛋️ Chữa dứt điểm ${meta.icon} ${meta.name}`,
          sub: slot.isTreated ? 'Đang có thuốc — sẽ xoá luôn tác dụng phụ' : 'Chưa trị',
          targetPlayerId: null,
          targetDisorder: slot.disorder,
        });
      }
    } else if (selectedCard.kind === 'Rehab') {
      for (const slot of me.psyche) {
        if (slot.isTreated) {
          const meta = DISORDER_META[slot.disorder];
          options.push({
            label: `🌿 Thanh lọc ${meta.icon} ${meta.name}`,
            sub: `Gỡ ${slot.attachedDrug?.name ?? 'thuốc'} & xoá sạch tác dụng phụ`,
            targetPlayerId: null,
            targetDisorder: slot.disorder,
          });
        }
      }
    } else if (selectedCard.kind === 'Disorder' && selectedCard.disorderType) {
      const dis = selectedCard.disorderType;
      for (const opp of opponents) {
        const hasSideEffect = opp.exposedSideEffects.includes(dis);
        const alreadyHas = opp.psyche.some((s) => s.disorder === dis);
        if (hasSideEffect && !alreadyHas) {
          options.push({
            label: `☣️ Gán ${DISORDER_META[dis].icon} ${DISORDER_META[dis].name} lên ${opp.displayName}`,
            sub: `${opp.displayName} đang lộ tác dụng phụ này!`,
            targetPlayerId: opp.id,
            targetDisorder: dis,
          });
        }
      }
    } else if (selectedCard.kind === 'Overdose' || selectedCard.kind === 'Relapse') {
      for (const opp of opponents) {
        for (const slot of opp.psyche) {
          if (slot.isTreated) {
            const meta = DISORDER_META[slot.disorder];
            options.push({
              label: `${selectedCard.kind === 'Overdose' ? '⚡ Gỡ thuốc' : '🔄 Tái phát'} ${meta.icon} ${meta.name} của ${opp.displayName}`,
              sub: `Thuốc đang gắn: ${slot.attachedDrug?.name ?? ''}`,
              targetPlayerId: opp.id,
              targetDisorder: slot.disorder,
            });
          }
        }
      }
    } else if (selectedCard.kind === 'SwitchMeds') {
      for (const opp of opponents) {
        if (opp.handCount > 0) {
          options.push({
            label: `🔀 Lấy trộm 1 lá bài từ ${opp.displayName}`,
            sub: `Đang cầm ${opp.handCount} lá`,
            targetPlayerId: opp.id,
            targetDisorder: null,
          });
        }
      }
    }

    return (
      <div className="se-modal-backdrop" onClick={() => setSelectedCard(null)}>
        <div className="se-modal-box" onClick={(e) => e.stopPropagation()}>
          <div className="se-modal-head">
            <h3>{selectedCard.name}</h3>
            <button type="button" className="se-btn-ghost" onClick={() => setSelectedCard(null)}>
              ✕
            </button>
          </div>
          <p className="se-modal-desc">{ACTION_DESC[selectedCard.kind]}</p>

          {options.length === 0 ? (
            <div className="se-no-targets">
              ⚠️ Hiện không có mục tiêu hợp lệ nào cho lá bài này.
            </div>
          ) : (
            <div className="se-target-list">
              {options.map((opt, idx) => (
                <button
                  key={idx}
                  type="button"
                  className="se-target-btn"
                  onClick={async () => {
                    await onPlayCard(selectedCard.id, opt.targetPlayerId, opt.targetDisorder);
                    setSelectedCard(null);
                  }}
                >
                  <strong>{opt.label}</strong>
                  {opt.sub && <small>{opt.sub}</small>}
                </button>
              ))}
            </div>
          )}
        </div>
      </div>
    );
  };

  return (
    <div className="se-screen">
      {/* Top Bar */}
      <header className="se-topbar">
        <div className="se-topbar-left">
          <span className="se-brand">💊 SIDE EFFECTS</span>
          <span className="se-room-pill">Phòng: {state.roomCode}</span>
          <span className="se-room-pill">Vòng {state.turnNumber}</span>
          <span className="se-room-pill">🃏 Rút: {state.drawPileCount}</span>
          <span className={`se-conn-pill${signalRConnected ? ' ok' : ''}`}>
            {signalRConnected ? '● Live' : '○ Mất nối'}
          </span>
        </div>
        <div className="se-topbar-right">
          <button type="button" className="se-btn-ghost" onClick={() => setShowLog((v) => !v)}>
            📜 Nhật ký ({state.actionLog.length})
          </button>
          <button type="button" className="se-btn-ghost" onClick={() => setShowRules(true)}>
            📖 Luật
          </button>
          <button type="button" className="se-btn-ghost danger" onClick={onLeaveRoom}>
            🚪 Thoát
          </button>
        </div>
      </header>

      <main className="se-main">
        {/* Turn Banner */}
        <section className={`se-turn-banner${state.isMyTurn ? ' my-turn' : ''}`}>
          {state.phase === 'GameOver' ? (
            <div className="se-gameover-row">
              <strong>{state.winSummary}</strong>
              {isHost && (
                <button type="button" className="se-btn-accent" onClick={() => void onRestartGame()}>
                  🔄 Chơi ván mới
                </button>
              )}
            </div>
          ) : state.phase === 'DiscardExcess' && state.isMyTurn ? (
            <span>
              ↩️ <strong>Trên tay vượt quá 6 lá!</strong> Hãy bấm chọn{' '}
              <strong>{state.excessCardsToDiscard}</strong> lá bên dưới để bỏ bớt.
            </span>
          ) : state.isMyTurn ? (
            <div className="se-my-turn-row">
              <span>
                ✨ <strong>Lượt của bạn!</strong> (Đã tự rút 2 lá · Còn{' '}
                <strong>{state.playsRemaining}</strong> lần đánh bài)
              </span>
              <button type="button" className="se-btn-accent" onClick={() => void onEndTurn()}>
                ⏭️ Kết thúc lượt
              </button>
            </div>
          ) : (
            <span>
              ⏳ Đang là lượt của <strong>{currentPlayerName}</strong>...
            </span>
          )}
        </section>

        {errorMessage && <div className="se-error-banner">⚠️ {errorMessage}</div>}

        {/* Players & Their Psyches */}
        <section className="se-players-grid">
          {state.players.map((p) => {
            const isMe = p.id === state.viewerPlayerId;
            return (
              <div
                key={p.id}
                className={`se-player-card${p.isCurrentTurn ? ' active-turn' : ''}${isMe ? ' is-me' : ''}`}
              >
                <div className="se-player-head">
                  <span className="se-player-name">
                    {p.isCurrentTurn ? '▶ ' : ''}
                    {p.isBot ? '🤖 ' : ''}
                    {p.displayName}
                    {isMe ? ' (Bạn)' : ''}
                  </span>
                  <span className="se-player-meta">
                    🃏 {p.handCount} · ⚠️ {p.untreatedCount} chưa trị
                  </span>
                </div>

                {/* Psyche Disorders */}
                <div className="se-psyche-list">
                  {p.psyche.length === 0 ? (
                    <div className="se-psyche-clear">✨ Tâm lý hoàn toàn khỏe mạnh!</div>
                  ) : (
                    p.psyche.map((slot) => {
                      const meta = DISORDER_META[slot.disorder];
                      return (
                        <div
                          key={slot.disorderCardId}
                          className={`se-psyche-slot ${meta.colorClass}${slot.isTreated ? ' treated' : ' untreated'}`}
                        >
                          <div className="se-slot-title">
                            <span>
                              {meta.icon} {meta.name}
                            </span>
                            <span className={`se-slot-status${slot.isTreated ? ' ok' : ''}`}>
                              {slot.isTreated ? `✅ ${slot.attachedDrug?.name}` : '⚠️ Chưa trị'}
                            </span>
                          </div>
                          {slot.attachedDrug && slot.attachedDrug.sideEffects.length > 0 && (
                            <div className="se-slot-se">
                              ☣️ Tác dụng phụ:{' '}
                              {slot.attachedDrug.sideEffects
                                .map((d) => `${DISORDER_META[d].icon}${DISORDER_META[d].name}`)
                                .join(', ')}
                            </div>
                          )}
                        </div>
                      );
                    })
                  )}
                </div>
              </div>
            );
          })}
        </section>

        {/* My Hand */}
        <section className="se-hand-section">
          <div className="se-hand-head">
            <h3>
              🃏 Bài trên tay bạn ({state.myHand.length} lá
              {state.phase === 'DiscardExcess' && state.isMyTurn ? ' — bấm lá để bỏ!' : ''})
            </h3>
          </div>
          <div className="se-hand-grid">
            {state.myHand.map((card) => (
              <button
                key={card.id}
                type="button"
                disabled={!canPlay && !(state.phase === 'DiscardExcess' && state.isMyTurn)}
                className={`se-hand-card kind-${card.kind.toLowerCase()}${state.phase === 'DiscardExcess' && state.isMyTurn ? ' discard-mode' : ''}`}
                onClick={() => handleHandCardClick(card)}
              >
                <div className="se-card-kind-tag">
                  {card.kind === 'Drug'
                    ? '💊 THUỐC'
                    : card.kind === 'Disorder'
                      ? '☣️ HỘI CHỨNG'
                      : card.kind === 'Therapy'
                        ? '🛋️ TRỊ LIỆU'
                        : '⚡ BIẾN CỐ'}
                </div>
                <strong className="se-card-name">{card.name}</strong>

                {card.kind === 'Drug' && (
                  <div className="se-card-details">
                    <div>
                      Trị:{' '}
                      {card.treatsAnyDisorder
                        ? '✨ Bất kỳ bệnh nào'
                        : card.treatsDisorders
                            .map((d) => `${DISORDER_META[d].icon}${DISORDER_META[d].name}`)
                            .join(', ')}
                    </div>
                    <div className="se-card-se-warn">
                      ☣️{' '}
                      {card.sideEffects
                        .map((d) => `${DISORDER_META[d].icon}${DISORDER_META[d].name}`)
                        .join(', ')}
                    </div>
                  </div>
                )}

                {card.kind !== 'Drug' && (
                  <div className="se-card-details">{ACTION_DESC[card.kind]}</div>
                )}
              </button>
            ))}
          </div>
        </section>

        {showLog && (
          <section className="se-log-panel">
            <h3>📜 Nhật ký ván đấu</h3>
            <div className="se-log-list">
              {[...state.actionLog].reverse().map((line, i) => (
                <div key={i} className="se-log-item">
                  {line}
                </div>
              ))}
            </div>
          </section>
        )}
      </main>

      {renderTargetModal()}
      {showRules && <RulesModal initialGame="side-effects" onClose={() => setShowRules(false)} />}
    </div>
  );
}

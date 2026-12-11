import { useEffect, useState } from 'react';
import { RulesModal } from './RulesModal';
import {
  ACTION_DESC,
  DISORDER_META,
  type DisorderKind,
  type SideEffectsCard,
  type SideEffectsPlayerViewState,
  type SideEffectsTradeOfferDto,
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
  onCycleCard: (cardId: string) => Promise<void>;
  onProposeTrade: (toPlayerId: string, offeredCardId: string) => Promise<void>;
  onAcceptTrade: (tradeId: string, returnCardId: string) => Promise<void>;
  onDeclineTrade: (tradeId: string) => Promise<void>;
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
  onCycleCard,
  onProposeTrade,
  onAcceptTrade,
  onDeclineTrade,
  onRestartGame,
  onLeaveRoom,
}: SideEffectsTableProps) {
  const [selectedCard, setSelectedCard] = useState<SideEffectsCard | null>(null);
  const [showTradeComposer, setShowTradeComposer] = useState(false);
  const [tradeTargetId, setTradeTargetId] = useState<string>('');
  const [tradeCardId, setTradeCardId] = useState<string>('');
  const [acceptingTrade, setAcceptingTrade] = useState<SideEffectsTradeOfferDto | null>(null);
  const [showRules, setShowRules] = useState(false);
  const [showLog, setShowLog] = useState(false);

  const me = state.players.find((p) => p.id === state.viewerPlayerId);
  const tradeOpponents = state.players.filter((p) => p.id !== state.viewerPlayerId);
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
    } else if (selectedCard.kind === 'Episode') {
      for (const opp of opponents) {
        for (const u of opp.psyche.filter((s) => !s.isTreated)) {
          const meta = DISORDER_META[u.disorder];
          options.push({
            label: `⚡ Kích hoạt ${meta.icon} ${meta.name} của ${opp.displayName}`,
            sub: meta.episodeEffect,
            targetPlayerId: opp.id,
            targetDisorder: u.disorder,
          });
        }
      }
    } else if (selectedCard.kind === 'SecondOpinion') {
      options.push({
        label: '🩺 Dùng Ý kiến thứ hai (Rút ngay 3 lá bài)',
        sub: 'Nhận ngay 3 lá mới từ bộ bài rút',
        targetPlayerId: null,
        targetDisorder: null,
      });
    } else if (selectedCard.kind === 'HighTolerance' || selectedCard.kind === 'Overdose') {
      const isOverdose = selectedCard.kind === 'Overdose';
      for (const opp of opponents) {
        for (const slot of opp.psyche) {
          if (slot.isTreated) {
            const meta = DISORDER_META[slot.disorder];
            options.push({
              label: isOverdose
                ? `💉 Quá liều: Gỡ thuốc ${meta.icon} ${meta.name} + ép ${opp.displayName} bỏ 1 lá`
                : `🛡️ Kháng thuốc cao: Gỡ thuốc ${meta.icon} ${meta.name} của ${opp.displayName}`,
              sub: `Thuốc đang gắn: ${slot.attachedDrug?.name ?? ''}`,
              targetPlayerId: opp.id,
              targetDisorder: slot.disorder,
            });
          }
        }
      }
    } else if (selectedCard.kind === 'Misdiagnosis') {
      const myUntreated = me.psyche.find((s) => !s.isTreated);
      if (myUntreated) {
        for (const opp of opponents) {
          for (const slot of opp.psyche) {
            if (
              !slot.isTreated &&
              !me.psyche.some((ms) => ms.disorder === slot.disorder) &&
              !opp.psyche.some((os) => os.disorder === myUntreated.disorder)
            ) {
              const oppMeta = DISORDER_META[slot.disorder];
              const myMeta = DISORDER_META[myUntreated.disorder];
              options.push({
                label: `🔀 Đổi ${myMeta.icon}${myMeta.name} của bạn lấy ${oppMeta.icon}${oppMeta.name} của ${opp.displayName}`,
                targetPlayerId: opp.id,
                targetDisorder: slot.disorder,
              });
            }
          }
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
              ⚠️ Hiện không có mục tiêu hợp lệ nào để đánh lá này.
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

          <button
            type="button"
            className="se-btn-ghost se-cycle-btn"
            onClick={async () => {
              await onCycleCard(selectedCard.id);
              setSelectedCard(null);
            }}
          >
            🔄 Bỏ lá này &amp; rút 1 lá mới (tốn 1 lượt đánh)
          </button>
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

        {/* Incoming & Outgoing Trade Offers */}
        {state.incomingTrades.map((trade) => (
          <section key={trade.id} className="se-trade-banner incoming">
            <div>
              <strong>🤝 {trade.fromPlayerName} muốn đổi bài với bạn!</strong> Họ đề nghị đưa lá{' '}
              <span className="se-trade-card-pill">{trade.offeredCard.name}</span>
            </div>
            <div className="se-trade-actions">
              <button
                type="button"
                className="se-btn-accent"
                onClick={() => setAcceptingTrade(trade)}
              >
                ✅ Chọn 1 lá để đổi lại
              </button>
              <button
                type="button"
                className="se-btn-ghost danger"
                onClick={() => void onDeclineTrade(trade.id)}
              >
                ❌ Từ chối
              </button>
            </div>
          </section>
        ))}

        {state.outgoingTrades.map((trade) => (
          <section key={trade.id} className="se-trade-banner outgoing">
            <span>
              ⏳ Đã gửi lời mời đổi lá <strong>{trade.offeredCard.name}</strong> cho{' '}
              <strong>{trade.toPlayerName}</strong>...
            </span>
            <button
              type="button"
              className="se-btn-ghost"
              onClick={() => void onDeclineTrade(trade.id)}
            >
              Huỷ lời mời
            </button>
          </section>
        ))}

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
                          {!slot.isTreated && (
                            <div className="se-slot-episode">⚡ Bộc phát: {meta.episodeEffect}</div>
                          )}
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
            {state.phase !== 'GameOver' && tradeOpponents.length > 0 && state.myHand.length > 0 && (
              <button
                type="button"
                className="se-btn-accent"
                onClick={() => {
                  setTradeTargetId(tradeOpponents[0].id);
                  setTradeCardId(state.myHand[0].id);
                  setShowTradeComposer(true);
                }}
              >
                🤝 Đổi bài 1-1
              </button>
            )}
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

                {card.kind === 'Disorder' && card.disorderType && (
                  <div className="se-card-details">
                    <div>{ACTION_DESC.Disorder}</div>
                    <div className="se-card-se-warn">
                      ⚡ Bộc phát: {DISORDER_META[card.disorderType].episodeEffect}
                    </div>
                  </div>
                )}

                {card.kind !== 'Drug' && card.kind !== 'Disorder' && (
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

      {/* Propose Trade Modal */}
      {showTradeComposer && (
        <div className="se-modal-backdrop" onClick={() => setShowTradeComposer(false)}>
          <div className="se-modal-box" onClick={(e) => e.stopPropagation()}>
            <div className="se-modal-head">
              <h3>🤝 Đề nghị đổi bài 1-1</h3>
              <button
                type="button"
                className="se-btn-ghost"
                onClick={() => setShowTradeComposer(false)}
              >
                ✕
              </button>
            </div>
            <label className="se-field-label">
              Chọn người chơi muốn đổi:
              <select
                className="se-select"
                value={tradeTargetId}
                onChange={(e) => setTradeTargetId(e.target.value)}
              >
                {tradeOpponents.map((opp) => (
                  <option key={opp.id} value={opp.id}>
                    {opp.isBot ? '🤖 ' : ''}
                    {opp.displayName} (đang cầm {opp.handCount} lá)
                  </option>
                ))}
              </select>
            </label>
            <label className="se-field-label">
              Chọn lá bài trên tay bạn muốn đưa:
              <select
                className="se-select"
                value={tradeCardId}
                onChange={(e) => setTradeCardId(e.target.value)}
              >
                {state.myHand.map((c) => (
                  <option key={c.id} value={c.id}>
                    {c.name} ({c.kind})
                  </option>
                ))}
              </select>
            </label>
            <button
              type="button"
              className="se-btn-primary"
              disabled={!tradeTargetId || !tradeCardId}
              onClick={async () => {
                await onProposeTrade(tradeTargetId, tradeCardId);
                setShowTradeComposer(false);
              }}
            >
              📨 Gửi lời mời đổi bài
            </button>
          </div>
        </div>
      )}

      {/* Accept Trade Modal */}
      {acceptingTrade && (
        <div className="se-modal-backdrop" onClick={() => setAcceptingTrade(null)}>
          <div className="se-modal-box" onClick={(e) => e.stopPropagation()}>
            <div className="se-modal-head">
              <h3>🤝 Chấp nhận đổi với {acceptingTrade.fromPlayerName}</h3>
              <button
                type="button"
                className="se-btn-ghost"
                onClick={() => setAcceptingTrade(null)}
              >
                ✕
              </button>
            </div>
            <p className="se-modal-desc">
              Bạn sẽ nhận: <strong>{acceptingTrade.offeredCard.name}</strong>. Chọn 1 lá trên tay
              bạn để trao lại:
            </p>
            <div className="se-target-list">
              {state.myHand.map((c) => (
                <button
                  key={c.id}
                  type="button"
                  className="se-target-btn"
                  onClick={async () => {
                    await onAcceptTrade(acceptingTrade.id, c.id);
                    setAcceptingTrade(null);
                  }}
                >
                  <strong>{c.name}</strong>
                  <small>{ACTION_DESC[c.kind]}</small>
                </button>
              ))}
            </div>
          </div>
        </div>
      )}

      {showRules && <RulesModal initialGame="side-effects" onClose={() => setShowRules(false)} />}
    </div>
  );
}

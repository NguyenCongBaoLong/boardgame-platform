import { useState } from 'react';
import { NANA_NUMBER_META, type NanaPlayerViewState } from '../types/nana';
import { RulesModal } from './RulesModal';
import '../nana.css';

interface NanaTableProps {
  state: NanaPlayerViewState;
  signalRConnected: boolean;
  errorMessage: string | null;
  onRevealCenter: (slotIndex: number) => Promise<void>;
  onRevealPlayerExtreme: (targetPlayerId: string, highest: boolean) => Promise<void>;
  onRestartGame: () => Promise<void>;
  onLeaveRoom: () => Promise<void>;
}

export function NanaTable({
  state,
  signalRConnected,
  errorMessage,
  onRevealCenter,
  onRevealPlayerExtreme,
  onRestartGame,
  onLeaveRoom,
}: NanaTableProps) {
  const [showLogModal, setShowLogModal] = useState(false);
  const [showRulesModal, setShowRulesModal] = useState(false);
  const [busy, setBusy] = useState(false);

  const me = state.players.find((p) => p.playerId === state.viewerPlayerId);
  const opponents = state.players.filter((p) => p.playerId !== state.viewerPlayerId);
  const currentPlayer = state.players.find((p) => p.playerId === state.currentTurnPlayerId);
  const winner = state.players.find((p) => p.playerId === state.winnerPlayerId);

  const isMyTurn =
    state.phase === 'Playing' && state.currentTurnPlayerId === state.viewerPlayerId;

  const myRevealedSet = new Set(state.myRevealedCardIds);
  const myUnrevealed = state.myHand.filter((c) => !myRevealedSet.has(c.id));
  const myLowestId = myUnrevealed[0]?.id;
  const myHighestId = myUnrevealed[myUnrevealed.length - 1]?.id;

  const runAction = async (fn: () => Promise<void>) => {
    if (busy) return;
    setBusy(true);
    try {
      await fn();
    } finally {
      setBusy(false);
    }
  };

  const latestEvents = [...state.eventLog].reverse();
  const lastEvent = latestEvents[0];

  return (
    <div className="na-shell">
      <div className="na-frame">
        {/* Top Bar */}
        <header className="ek-topbar">
          <button
            type="button"
            className="ek-circle-btn"
            title="Rời phòng về sảnh"
            onClick={() => void onLeaveRoom()}
          >
            🏠
          </button>
          <div className="ek-topbar-right">
            <span className="ek-room-chip">🍀 Nana · {state.roomCode}</span>
            <span
              className={`ek-circle-btn ek-status-circle ${signalRConnected ? 'is-online' : 'is-offline'}`}
            >
              {signalRConnected ? '⚡' : '📡'}
            </span>
            <button
              type="button"
              className="ek-circle-btn"
              title="Xem luật chơi Nana (Trio)"
              onClick={() => setShowRulesModal(true)}
            >
              📖
            </button>
            <button
              type="button"
              className="ek-circle-btn"
              title="Nhật ký ván đấu"
              onClick={() => setShowLogModal(true)}
            >
              📜
            </button>
          </div>
        </header>

        {/* Opponents Grid with Direct Lowest / Highest Ask Buttons */}
        <section className="na-opponents-grid" aria-label="Đối thủ">
          {opponents.map((opp) => (
            <article
              key={opp.playerId}
              className={`na-opp-card${opp.isCurrentTurn ? ' is-turn' : ''}`}
            >
              <div className="na-opp-top">
                <strong>
                  {opp.isBot ? '🤖 ' : ''}
                  {opp.displayName}
                </strong>
                <span className="na-count-pill">🃏 {opp.unrevealedHandCount}</span>
              </div>

              <div className="na-trios-row">
                {opp.collectedTrios.length === 0 ? (
                  <span className="na-no-trio">Chưa có Trio</span>
                ) : (
                  opp.collectedTrios.map((num, idx) => (
                    <span
                      key={`${num}-${idx}`}
                      className="na-trio-badge"
                      style={{ backgroundColor: NANA_NUMBER_META[num]?.bg ?? '#fef08a' }}
                    >
                      {NANA_NUMBER_META[num]?.icon} {num}
                    </span>
                  ))
                )}
              </div>

              {isMyTurn && (
                <div className="na-ask-row">
                  <button
                    type="button"
                    className="na-ask-btn"
                    disabled={busy || opp.unrevealedHandCount === 0}
                    onClick={() =>
                      void runAction(() => onRevealPlayerExtreme(opp.playerId, false))
                    }
                  >
                    ⬇️ Nhỏ nhất
                  </button>
                  <button
                    type="button"
                    className="na-ask-btn"
                    disabled={busy || opp.unrevealedHandCount === 0}
                    onClick={() =>
                      void runAction(() => onRevealPlayerExtreme(opp.playerId, true))
                    }
                  >
                    ⬆️ Lớn nhất
                  </button>
                </div>
              )}
            </article>
          ))}
        </section>

        {errorMessage && (
          <div className="ek-toast-error" role="alert">
            {errorMessage}
          </div>
        )}

        {/* Revealed Cards This Turn + Center Mystery Grid */}
        <section className="na-table-arena">
          <div className="na-status-banner">
            {state.phase === 'MismatchPause' ? (
              <strong className="na-mismatch-text">
                ❌ Lệch số! Ghi nhớ nhanh trước khi bài úp lại...
              </strong>
            ) : isMyTurn ? (
              <strong>
                🍀 Lượt của bạn! Lật ô giữa bàn hoặc hỏi lá Nhỏ nhất / Lớn nhất (
                {state.revealedThisTurn.length}/3 lá đã lật)
              </strong>
            ) : (
              <span>
                Lượt của <strong>{currentPlayer?.displayName ?? '...'}</strong> —{' '}
                {lastEvent?.message}
              </span>
            )}
          </div>

          {/* Revealed strip */}
          {state.revealedThisTurn.length > 0 && (
            <div className="na-revealed-strip">
              {state.revealedThisTurn.map((rev, i) => {
                const meta = NANA_NUMBER_META[rev.card.number];
                const sourceName =
                  rev.sourceType === 'Center'
                    ? `Giữa bàn #${(rev.centerSlotIndex ?? 0) + 1}`
                    : `${
                        state.players.find((p) => p.playerId === rev.sourcePlayerId)?.displayName ??
                        ''
                      } (${rev.wasHighest ? 'Lớn nhất' : 'Nhỏ nhất'})`;
                return (
                  <div
                    key={`${rev.card.id}-${i}`}
                    className="na-revealed-card"
                    style={{ backgroundColor: meta?.bg ?? '#fef08a' }}
                  >
                    <span className="na-rev-icon">{meta?.icon}</span>
                    <span className="na-rev-num">{rev.card.number}</span>
                    <span className="na-rev-src">{sourceName}</span>
                  </div>
                );
              })}
            </div>
          )}

          {/* Center Face-Down Grid */}
          <div className="na-center-grid" aria-label="Bài úp giữa bàn">
            {state.centerSlots.map((slot) => {
              if (!slot.hasCard) {
                return (
                  <div key={slot.slotIndex} className="na-center-empty">
                    ✓
                  </div>
                );
              }
              if (slot.revealedCard) {
                const meta = NANA_NUMBER_META[slot.revealedCard.number];
                return (
                  <div
                    key={slot.slotIndex}
                    className="na-center-slot is-faceup"
                    style={{ backgroundColor: meta?.bg ?? '#fef08a' }}
                  >
                    <span className="na-slot-icon">{meta?.icon}</span>
                    <strong className="na-slot-num">{slot.revealedCard.number}</strong>
                  </div>
                );
              }
              return (
                <button
                  key={slot.slotIndex}
                  type="button"
                  className={`na-center-slot is-facedown${isMyTurn ? ' can-flip' : ''}`}
                  disabled={!isMyTurn || busy}
                  onClick={() => void runAction(() => onRevealCenter(slot.slotIndex))}
                >
                  <span className="na-back-clover">🍀</span>
                  <small>#{slot.slotIndex + 1}</small>
                </button>
              );
            })}
          </div>
        </section>

        {/* Your Sorted Hand */}
        <section className="na-my-hand-panel">
          <div className="na-my-hand-header">
            <div>
              <strong>
                Bài của bạn (luôn xếp từ nhỏ → lớn) · Trio:{' '}
                {me && me.collectedTrios.length > 0
                  ? me.collectedTrios.map((n) => `[${n}]`).join(' ')
                  : 'Chưa có'}
              </strong>
            </div>
            {isMyTurn && myUnrevealed.length > 0 && (
              <div className="na-ask-row">
                <button
                  type="button"
                  className="na-ask-btn is-self"
                  disabled={busy}
                  onClick={() =>
                    void runAction(() => onRevealPlayerExtreme(state.viewerPlayerId, false))
                  }
                >
                  ⬇️ Lật nhỏ nhất ({myUnrevealed[0].number})
                </button>
                <button
                  type="button"
                  className="na-ask-btn is-self"
                  disabled={busy}
                  onClick={() =>
                    void runAction(() => onRevealPlayerExtreme(state.viewerPlayerId, true))
                  }
                >
                  ⬆️ Lật lớn nhất ({myUnrevealed[myUnrevealed.length - 1].number})
                </button>
              </div>
            )}
          </div>

          <div className="na-hand-row">
            {state.myHand.length === 0 ? (
              <p className="na-no-trio">Bạn không còn lá bài nào trên tay.</p>
            ) : (
              state.myHand.map((card) => {
                const meta = NANA_NUMBER_META[card.number];
                const isRevealed = myRevealedSet.has(card.id);
                const isLowest = card.id === myLowestId;
                const isHighest = card.id === myHighestId;
                const canClick = isMyTurn && !busy && (isLowest || isHighest);

                return (
                  <button
                    key={card.id}
                    type="button"
                    className={[
                      'na-hand-card',
                      isRevealed ? 'is-revealed' : '',
                      card.number === 7 ? 'is-seven' : '',
                      canClick ? 'is-edge-playable' : '',
                    ]
                      .filter(Boolean)
                      .join(' ')}
                    style={{ backgroundColor: meta?.bg ?? '#ffffff' }}
                    disabled={!canClick}
                    onClick={() => {
                      if (!canClick) return;
                      void runAction(() =>
                        onRevealPlayerExtreme(state.viewerPlayerId, !isLowest && isHighest)
                      );
                    }}
                    title={`Số ${card.number} (Kết nối 7: ${meta?.linkHint})`}
                  >
                    <span className="na-card-corner">{card.number}</span>
                    <span className="na-card-icon">{meta?.icon}</span>
                    <span className="na-card-big">{card.number}</span>
                    {isRevealed ? (
                      <span className="na-edge-tag revealed">ĐÃ LẬT</span>
                    ) : isLowest ? (
                      <span className="na-edge-tag">NHỎ NHẤT</span>
                    ) : isHighest ? (
                      <span className="na-edge-tag">LỚN NHẤT</span>
                    ) : (
                      <span className="na-link-hint">{meta?.linkHint}</span>
                    )}
                  </button>
                );
              })
            )}
          </div>
        </section>
      </div>

      {/* Modal: Rules */}
      {showRulesModal && (
        <RulesModal initialGame="nana" onClose={() => setShowRulesModal(false)} />
      )}

      {/* Modal: Event Log */}
      {showLogModal && (
        <div className="ek-modal-backdrop" onClick={() => setShowLogModal(false)}>
          <div
            className="ek-modal-box"
            role="dialog"
            aria-modal="true"
            onClick={(e) => e.stopPropagation()}
          >
            <div className="ek-modal-header">
              <h2>📜 Nhật ký Nana (v{state.stateVersion})</h2>
              <button
                type="button"
                className="ek-pass-btn"
                onClick={() => setShowLogModal(false)}
              >
                Đóng
              </button>
            </div>
            <ul className="ek-log-list">
              {latestEvents.map((ev) => (
                <li key={ev.seq} className="ek-log-item">
                  {ev.message}
                </li>
              ))}
            </ul>
          </div>
        </div>
      )}

      {/* Modal: Game Over */}
      {state.phase === 'GameOver' && (
        <div className="ek-modal-backdrop">
          <div className="ek-modal-box" role="dialog" aria-modal="true">
            <h2>🏆 Kết thúc ván Nana (Trio)!</h2>
            <p className="ek-winner-line">
              Người chiến thắng: <strong>{winner?.displayName ?? 'Không xác định'}</strong>
            </p>
            {state.winReason && <p>{state.winReason}</p>}
            <div className="ek-modal-choices">
              {me?.isHost ? (
                <button
                  type="button"
                  className="ek-play-cta"
                  disabled={busy}
                  onClick={() => void runAction(onRestartGame)}
                >
                  Về phòng chờ (Chơi ván mới)
                </button>
              ) : (
                <p className="ek-sub-hint">Đang chờ chủ phòng tạo ván mới...</p>
              )}
              <button type="button" className="ek-pass-btn" onClick={() => void onLeaveRoom()}>
                Rời phòng
              </button>
            </div>
          </div>
        </div>
      )}
    </div>
  );
}

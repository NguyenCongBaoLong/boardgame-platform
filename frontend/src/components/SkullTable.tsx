import { useEffect, useState } from 'react';
import { RulesModal } from './RulesModal';
import type { SkullDiscType, SkullPlayerViewState } from '../types/skull';
import '../skull.css';

interface SkullTableProps {
  state: SkullPlayerViewState;
  signalRConnected: boolean;
  errorMessage: string | null;
  onPlaceDisc: (discType: SkullDiscType) => Promise<void>;
  onPlaceBid: (bidAmount: number) => Promise<void>;
  onPassBid: () => Promise<void>;
  onRevealTopDisc: (targetPlayerId: string) => Promise<void>;
  onChooseDiscToLose: (discType: SkullDiscType) => Promise<void>;
  onStartNextRound: () => Promise<void>;
  onRestartGame: () => Promise<void>;
  onLeaveRoom: () => void;
}

export function SkullTable({
  state,
  signalRConnected,
  errorMessage,
  onPlaceDisc,
  onPlaceBid,
  onPassBid,
  onRevealTopDisc,
  onChooseDiscToLose,
  onStartNextRound,
  onRestartGame,
  onLeaveRoom,
}: SkullTableProps) {
  const minBid = state.phase === 'Bidding' ? state.currentBid + 1 : 1;
  const maxBid = Math.max(minBid, state.totalDiscsOnTable);
  const [bidValue, setBidValue] = useState(minBid);
  const [showRules, setShowRules] = useState(false);
  const [showLog, setShowLog] = useState(false);

  const me = state.players.find((p) => p.id === state.viewerPlayerId);
  const isHost = Boolean(me?.isHost);
  const currentPlayerName =
    state.players.find((p) => p.id === state.currentPlayerId)?.displayName ?? 'Người chơi';
  const highestBidderName =
    state.players.find((p) => p.id === state.highestBidderId)?.displayName ?? '';

  useEffect(() => {
    setBidValue(minBid);
  }, [minBid, state.phase, state.roundNumber]);

  const canFlipTarget = (targetId: string, unrevealedCount: number) => {
    if (state.phase !== 'Revealing' || !state.isMyTurn) return false;
    if (unrevealedCount <= 0) return false;
    if (state.mustRevealOwnStackFirst && targetId !== state.viewerPlayerId) return false;
    return true;
  };

  return (
    <div className="sk-screen">
      {/* Top Bar */}
      <header className="sk-topbar">
        <div className="sk-topbar-left">
          <span className="sk-brand">💀 SKULL</span>
          <span className="sk-room-pill">Phòng: {state.roomCode}</span>
          <span className="sk-room-pill">Vòng {state.roundNumber}</span>
          <span className="sk-room-pill">🃏 Trên bàn: {state.totalDiscsOnTable} thẻ</span>
          <span className={`sk-conn-pill${signalRConnected ? ' ok' : ''}`}>
            {signalRConnected ? '● Live' : '○ Mất nối'}
          </span>
        </div>
        <div className="sk-topbar-right">
          <button type="button" className="sk-btn-ghost" onClick={() => setShowLog((v) => !v)}>
            📜 Nhật ký ({state.actionLog.length})
          </button>
          <button type="button" className="sk-btn-ghost" onClick={() => setShowRules(true)}>
            📖 Luật
          </button>
          <button type="button" className="sk-btn-ghost danger" onClick={onLeaveRoom}>
            🚪 Thoát
          </button>
        </div>
      </header>

      <main className="sk-main">
        {errorMessage && <div className="sk-error-banner">⚠️ {errorMessage}</div>}

        {/* Phase & Action Panel */}
        <section className="sk-action-panel">
          {state.phase === 'InitialPlacement' && (
            <>
              <div className="sk-phase-title">🌹 Bước 1: Đặt lá mở màn (tất cả cùng đặt bí mật)</div>
              {me?.isEliminated ? (
                <p className="sk-phase-wait">💀 Bạn đã bị loại — đang theo dõi ván đấu.</p>
              ) : !state.myHasPlacedInitial ? (
                <div className="sk-disc-picker">
                  <button
                    type="button"
                    className="sk-disc-btn flower"
                    disabled={state.myFlowersInHand <= 0}
                    onClick={() => void onPlaceDisc('Flower')}
                  >
                    <img src="/assets/skull/flower.webp" alt="Hoa" className="sk-btn-disc-thumb" />
                    <span>Đặt Hoa Hồng ({state.myFlowersInHand})</span>
                  </button>
                  <button
                    type="button"
                    className="sk-disc-btn skull"
                    disabled={!state.myHasSkullInHand}
                    onClick={() => void onPlaceDisc('Skull')}
                  >
                    <img src="/assets/skull/skull.webp" alt="Đầu Lâu" className="sk-btn-disc-thumb" />
                    <span>Đặt Đầu Lâu ({state.myHasSkullInHand ? 1 : 0})</span>
                  </button>
                </div>
              ) : (
                <p className="sk-phase-wait">
                  ✓ Bạn đã đặt lá mở màn. Đang chờ những người chơi khác...
                </p>
              )}
            </>
          )}

          {state.phase === 'PlacingOrBidding' && (
            <>
              <div className="sk-phase-title">🎯 Bước 2: Đặt thêm thẻ hoặc Bắt đầu Cược</div>
              {state.isMyTurn ? (
                <div className="sk-turn-controls">
                  {(state.myFlowersInHand > 0 || state.myHasSkullInHand) && (
                    <div className="sk-disc-picker">
                      <button
                        type="button"
                        className="sk-disc-btn flower"
                        disabled={state.myFlowersInHand <= 0}
                        onClick={() => void onPlaceDisc('Flower')}
                      >
                        <img src="/assets/skull/flower.webp" alt="Hoa" className="sk-btn-disc-thumb" />
                        <span>Úp thêm Hoa ({state.myFlowersInHand})</span>
                      </button>
                      <button
                        type="button"
                        className="sk-disc-btn skull"
                        disabled={!state.myHasSkullInHand}
                        onClick={() => void onPlaceDisc('Skull')}
                      >
                        <img src="/assets/skull/skull.webp" alt="Đầu Lâu" className="sk-btn-disc-thumb" />
                        <span>Úp thêm Đầu Lâu ({state.myHasSkullInHand ? 1 : 0})</span>
                      </button>
                    </div>
                  )}

                  <div className="sk-bid-bar">
                    <span>Hoặc thách đấu lật:</span>
                    <div className="sk-bid-stepper">
                      <button
                        type="button"
                        className="sk-step-btn"
                        disabled={bidValue <= minBid}
                        onClick={() => setBidValue((v) => Math.max(minBid, v - 1))}
                      >
                        −
                      </button>
                      <strong className="sk-bid-num">{bidValue} 🌸</strong>
                      <button
                        type="button"
                        className="sk-step-btn"
                        disabled={bidValue >= maxBid}
                        onClick={() => setBidValue((v) => Math.min(maxBid, v + 1))}
                      >
                        +
                      </button>
                    </div>
                    <button
                      type="button"
                      className="sk-btn-gold"
                      onClick={() => void onPlaceBid(bidValue)}
                    >
                      🔥 Cược {bidValue} Hoa!
                    </button>
                  </div>
                </div>
              ) : (
                <p className="sk-phase-wait">
                  ⏳ Đang chờ <strong>{currentPlayerName}</strong> đặt thêm thẻ hoặc bắt đầu cược...
                </p>
              )}
            </>
          )}

          {state.phase === 'Bidding' && (
            <>
              <div className="sk-phase-title">
                🔥 Bước 3: Đấu giá — {highestBidderName} đang cược{' '}
                <strong>{state.currentBid} 🌸</strong>
              </div>
              {state.isMyTurn ? (
                <div className="sk-bid-bar">
                  <div className="sk-bid-stepper">
                    <button
                      type="button"
                      className="sk-step-btn"
                      disabled={bidValue <= minBid}
                      onClick={() => setBidValue((v) => Math.max(minBid, v - 1))}
                    >
                      −
                    </button>
                    <strong className="sk-bid-num">{bidValue} 🌸</strong>
                    <button
                      type="button"
                      className="sk-step-btn"
                      disabled={bidValue >= maxBid}
                      onClick={() => setBidValue((v) => Math.min(maxBid, v + 1))}
                    >
                      +
                    </button>
                  </div>
                  <button
                    type="button"
                    className="sk-btn-gold"
                    disabled={bidValue > state.totalDiscsOnTable}
                    onClick={() => void onPlaceBid(bidValue)}
                  >
                    🔥 Tăng cược lên {bidValue}
                  </button>
                  <button
                    type="button"
                    className="sk-btn-ghost danger"
                    onClick={() => void onPassBid()}
                  >
                    ✋ Bỏ cược (Pass)
                  </button>
                </div>
              ) : (
                <p className="sk-phase-wait">
                  ⏳ Đang chờ <strong>{currentPlayerName}</strong> tăng cược hoặc bỏ cược...
                </p>
              )}
            </>
          )}

          {state.phase === 'Revealing' && (
            <>
              <div className="sk-phase-title">
                ⚔️ Bước 4: Lật thẻ thử thách — Tiến độ:{' '}
                <strong>
                  {state.revealedFlowersCount} / {state.currentBid} 🌸
                </strong>
              </div>
              {state.isMyTurn ? (
                <p className="sk-phase-highlight">
                  {state.mustRevealOwnStackFirst
                    ? '👇 Luật Skull: Hãy bấm vào CHỒNG THẺ CỦA CHÍNH BẠN để lật hết trước!'
                    : '👇 Bấm vào chồng thẻ của bất kỳ người chơi nào bên dưới để lật lá trên cùng!'}
                </p>
              ) : (
                <p className="sk-phase-wait">
                  ⏳ <strong>{currentPlayerName}</strong> đang lật thẻ ({state.revealedFlowersCount}
                  /{state.currentBid} 🌸)...
                </p>
              )}
            </>
          )}

          {state.phase === 'ChooseDiscToLose' && (
            <>
              <div className="sk-phase-title">
                💀 Tự trúng Đầu lâu của chính mình — Chọn 1 thẻ để bỏ vĩnh viễn!
              </div>
              {state.isMyTurn ? (
                <div className="sk-disc-picker">
                  <button
                    type="button"
                    className="sk-disc-btn flower"
                    disabled={state.myTotalFlowers <= 0}
                    onClick={() => void onChooseDiscToLose('Flower')}
                  >
                    <img src="/assets/skull/flower.webp" alt="Hoa" className="sk-btn-disc-thumb" />
                    <span>Bỏ 1 Hoa Hồng (còn {state.myTotalFlowers})</span>
                  </button>
                  <button
                    type="button"
                    className="sk-disc-btn skull"
                    disabled={!state.myHasTotalSkull}
                    onClick={() => void onChooseDiscToLose('Skull')}
                  >
                    <img src="/assets/skull/skull.webp" alt="Đầu Lâu" className="sk-btn-disc-thumb" />
                    <span>Bỏ Đầu Lâu của bạn</span>
                  </button>
                </div>
              ) : (
                <p className="sk-phase-wait">
                  ⏳ Đang chờ <strong>{currentPlayerName}</strong> chọn bỏ 1 thẻ...
                </p>
              )}
            </>
          )}

          {state.phase === 'RoundResult' && (
            <div className={`sk-result-box ${state.lastChallengeSucceeded ? 'win' : 'fail'}`}>
              <p>{state.lastRoundSummary}</p>
              <button
                type="button"
                className="sk-btn-gold"
                onClick={() => void onStartNextRound()}
              >
                ▶️ Bắt đầu Vòng {state.roundNumber + 1}
              </button>
            </div>
          )}

          {state.phase === 'GameOver' && (
            <div className="sk-result-box win">
              <h2>🏆 KẾT THÚC VÁN ĐẤU!</h2>
              <p>{state.winSummary}</p>
              {isHost && (
                <button type="button" className="sk-btn-gold" onClick={() => void onRestartGame()}>
                  🔄 Chơi ván Skull mới
                </button>
              )}
            </div>
          )}
        </section>

        {/* Players Table Grid */}
        <section className="sk-players-grid">
          {state.players.map((p) => {
            const isMe = p.id === state.viewerPlayerId;
            const clickable = canFlipTarget(p.id, p.unrevealedCount);
            return (
              <div
                key={p.id}
                onClick={() => clickable && void onRevealTopDisc(p.id)}
                role={clickable ? 'button' : undefined}
                tabIndex={clickable ? 0 : undefined}
                className={[
                  'sk-player-mat',
                  isMe ? 'is-me' : '',
                  p.isCurrentTurn ? 'active-turn' : '',
                  p.isEliminated ? 'eliminated' : '',
                  clickable ? 'can-flip' : '',
                ]
                  .filter(Boolean)
                  .join(' ')}
              >
                <div className="sk-mat-head">
                  <span className="sk-mat-name">
                    {p.isCurrentTurn ? '▶ ' : ''}
                    {p.isBot ? '🤖 ' : ''}
                    {p.displayName}
                    {isMe ? ' (Bạn)' : ''}
                  </span>
                  <span className="sk-mat-pts">
                    {Array.from({ length: 2 }).map((_, i) => (
                      <span key={i} className={`sk-point-rose${i < p.points ? ' earned' : ''}`}>
                        🌹
                      </span>
                    ))}
                  </span>
                </div>

                <div className="sk-mat-meta">
                  <span>Còn: {p.totalDiscCount}/4 thẻ</span>
                  <span>Trên tay: {p.handCount}</span>
                  {p.isHighestBidder && <span className="sk-tag bid">🔥 Cược {state.currentBid}</span>}
                  {p.hasPassedBid && state.phase === 'Bidding' && (
                    <span className="sk-tag pass">✋ Pass</span>
                  )}
                  {p.isEliminated && <span className="sk-tag out">💀 Bị loại</span>}
                </div>

                {/* Coaster Stack Visualization */}
                <div className="sk-stack-area">
                  {p.stack.length === 0 ? (
                    <div className="sk-stack-empty">Chưa đặt thẻ</div>
                  ) : (
                    <div className="sk-stack-discs">
                      {p.stack.map((slot, idx) => {
                        const isTopUnrevealed =
                          !slot.isRevealed &&
                          idx === p.stack.map((s) => s.isRevealed).lastIndexOf(false);
                        return (
                          <div
                            key={idx}
                            className={[
                              'sk-coaster',
                              slot.isRevealed ? 'revealed' : 'facedown',
                              slot.type === 'Flower'
                                ? 'is-flower'
                                : slot.type === 'Skull'
                                  ? 'is-skull'
                                  : 'is-hidden',
                              isTopUnrevealed && clickable ? 'pulse-flip' : '',
                            ]
                              .filter(Boolean)
                              .join(' ')}
                            title={
                              slot.isRevealed
                                ? slot.type === 'Flower'
                                  ? 'Hoa Hồng (đã lật)'
                                  : 'Đầu Lâu (đã lật)'
                                : slot.type
                                  ? `Thẻ úp của bạn: ${slot.type === 'Flower' ? 'Hoa Hồng' : 'Đầu Lâu'}`
                                  : 'Thẻ úp bí mật'
                            }
                          >
                            {slot.isRevealed ? (
                              <img
                                src={
                                  slot.type === 'Flower'
                                    ? '/assets/skull/flower.webp'
                                    : '/assets/skull/skull.webp'
                                }
                                alt={slot.type === 'Flower' ? 'Hoa Hồng' : 'Đầu Lâu'}
                                className="sk-coaster-img"
                              />
                            ) : slot.type ? (
                              <span className="sk-peek-own">
                                <img
                                  src={
                                    slot.type === 'Flower'
                                      ? '/assets/skull/flower.webp'
                                      : '/assets/skull/skull.webp'
                                  }
                                  alt={slot.type === 'Flower' ? 'Hoa Hồng úp' : 'Đầu Lâu úp'}
                                  className="sk-coaster-img own-facedown"
                                />
                                <small className="sk-peek-badge">ÚP</small>
                              </span>
                            ) : (
                              <span className="sk-coaster-back" aria-hidden="true">✦</span>
                            )}
                          </div>
                        );
                      })}
                    </div>
                  )}
                </div>

                {clickable && <div className="sk-flip-cta">👆 Bấm để lật lá trên cùng</div>}
              </div>
            );
          })}
        </section>

        {showLog && (
          <section className="sk-log-panel">
            <h3>📜 Nhật ký ván đấu</h3>
            <div className="sk-log-list">
              {[...state.actionLog].reverse().map((line, i) => (
                <div key={i} className="sk-log-item">
                  {line}
                </div>
              ))}
            </div>
          </section>
        )}
      </main>

      {showRules && <RulesModal initialGame="skull" onClose={() => setShowRules(false)} />}
    </div>
  );
}

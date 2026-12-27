import { useEffect, useState, type CSSProperties } from 'react';
import { RulesModal } from './RulesModal';
import {
  ALL_GEMS,
  BASIC_GEMS,
  GEM_META,
  getCardCosts,
  getCityReqs,
  getNobleReqs,
  type SplendorCard,
  type SplendorGem,
  type SplendorMarketCardDto,
  type SplendorPlayerViewState,
} from '../types/splendor';
import '../splendor.css';

const SPLENDOR_GEM_ART: Record<SplendorGem, string> = {
  White: '/assets/splendor/diamond.webp',
  Blue: '/assets/splendor/sapphire.svg',
  Green: '/assets/splendor/emerald.svg',
  Red: '/assets/splendor/ruby.svg',
  Black: '/assets/splendor/onyx.svg',
  Gold: '/assets/splendor/diamond.webp',
};

interface SplendorTableProps {
  state: SplendorPlayerViewState;
  signalRConnected: boolean;
  errorMessage: string | null;
  onTakeDifferentGems: (gems: SplendorGem[]) => Promise<void>;
  onTakeTwoSameGems: (gem: SplendorGem) => Promise<void>;
  onReserveCard: (marketCardId: string | null, blindTier: number | null) => Promise<void>;
  onBuyCard: (cardId: string) => Promise<void>;
  onDiscardToken: (gem: SplendorGem) => Promise<void>;
  onChooseNoble: (nobleId: string) => Promise<void>;
  onRestartGame: () => Promise<void>;
  onLeaveRoom: () => void;
}

export function SplendorTable({
  state,
  signalRConnected,
  errorMessage,
  onTakeDifferentGems,
  onTakeTwoSameGems,
  onReserveCard,
  onBuyCard,
  onDiscardToken,
  onChooseNoble,
  onRestartGame,
  onLeaveRoom,
}: SplendorTableProps) {
  const [selectedGems, setSelectedGems] = useState<SplendorGem[]>([]);
  const [inspectedCard, setInspectedCard] = useState<{
    card: SplendorCard;
    canAfford: boolean;
    fromReserved: boolean;
  } | null>(null);
  const [showRules, setShowRules] = useState(false);
  const [showLog, setShowLog] = useState(false);

  const me = state.players.find((p) => p.id === state.viewerPlayerId);
  const isHost = Boolean(me?.isHost);
  const canAct = state.isMyTurn && state.phase === 'PlayerTurn';
  const currentPlayerName =
    state.players.find((p) => p.id === state.currentPlayerId)?.displayName ?? 'Người chơi';

  useEffect(() => {
    setSelectedGems([]);
    setInspectedCard(null);
  }, [state.currentPlayerId, state.turnNumber, state.phase]);

  const handleBankGemClick = (gem: SplendorGem) => {
    if (!canAct || gem === 'Gold') return;
    if ((state.bank[gem] ?? 0) <= 0) return;

    setSelectedGems((prev) => {
      // If clicking the same gem when only 1 of it is selected -> take 2 same (if bank >= 4)
      if (prev.length === 1 && prev[0] === gem) {
        if ((state.bank[gem] ?? 0) >= 4) {
          return [gem, gem];
        }
        return [];
      }
      // If already 2 same selected and clicking it again -> clear
      if (prev.length === 2 && prev[0] === gem && prev[1] === gem) {
        return [];
      }
      // If switching from 2-same mode to a different gem -> start fresh
      if (prev.length === 2 && prev[0] === prev[1]) {
        return [gem];
      }
      // Toggle in 3-different mode
      if (prev.includes(gem)) {
        return prev.filter((g) => g !== gem);
      }
      if (prev.length >= 3) return prev;
      return [...prev, gem];
    });
  };

  const isTwoSameSelected =
    selectedGems.length === 2 && selectedGems[0] === selectedGems[1];
  const availableBasicColors = BASIC_GEMS.filter((g) => (state.bank[g] ?? 0) > 0).length;
  const requiredDifferentCount = Math.min(3, availableBasicColors);
  const canConfirmGems =
    canAct &&
    (isTwoSameSelected ||
      (selectedGems.length > 0 && selectedGems.length === requiredDifferentCount));

  const handleConfirmGems = async () => {
    if (!canConfirmGems) return;
    if (isTwoSameSelected) {
      await onTakeTwoSameGems(selectedGems[0]);
    } else {
      await onTakeDifferentGems(selectedGems);
    }
    setSelectedGems([]);
  };

  const renderTierRow = (
    tier: number,
    deckCount: number,
    cards: SplendorMarketCardDto[],
    tierLabel: string
  ) => (
    <div key={tier} className={`sp-tier-row tier-${tier}`}>
      <button
        type="button"
        className={`sp-deck-pile tier-${tier}`}
        disabled={!canAct || deckCount === 0 || (me?.reservedCards.length ?? 0) >= 3}
        onClick={() => void onReserveCard(null, tier)}
        title={
          canAct
            ? `Đặt cọc úp 1 thẻ Cấp ${tier} (+1 Vàng)`
            : `Chồng bài Cấp ${tier} (còn ${deckCount} lá)`
        }
      >
        <span className="sp-deck-tier">{tierLabel}</span>
        <strong className="sp-deck-count">{deckCount}</strong>
        <span className="sp-deck-sub">Đặt cọc úp</span>
      </button>

      {cards.map((slot, idx) => {
        if (!slot.card) {
          return <div key={idx} className="sp-card-empty" />;
        }
        const c = slot.card;
        const bonusMeta = GEM_META[c.bonusGem];
        const costs = getCardCosts(c);
        return (
          <button
            key={c.id}
            type="button"
            className={`sp-dev-card has-art ${bonusMeta.colorClass}${slot.canAfford && canAct ? ' affordable' : ''}`}
            style={{ '--card-art': `url('${SPLENDOR_GEM_ART[c.bonusGem]}')` } as CSSProperties}
            onClick={() =>
              setInspectedCard({ card: c, canAfford: slot.canAfford, fromReserved: false })
            }
          >
            <div className="sp-card-top">
              <span className="sp-card-pts">{c.points > 0 ? c.points : ''}</span>
              <span className={`sp-bonus-gem ${bonusMeta.colorClass}`} title={bonusMeta.label}>
                {bonusMeta.emoji}
              </span>
            </div>
            <div className="sp-card-costs">
              {costs.map((cost) => (
                <span key={cost.gem} className={`sp-cost-dot ${GEM_META[cost.gem].colorClass}`}>
                  {cost.count}
                </span>
              ))}
            </div>
          </button>
        );
      })}
    </div>
  );

  return (
    <div className="sp-screen">
      {/* Top Bar */}
      <header className="sp-topbar">
        <div className="sp-topbar-left">
          <span className="sp-brand">💎 SPLENDOR</span>
          <span className="sp-room-pill">Phòng: {state.roomCode}</span>
          <span className="sp-room-pill">Vòng {state.turnNumber}</span>
          {state.isFinalRound && <span className="sp-final-pill">🔥 VÒNG CUỐI!</span>}
          <span className={`sp-conn-pill${signalRConnected ? ' ok' : ''}`}>
            {signalRConnected ? '● Live' : '○ Mất nối'}
          </span>
        </div>
        <div className="sp-topbar-right">
          <button type="button" className="sp-btn-ghost" onClick={() => setShowLog((v) => !v)}>
            📜 Nhật ký ({state.actionLog.length})
          </button>
          <button type="button" className="sp-btn-ghost" onClick={() => setShowRules(true)}>
            📖 Luật
          </button>
          <button type="button" className="sp-btn-ghost danger" onClick={onLeaveRoom}>
            🚪 Thoát
          </button>
        </div>
      </header>

      <main className="sp-main">
        {/* Turn Banner */}
        <section className={`sp-turn-banner${state.isMyTurn ? ' my-turn' : ''}`}>
          {state.phase === 'GameOver' ? (
            <div className="sp-gameover-row">
              <strong>{state.winSummary}</strong>
              {isHost && (
                <button type="button" className="sp-btn-gold" onClick={() => void onRestartGame()}>
                  🔄 Chơi ván mới
                </button>
              )}
            </div>
          ) : state.isMyTurn ? (
            <span>
              ✨ <strong>Lượt của bạn!</strong> Hãy chọn lấy đá quý (3 khác màu / 2 cùng màu), bấm
              vào thẻ để Mua hoặc Đặt cọc.
            </span>
          ) : (
            <span>
              ⏳ Đang là lượt của <strong>{currentPlayerName}</strong>...
            </span>
          )}
        </section>

        {errorMessage && <div className="sp-error-banner">⚠️ {errorMessage}</div>}

        {/* Discard Excess Tokens Prompt (>10) */}
        {state.phase === 'DiscardExcessTokens' && state.isMyTurn && me && (
          <section className="sp-prompt-box">
            <h3>
              ↩️ Bạn đang giữ {me.totalTokens}/10 viên đá — hãy bấm trả lại{' '}
              <strong>{state.excessTokensToDiscard}</strong> viên:
            </h3>
            <div className="sp-discard-row">
              {ALL_GEMS.filter((g) => (me.tokens[g] ?? 0) > 0).map((g) => (
                <button
                  key={g}
                  type="button"
                  className={`sp-gem-chip ${GEM_META[g].colorClass}`}
                  onClick={() => void onDiscardToken(g)}
                >
                  <span>{GEM_META[g].emoji}</span>
                  <strong>{me.tokens[g]}</strong>
                  <small>Trả 1</small>
                </button>
              ))}
            </div>
          </section>
        )}

        {/* Choose Noble Prompt */}
        {state.phase === 'ChooseNoble' && state.isMyTurn && (
          <section className="sp-prompt-box">
            <h3>👑 Bạn đủ điều kiện đón nhiều Quý tộc — hãy chọn 1 Quý tộc (+3 điểm):</h3>
            <div className="sp-nobles-row">
              {state.pendingChoiceNobles.map((n) => (
                <button
                  key={n.id}
                  type="button"
                  className="sp-noble-card selectable"
                  onClick={() => void onChooseNoble(n.id)}
                >
                  <div className="sp-noble-top">
                    <strong>+{n.points}</strong>
                    <span>👑 {n.name}</span>
                  </div>
                  <div className="sp-noble-reqs">
                    {getNobleReqs(n).map((r) => (
                      <span key={r.gem} className={`sp-req-pill ${GEM_META[r.gem].colorClass}`}>
                        {r.count}
                      </span>
                    ))}
                  </div>
                </button>
              ))}
            </div>
          </section>
        )}

        {/* Nobles Row (Core) OR Cities Row (Cities of Splendor Expansion) */}
        {state.citiesEnabled ? (
          <section className="sp-nobles-strip">
            <div className="sp-strip-title">
              🏛️ Cities of Splendor — Chinh phục 1 Thành phố để mở Vòng cuối &amp; Chiến thắng!
            </div>
            <div className="sp-nobles-row">
              {state.availableCities.length === 0 ? (
                <span className="sp-muted-note">Tất cả Thành phố đã có chủ!</span>
              ) : (
                state.availableCities.map((c) => (
                  <div key={c.id} className="sp-noble-card">
                    <div className="sp-noble-top">
                      <strong>🎯 {c.reqPoints}đ</strong>
                      <span>🏛️ {c.name}</span>
                    </div>
                    <div className="sp-noble-reqs">
                      {getCityReqs(c).map((r) => (
                        <span key={r.gem} className={`sp-req-pill ${GEM_META[r.gem].colorClass}`}>
                          {r.count}
                        </span>
                      ))}
                    </div>
                  </div>
                ))
              )}
            </div>
          </section>
        ) : (
          <section className="sp-nobles-strip">
            <div className="sp-strip-title">👑 Quý tộc (+3 điểm Uy tín)</div>
            <div className="sp-nobles-row">
              {state.availableNobles.length === 0 ? (
                <span className="sp-muted-note">Tất cả Quý tộc đã có chủ!</span>
              ) : (
                state.availableNobles.map((n) => (
                  <div key={n.id} className="sp-noble-card">
                    <div className="sp-noble-top">
                      <strong>+{n.points}</strong>
                      <span>{n.name}</span>
                    </div>
                    <div className="sp-noble-reqs">
                      {getNobleReqs(n).map((r) => (
                        <span key={r.gem} className={`sp-req-pill ${GEM_META[r.gem].colorClass}`}>
                          {r.count}
                        </span>
                      ))}
                    </div>
                  </div>
                ))
              )}
            </div>
          </section>
        )}

        {/* Main Board: 3 Card Tiers + Gem Bank */}
        <div className="sp-board-layout">
          <section className="sp-market-board">
            {renderTierRow(3, state.deckTier3Count, state.marketTier3, 'CẤP III')}
            {renderTierRow(2, state.deckTier2Count, state.marketTier2, 'CẤP II')}
            {renderTierRow(1, state.deckTier1Count, state.marketTier1, 'CẤP I')}
          </section>

          <aside className="sp-bank-panel">
            <h3>🏦 Ngân hàng đá quý</h3>
            <p className="sp-bank-hint">
              Chạm 3 màu khác nhau — hoặc chạm <strong>2 lần cùng 1 màu</strong> (khi còn ≥ 4 viên)
              để lấy 2 viên.
            </p>
            <div className="sp-bank-grid">
              {ALL_GEMS.map((gem) => {
                const count = state.bank[gem] ?? 0;
                const selCount = selectedGems.filter((g) => g === gem).length;
                const isGold = gem === 'Gold';
                return (
                  <button
                    key={gem}
                    type="button"
                    disabled={!canAct || isGold || count <= 0}
                    className={`sp-gem-chip ${GEM_META[gem].colorClass}${selCount > 0 ? ' selected' : ''}`}
                    onClick={() => handleBankGemClick(gem)}
                  >
                    <span className="sp-gem-emoji">{GEM_META[gem].emoji}</span>
                    <span className="sp-gem-name">{GEM_META[gem].short}</span>
                    <strong className="sp-gem-count">{count}</strong>
                    {selCount > 0 && <span className="sp-sel-badge">+{selCount}</span>}
                  </button>
                );
              })}
            </div>

            {selectedGems.length > 0 && (
              <div className="sp-bank-actions">
                <button
                  type="button"
                  className="sp-btn-primary"
                  disabled={!canConfirmGems}
                  onClick={() => void handleConfirmGems()}
                >
                  ✅ Lấy {selectedGems.map((g) => GEM_META[g].emoji).join(' ')}
                </button>
                <button
                  type="button"
                  className="sp-btn-ghost"
                  onClick={() => setSelectedGems([])}
                >
                  Huỷ chọn
                </button>
              </div>
            )}
          </aside>
        </div>

        {/* Players Dashboard */}
        <section className="sp-players-grid">
          {state.players.map((p) => {
            const isMe = p.id === state.viewerPlayerId;
            return (
              <div
                key={p.id}
                className={`sp-player-box${p.isCurrentTurn ? ' active-turn' : ''}${isMe ? ' is-me' : ''}`}
              >
                <div className="sp-player-head">
                  <span className="sp-player-name">
                    {p.isCurrentTurn ? '▶ ' : ''}
                    {p.isBot ? '🤖 ' : ''}
                    {p.displayName}
                    {isMe ? ' (Bạn)' : ''}
                  </span>
                  <span className="sp-player-pts">⭐ {p.prestigePoints}đ</span>
                </div>

                <div className="sp-player-sub">
                  <span>Thẻ: {p.purchasedCount}</span>
                  <span>Đá: {p.totalTokens}/10</span>
                  {state.citiesEnabled ? (
                    <span>{p.claimedCity ? `🏛️ ${p.claimedCity.name}` : 'Chưa có Thành phố'}</span>
                  ) : (
                    <span>Quý tộc: {p.nobles.length}</span>
                  )}
                </div>

                {/* Gem Bonuses + Tokens Table */}
                <div className="sp-player-gems">
                  {ALL_GEMS.map((g) => {
                    const bonus = g === 'Gold' ? 0 : (p.bonuses[g] ?? 0);
                    const tok = p.tokens[g] ?? 0;
                    return (
                      <div key={g} className={`sp-mini-gem ${GEM_META[g].colorClass}`}>
                        <span className="sp-mini-bonus" title="Thưởng từ thẻ (giảm giá vĩnh viễn)">
                          {g === 'Gold' ? '🪙' : `+${bonus}`}
                        </span>
                        <strong className="sp-mini-tok" title="Đá quý đang cầm">
                          {tok}
                        </strong>
                      </div>
                    );
                  })}
                </div>

                {/* Reserved Cards */}
                {p.reservedCards.length > 0 && (
                  <div className="sp-reserved-strip">
                    <span className="sp-reserved-label">📌 Đặt cọc ({p.reservedCards.length}/3):</span>
                    <div className="sp-reserved-list">
                      {p.reservedCards.map((r) =>
                        r.isBlindHidden || !r.card ? (
                          <div key={r.cardId} className="sp-reserved-blind">
                            Úp Cấp {r.tier}
                          </div>
                        ) : (
                          <button
                            key={r.cardId}
                            type="button"
                            className={`sp-reserved-chip ${GEM_META[r.card.bonusGem].colorClass}${r.canAfford && isMe && canAct ? ' affordable' : ''}`}
                            onClick={() =>
                              isMe &&
                              setInspectedCard({
                                card: r.card!,
                                canAfford: r.canAfford,
                                fromReserved: true,
                              })
                            }
                          >
                            <span>
                              {GEM_META[r.card.bonusGem].emoji}{' '}
                              {r.card.points > 0 ? `${r.card.points}đ` : '0đ'}
                            </span>
                            <small>
                              {getCardCosts(r.card)
                                .map((c) => `${c.count}${GEM_META[c.gem].emoji}`)
                                .join(' ')}
                            </small>
                          </button>
                        )
                      )}
                    </div>
                  </div>
                )}
              </div>
            );
          })}
        </section>

        {showLog && (
          <section className="sp-log-panel">
            <h3>📜 Nhật ký ván đấu</h3>
            <div className="sp-log-list">
              {[...state.actionLog].reverse().map((line, i) => (
                <div key={i} className="sp-log-item">
                  {line}
                </div>
              ))}
            </div>
          </section>
        )}
      </main>

      {/* Card Action Modal */}
      {inspectedCard && (
        <div className="sp-modal-backdrop" onClick={() => setInspectedCard(null)}>
          <div className="sp-modal-box" onClick={(e) => e.stopPropagation()}>
            <div className="sp-modal-head">
              <h3>
                Thẻ Cấp {inspectedCard.card.tier} — {GEM_META[inspectedCard.card.bonusGem].emoji}{' '}
                {GEM_META[inspectedCard.card.bonusGem].label}
              </h3>
              <button
                type="button"
                className="sp-btn-ghost"
                onClick={() => setInspectedCard(null)}
              >
                ✕
              </button>
            </div>

            <div className="sp-modal-card-info">
              <div className="sp-modal-pts">
                ⭐ Điểm Uy tín: <strong>+{inspectedCard.card.points}</strong>
              </div>
              <div className="sp-modal-costs">
                <span>Chi phí:</span>
                {getCardCosts(inspectedCard.card).map((c) => (
                  <span key={c.gem} className={`sp-cost-pill ${GEM_META[c.gem].colorClass}`}>
                    {GEM_META[c.gem].emoji} {c.count} {GEM_META[c.gem].short}
                  </span>
                ))}
              </div>
            </div>

            {canAct ? (
              <div className="sp-modal-actions">
                <button
                  type="button"
                  className="sp-btn-primary"
                  disabled={!inspectedCard.canAfford}
                  onClick={async () => {
                    await onBuyCard(inspectedCard.card.id);
                    setInspectedCard(null);
                  }}
                >
                  {inspectedCard.canAfford
                    ? '✨ Mua thẻ này'
                    : 'Chưa đủ đá quý để mua'}
                </button>
                {!inspectedCard.fromReserved && (
                  <button
                    type="button"
                    className="sp-btn-gold"
                    disabled={(me?.reservedCards.length ?? 0) >= 3}
                    onClick={async () => {
                      await onReserveCard(inspectedCard.card.id, null);
                      setInspectedCard(null);
                    }}
                  >
                    📌 Đặt cọc (+1 🪙 Vàng)
                  </button>
                )}
              </div>
            ) : (
              <p className="sp-muted-note">Đợi tới lượt bạn để mua hoặc đặt cọc thẻ này.</p>
            )}
          </div>
        </div>
      )}

      {showRules && <RulesModal initialGame="splendor" onClose={() => setShowRules(false)} />}
    </div>
  );
}

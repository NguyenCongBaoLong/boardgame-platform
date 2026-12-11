import { useEffect, useMemo, useRef, useState, type PointerEvent as ReactPointerEvent } from 'react';
import {
  BANG_CARD_META,
  BANG_ROLE_META,
  type BangCard,
  type BangPlayerPublicView,
  type BangPlayerViewState,
} from '../types/bang';
import { BangCardView } from './BangCardView';
import { RulesModal } from './RulesModal';
import '../bang.css';

interface BangTableProps {
  state: BangPlayerViewState;
  signalRConnected: boolean;
  errorMessage: string | null;
  onChooseCharacter: (characterId: string) => Promise<void>;
  onPlayCard: (
    cardId: string,
    targetPlayerId?: string | null,
    targetEquipmentCardId?: string | null
  ) => Promise<void>;
  onRespondUseBarrel: () => Promise<void>;
  onRespondPlayCard: (cardId: string) => Promise<void>;
  onRespondTakeHit: () => Promise<void>;
  onPickGeneralStoreCard: (cardId: string) => Promise<void>;
  onEndTurn: () => Promise<void>;
  onDiscardCard: (cardId: string) => Promise<void>;
  onSidKetchumHeal: (cardId1: string, cardId2: string) => Promise<void>;
  onRestartGame: () => Promise<void>;
  onLeaveRoom: () => Promise<void>;
}

export function BangTable({
  state,
  signalRConnected,
  errorMessage,
  onChooseCharacter,
  onPlayCard,
  onRespondUseBarrel,
  onRespondPlayCard,
  onRespondTakeHit,
  onPickGeneralStoreCard,
  onEndTurn,
  onDiscardCard,
  onSidKetchumHeal,
  onRestartGame,
  onLeaveRoom,
}: BangTableProps) {
  const [selectedCardId, setSelectedCardId] = useState<string | null>(null);
  const [sidHealOpen, setSidHealOpen] = useState(false);
  const [sidHealIds, setSidHealIds] = useState<string[]>([]);
  const [targetingCard, setTargetingCard] = useState<BangCard | null>(null);
  const [zoomedCard, setZoomedCard] = useState<BangCard | null>(null);
  const [inspectedPlayerId, setInspectedPlayerId] = useState<string | null>(null);
  const [hideMyRole, setHideMyRole] = useState(false);
  const [showLogModal, setShowLogModal] = useState(false);
  const [showRulesModal, setShowRulesModal] = useState(false);
  const [handOrderIds, setHandOrderIds] = useState<string[]>([]);
  const [handContainerWidth, setHandContainerWidth] = useState<number>(0);
  const [draggingCardId, setDraggingCardId] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  const handStripRef = useRef<HTMLDivElement | null>(null);
  const cardRefs = useRef<Record<string, HTMLButtonElement | null>>({});
  const longPressTimerRef = useRef<number | null>(null);
  const dragSessionRef = useRef<{
    cardId: string;
    pointerId: number;
    startX: number;
    startY: number;
    mode: 'pending' | 'dragging';
  } | null>(null);
  const suppressClickRef = useRef(false);
  const lastTapRef = useRef<{ cardId: string; timeMs: number } | null>(null);

  useEffect(() => {
    setSelectedCardId(null);
    setTargetingCard(null);
  }, [state.stateVersion, state.phase]);

  useEffect(() => {
    const currentIds = state.myHand.map((c) => c.id);
    const currentSet = new Set(currentIds);
    setHandOrderIds((prev) => {
      const kept = prev.filter((id) => currentSet.has(id));
      const keptSet = new Set(kept);
      const added = currentIds.filter((id) => !keptSet.has(id));
      return [...kept, ...added];
    });
  }, [state.myHand]);

  useEffect(() => {
    const el = handStripRef.current;
    if (!el) return;
    const updateWidth = () => setHandContainerWidth(el.clientWidth);
    updateWidth();
    if (typeof ResizeObserver !== 'undefined') {
      const observer = new ResizeObserver(updateWidth);
      observer.observe(el);
      return () => observer.disconnect();
    }
    window.addEventListener('resize', updateWidth);
    return () => window.removeEventListener('resize', updateWidth);
  }, []);

  const clearLongPressTimer = () => {
    if (longPressTimerRef.current !== null) {
      window.clearTimeout(longPressTimerRef.current);
      longPressTimerRef.current = null;
    }
  };

  useEffect(() => {
    const onMove = (e: PointerEvent) => {
      const session = dragSessionRef.current;
      if (!session || session.pointerId !== e.pointerId) return;

      if (session.mode === 'pending') {
        if (Math.abs(e.clientX - session.startX) > 10 || Math.abs(e.clientY - session.startY) > 10) {
          clearLongPressTimer();
          dragSessionRef.current = null;
        }
        return;
      }

      setHandOrderIds((prev) => {
        const fromIndex = prev.indexOf(session.cardId);
        if (fromIndex === -1) return prev;
        let targetIndex = fromIndex;
        for (let i = 0; i < prev.length; i++) {
          const el = cardRefs.current[prev[i]];
          if (!el) continue;
          const rect = el.getBoundingClientRect();
          const centerX = rect.left + rect.width / 2;
          if (i < fromIndex && e.clientX < centerX) {
            targetIndex = i;
            break;
          }
          if (i > fromIndex && e.clientX > centerX) {
            targetIndex = i;
          }
        }
        if (targetIndex === fromIndex) return prev;
        const next = [...prev];
        const [moved] = next.splice(fromIndex, 1);
        next.splice(targetIndex, 0, moved);
        return next;
      });
    };

    const onEnd = (e: PointerEvent) => {
      const session = dragSessionRef.current;
      if (!session || session.pointerId !== e.pointerId) return;
      clearLongPressTimer();
      const wasDragging = session.mode === 'dragging';
      dragSessionRef.current = null;
      setDraggingCardId(null);
      if (wasDragging) {
        window.setTimeout(() => {
          suppressClickRef.current = false;
        }, 50);
      }
    };

    window.addEventListener('pointermove', onMove, { passive: true });
    window.addEventListener('pointerup', onEnd);
    window.addEventListener('pointercancel', onEnd);
    return () => {
      clearLongPressTimer();
      window.removeEventListener('pointermove', onMove);
      window.removeEventListener('pointerup', onEnd);
      window.removeEventListener('pointercancel', onEnd);
    };
  }, []);

  const me = state.players.find((p) => p.playerId === state.viewerPlayerId);
  const opponents = state.players.filter((p) => p.playerId !== state.viewerPlayerId);
  const currentPlayer = state.players.find((p) => p.playerId === state.currentTurnPlayerId);

  const isMyPlayTurn =
    state.phase === 'TurnPlay' &&
    state.currentTurnPlayerId === state.viewerPlayerId &&
    Boolean(me?.isAlive);

  const isMyDiscardTurn =
    state.phase === 'TurnDiscard' && state.currentTurnPlayerId === state.viewerPlayerId;

  const isMyResponseTurn =
    state.phase === 'PendingResponse' &&
    state.pendingResponse?.targetPlayerId === state.viewerPlayerId;

  const isMyStoreTurn =
    state.phase === 'PendingGeneralStore' &&
    state.generalStore?.currentPickerPlayerId === state.viewerPlayerId;

  const orderedHand = useMemo(() => {
    const byId = new Map(state.myHand.map((c) => [c.id, c]));
    const result: BangCard[] = [];
    for (const id of handOrderIds) {
      const c = byId.get(id);
      if (c) {
        result.push(c);
        byId.delete(id);
      }
    }
    for (const rest of byId.values()) result.push(rest);
    return result;
  }, [state.myHand, handOrderIds]);

  const handOverlapMarginPx = useMemo(() => {
    const count = orderedHand.length;
    if (count <= 1 || handContainerWidth <= 0) return 0;
    const cardW = handContainerWidth < 430 ? 96 : 114;
    const usable = Math.max(200, handContainerWidth - 16);
    if (count * cardW + (count - 1) * 4 <= usable) return 4;
    const step = (usable - cardW) / (count - 1);
    return Math.max(-(cardW - 22), Math.floor(step - cardW));
  }, [orderedHand.length, handContainerWidth]);

  const selectedCard = useMemo(
    () => orderedHand.find((c) => c.id === selectedCardId) ?? null,
    [orderedHand, selectedCardId]
  );

  const runAction = async (fn: () => Promise<void>) => {
    if (busy) return;
    setBusy(true);
    try {
      await fn();
    } finally {
      setBusy(false);
    }
  };

  const handleCardPointerDown = (cardId: string, e: ReactPointerEvent<HTMLButtonElement>) => {
    if (e.button !== 0 && e.pointerType === 'mouse') return;
    clearLongPressTimer();
    dragSessionRef.current = {
      cardId,
      pointerId: e.pointerId,
      startX: e.clientX,
      startY: e.clientY,
      mode: 'pending',
    };
    longPressTimerRef.current = window.setTimeout(() => {
      const s = dragSessionRef.current;
      if (!s || s.cardId !== cardId || s.mode !== 'pending') return;
      s.mode = 'dragging';
      suppressClickRef.current = true;
      setDraggingCardId(cardId);
      if (typeof navigator !== 'undefined' && 'vibrate' in navigator) {
        navigator.vibrate(15);
      }
    }, 180);
  };

  const handleCardClick = (card: BangCard) => {
    if (suppressClickRef.current) {
      suppressClickRef.current = false;
      return;
    }
    if (busy) return;

    const now = Date.now();
    if (
      lastTapRef.current &&
      lastTapRef.current.cardId === card.id &&
      now - lastTapRef.current.timeMs < 300
    ) {
      lastTapRef.current = null;
      setZoomedCard(card);
      return;
    }
    lastTapRef.current = { cardId: card.id, timeMs: now };

    setSelectedCardId((prev) => (prev === card.id ? null : card.id));
  };

  const handleTriggerPlaySelected = () => {
    if (!selectedCard || busy) return;

    if (isMyDiscardTurn) {
      void runAction(() => onDiscardCard(selectedCard.id));
      return;
    }

    if (isMyResponseTurn) {
      void runAction(() => onRespondPlayCard(selectedCard.id));
      return;
    }

    if (!isMyPlayTurn) return;

    const isCalamityBang =
      me?.characterId === 'CalamityJanet' && selectedCard.type === 'Missed';
    const meta = BANG_CARD_META[selectedCard.type];

    if (meta.needsTarget || isCalamityBang) {
      setTargetingCard(selectedCard);
      return;
    }

    void runAction(() => onPlayCard(selectedCard.id));
  };

  const eligibleTargetsForCard = (card: BangCard): BangPlayerPublicView[] => {
    const aliveOpps = opponents.filter((o) => o.isAlive);
    if (card.type === 'Bang' || (card.type === 'Missed' && me?.characterId === 'CalamityJanet')) {
      return aliveOpps.filter((o) => (o.distanceFromViewer ?? 99) <= state.viewerWeaponRange);
    }
    if (card.type === 'Panic' || card.type === 'Punch') {
      return aliveOpps.filter((o) => (o.distanceFromViewer ?? 99) <= 1);
    }
    if (card.type === 'Jail') {
      return aliveOpps.filter((o) => o.revealedRole !== 'Sheriff');
    }
    if (card.type === 'Tequila') {
      return me?.isAlive ? [me, ...aliveOpps] : aliveOpps;
    }
    return aliveOpps;
  };

  const myRoleInfo = state.myRole ? BANG_ROLE_META[state.myRole] : null;
  const latestEvents = [...state.eventLog].reverse();
  const lastEvent = latestEvents[0];

  const responseKindLabel = (kind: string) =>
    kind === 'BangAttack'
      ? 'BANG!'
      : kind === 'GatlingAttack'
        ? 'Gatling'
        : kind === 'IndiansAttack'
          ? 'Indians!'
          : 'Duel';

  return (
    <div className="bg-shell">
      <div className="bg-frame">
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
            <span className="ek-room-chip">🤠 BANG! · {state.roomCode}</span>
            <span
              className={`ek-circle-btn ek-status-circle ${signalRConnected ? 'is-online' : 'is-offline'}`}
            >
              {signalRConnected ? '⚡' : '📡'}
            </span>
            <button
              type="button"
              className="ek-circle-btn"
              title="Xem luật chơi BANG!"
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

        {/* Opponents Grid */}
        <section className="bg-opponents-grid" aria-label="Đối thủ">
          {opponents.map((opp) => {
            const roleMeta = opp.revealedRole ? BANG_ROLE_META[opp.revealedRole] : null;
            const eqTotal = (opp.weapon ? 1 : 0) + opp.equipment.length;
            return (
              <article
                key={opp.playerId}
                className={`bg-opp-card${opp.isCurrentTurn ? ' is-turn' : ''}${!opp.isAlive ? ' is-dead' : ''}`}
              >
                <div className="bg-opp-top">
                  <strong>
                    {opp.isBot ? '🤖 ' : ''}
                    {opp.displayName}
                  </strong>
                  <span className={`bg-role-tag ${roleMeta ? roleMeta.tone : 'hidden'}`}>
                    {roleMeta ? `${roleMeta.icon} ${roleMeta.label}` : '❓ Ẩn'}
                  </span>
                </div>

                <div className="bg-opp-char-row">
                  <span className="bg-opp-char" title={opp.characterAbility}>
                    🤠 {opp.characterName}
                  </span>
                  <button
                    type="button"
                    className="bg-inspect-btn"
                    onClick={() => setInspectedPlayerId(opp.playerId)}
                    title="Xem chi tiết kỹ năng & trang bị"
                  >
                    🔍 Trang bị{eqTotal > 0 ? ` (${eqTotal})` : ''}
                  </button>
                </div>

                <div className="bg-opp-stats">
                  <span>
                    {'❤️'.repeat(Math.max(0, opp.hp))}
                    {'🖤'.repeat(Math.max(0, opp.maxHp - opp.hp))}
                  </span>
                  <span>🃏 {opp.handCount}</span>
                  {opp.distanceFromViewer !== null && (
                    <span className="bg-dist-pill">📏 {opp.distanceFromViewer}</span>
                  )}
                </div>

                <div className="bg-eq-strip">
                  {opp.weapon ? (
                    <button
                      type="button"
                      className="bg-eq-chip weapon is-clickable"
                      onClick={() => setZoomedCard(opp.weapon)}
                      title="Chạm để phóng to súng"
                    >
                      🔫 {BANG_CARD_META[opp.weapon.type].title}
                    </button>
                  ) : (
                    <span className="bg-eq-chip muted">🔫 Colt .45 (1)</span>
                  )}
                  {opp.equipment.map((eq) => (
                    <button
                      key={eq.id}
                      type="button"
                      className="bg-eq-chip is-clickable"
                      onClick={() => setZoomedCard(eq)}
                      title={`${BANG_CARD_META[eq.type].title}: ${BANG_CARD_META[eq.type].desc} (Chạm để xem rõ)`}
                    >
                      {BANG_CARD_META[eq.type].icon} {BANG_CARD_META[eq.type].title}
                    </button>
                  ))}
                </div>
              </article>
            );
          })}
        </section>

        {errorMessage && (
          <div className="ek-toast-error" role="alert">
            {errorMessage}
          </div>
        )}

        {/* Saloon Center Table */}
        <section className="bg-saloon-table">
          <div className="bg-saloon-center">
            <div className="bg-deck-box">
              <div className="bg-deck-back">
                <span className="bg-deck-star">⭐</span>
                <span className="ek-deck-pill">{state.drawPileCount} lá</span>
              </div>
              <small className="bg-deck-sub">Bộ bài rút</small>
            </div>

            <div
              className="bg-discard-box"
              onClick={() => state.topDiscardCard && setZoomedCard(state.topDiscardCard)}
            >
              {state.topDiscardCard ? (
                <BangCardView card={state.topDiscardCard} />
              ) : (
                <div className="bg-empty-discard">Chồng bài bỏ</div>
              )}
            </div>
          </div>

          {/* Pending Response Alert inside Table */}
          {state.phase === 'PendingResponse' && state.pendingResponse && (
            <div className="bg-response-banner">
              {isMyResponseTurn ? (
                <>
                  <div>
                    <strong>
                      🚨 Bạn đang chịu đòn {responseKindLabel(state.pendingResponse.kind)}!
                    </strong>
                    <p>
                      {state.pendingResponse.kind === 'BangAttack' ||
                      state.pendingResponse.kind === 'GatlingAttack'
                        ? `Cần né ${state.pendingResponse.missedPlayedSoFar}/${state.pendingResponse.requiredMissedCount} — Chọn lá Missed! bên dưới rồi bấm Phản hồi.`
                        : 'Chọn lá BANG! bên dưới rồi bấm Phản hồi, hoặc bấm Chịu đòn.'}
                    </p>
                  </div>
                  <div className="bg-response-actions">
                    {state.pendingResponse.canUseBarrel && (
                      <button
                        type="button"
                        className="secondary-button"
                        disabled={busy}
                        onClick={() => void runAction(onRespondUseBarrel)}
                      >
                        🛢️ Rút Barrel
                      </button>
                    )}
                    <button
                      type="button"
                      className="ek-nope-cta"
                      disabled={busy}
                      onClick={() => void runAction(onRespondTakeHit)}
                    >
                      💢 Chịu đòn (-1 HP)
                    </button>
                  </div>
                </>
              ) : (
                <div className="bg-waiting-resp">
                  ⏳ Đang chờ{' '}
                  <strong>
                    {state.players.find((p) => p.playerId === state.pendingResponse?.targetPlayerId)
                      ?.displayName ?? 'đối thủ'}
                  </strong>{' '}
                  phản hồi đòn <strong>{responseKindLabel(state.pendingResponse.kind)}</strong>...
                </div>
              )}
            </div>
          )}
        </section>

        {/* Your Character, Role, HP, Equipment Strip */}
        {me && (
          <section className="bg-my-profile">
            <div className="bg-my-row">
              <div>
                <strong>{me.displayName}</strong> · 🤠 <strong>{me.characterName}</strong>
                <div className="bg-my-skill">{me.characterAbility}</div>
              </div>
              {myRoleInfo && (
                <button
                  type="button"
                  className={`bg-role-btn ${myRoleInfo.tone}`}
                  onClick={() => setHideMyRole((v) => !v)}
                  title="Bấm để ẩn/hiện vai trò bí mật"
                >
                  {hideMyRole ? '🙈 Đã ẩn vai trò' : `${myRoleInfo.icon} ${myRoleInfo.label}`}
                </button>
              )}
            </div>

            <div className="bg-my-stats-row">
              <span>
                {'❤️'.repeat(Math.max(0, me.hp))}
                {'🖤'.repeat(Math.max(0, me.maxHp - me.hp))} ({me.hp}/{me.maxHp})
              </span>
              <span className="bg-eq-chip weapon">
                🔫 {me.weapon ? BANG_CARD_META[me.weapon.type].title : 'Colt .45 (1)'}
              </span>
              {me.equipment.map((eq) => (
                <span key={eq.id} className="bg-eq-chip">
                  {BANG_CARD_META[eq.type].icon} {BANG_CARD_META[eq.type].tag}
                </span>
              ))}
            </div>
          </section>
        )}

        {/* Action & Status Bar */}
        <section className="ek-action-bar">
          <div className="ek-status-box">
            <div className="ek-status-line">
              {isMyDiscardTurn && me ? (
                <span>
                  🗑️ Bỏ bớt <strong>{me.handCount - me.hp}</strong> lá bài cho bằng HP ({me.hp})
                </span>
              ) : isMyResponseTurn ? (
                <span>🛡️ Chọn lá bài phòng thủ rồi bấm Phản hồi, hoặc bấm Chịu đòn</span>
              ) : isMyPlayTurn ? (
                <span>
                  {selectedCard
                    ? `Đang chọn: ${BANG_CARD_META[selectedCard.type].title}`
                    : `Lượt của bạn · Tầm bắn: ${state.viewerWeaponRange} · BANG! đã bắn: ${state.bangsPlayedThisTurn}${state.canPlayUnlimitedBangs ? '/∞' : '/1'}`}
                </span>
              ) : (
                <span>
                  Lượt của <strong>{currentPlayer?.displayName ?? '...'}</strong>
                </span>
              )}
            </div>
            {lastEvent && <div className="ek-last-event-sub">{lastEvent.message}</div>}
          </div>

          <div className="ek-action-buttons">
            {isMyDiscardTurn ? (
              <button
                type="button"
                className="ek-nope-cta"
                disabled={busy || !selectedCard}
                onClick={handleTriggerPlaySelected}
              >
                🗑️ Bỏ lá đã chọn
              </button>
            ) : isMyResponseTurn ? (
              <button
                type="button"
                className="ek-play-cta"
                disabled={busy || !selectedCard}
                onClick={handleTriggerPlaySelected}
              >
                🛡️ Phản hồi
              </button>
            ) : isMyPlayTurn ? (
              <>
                {selectedCard && (
                  <button
                    type="button"
                    className="ek-play-cta"
                    disabled={busy}
                    onClick={handleTriggerPlaySelected}
                  >
                    ⚡ Đánh lá này
                  </button>
                )}
                {me?.characterId === 'SidKetchum' &&
                  me.hp < me.maxHp &&
                  orderedHand.length >= 2 && (
                    <button
                      type="button"
                      className="ek-pass-btn"
                      disabled={busy}
                      onClick={() => {
                        setSidHealIds([]);
                        setSidHealOpen(true);
                      }}
                    >
                      🩹 Đổi 2 lá → +1 HP
                    </button>
                  )}
                <button
                  type="button"
                  className="ek-pass-btn"
                  disabled={busy}
                  onClick={() => void runAction(onEndTurn)}
                >
                  ⏭️ Hết lượt
                </button>
              </>
            ) : (
              <button type="button" className="ek-pass-btn" onClick={() => setShowLogModal(true)}>
                📜 Nhật ký
              </button>
            )}
          </div>
        </section>

        {/* Full-Fit Bottom Hand */}
        <section className="ek-hand-dock" aria-label="Bài của bạn">
          <div
            ref={handStripRef}
            className={`ek-hand-strip${draggingCardId ? ' is-reordering' : ''}`}
            style={{ ['--ek-card-overlap' as string]: `${handOverlapMarginPx}px` }}
          >
            {orderedHand.length === 0 ? (
              <div className="ek-empty-hand-msg">Bạn hiện không còn lá bài nào trên tay.</div>
            ) : (
              orderedHand.map((card) => (
                <BangCardView
                  key={card.id}
                  card={card}
                  inHand
                  selected={selectedCardId === card.id}
                  dragging={draggingCardId === card.id}
                  cardRef={(el) => {
                    cardRefs.current[card.id] = el;
                  }}
                  onClick={() => handleCardClick(card)}
                  onPointerDown={(e) => handleCardPointerDown(card.id, e)}
                  onContextMenu={(e) => e.preventDefault()}
                />
              ))
            )}
          </div>
          {orderedHand.length > 1 && (
            <div className="ek-hand-footer-bar">
              <span className="ek-reorder-hint">
                💡 Chạm để chọn · Chạm đúp để phóng to · Nhấn giữ để sắp xếp
              </span>
            </div>
          )}
        </section>
      </div>

      {/* Modal: Choosing 1 of 2 Random Characters at Start of Game */}
      {state.phase === 'ChoosingCharacter' && (
        <div className="ek-modal-backdrop">
          <div className="ek-modal-box ek-modal-wide" role="dialog" aria-modal="true">
            <h2>🤠 Chọn Nhân Vật của bạn</h2>
            {myRoleInfo && (
              <div className={`bg-char-role-banner ${myRoleInfo.tone}`}>
                <span>
                  Vai trò bí mật của bạn: <strong>{myRoleInfo.icon} {myRoleInfo.label}</strong>
                  {state.myRole === 'Sheriff' ? ' (+1 HP tối đa & đi đầu tiên!)' : ''}
                </span>
              </div>
            )}

            {state.myCharacterChoices && state.myCharacterChoices.length > 0 ? (
              <>
                <p className="bg-char-pick-hint">
                  Bạn được phát ngẫu nhiên <strong>2 nhân vật</strong> — hãy chọn <strong>1 nhân vật</strong> phù hợp với vai trò của bạn:
                </p>
                <div className="bg-char-pick-grid">
                  {state.myCharacterChoices.map((opt) => {
                    const effectiveHp = opt.baseHp + (state.myRole === 'Sheriff' ? 1 : 0);
                    return (
                      <button
                        key={opt.characterId}
                        type="button"
                        className="bg-char-pick-card"
                        disabled={busy}
                        onClick={() => void runAction(() => onChooseCharacter(opt.characterId))}
                      >
                        <div className="bg-char-pick-header">
                          <strong className="bg-char-pick-name">🤠 {opt.name}</strong>
                          <span className="bg-char-pick-hp">
                            {'❤️'.repeat(effectiveHp)} ({effectiveHp} HP)
                          </span>
                        </div>
                        <p className="bg-char-pick-ability">{opt.abilityText}</p>
                        <span className="bg-char-pick-cta">⚡ Chọn {opt.name}</span>
                      </button>
                    );
                  })}
                </div>
              </>
            ) : (
              <div className="bg-char-waiting-box">
                <p>
                  ✅ Bạn đã chọn nhân vật <strong>{me?.characterName}</strong>!
                </p>
                <p>
                  ⏳ Đang chờ <strong>{state.waitingForCharacterPickCount}</strong> người chơi khác chọn nhân vật...
                </p>
              </div>
            )}
          </div>
        </div>
      )}

      {/* Modal: Sid Ketchum Discard 2 Cards -> +1 HP */}
      {sidHealOpen && isMyPlayTurn && me?.characterId === 'SidKetchum' && (
        <div className="ek-modal-backdrop" onClick={() => setSidHealOpen(false)}>
          <div
            className="ek-modal-box ek-modal-wide"
            role="dialog"
            aria-modal="true"
            onClick={(e) => e.stopPropagation()}
          >
            <div className="ek-modal-header">
              <h2>🩹 Sid Ketchum: Chọn 2 lá bỏ để hồi +1 HP</h2>
              <button type="button" className="ek-pass-btn" onClick={() => setSidHealOpen(false)}>
                Hủy
              </button>
            </div>
            <p>Đã chọn {sidHealIds.length}/2 lá bài:</p>
            <div className="ek-favor-cards-grid">
              {orderedHand.map((card) => {
                const picked = sidHealIds.includes(card.id);
                return (
                  <BangCardView
                    key={card.id}
                    card={card}
                    selected={picked}
                    onClick={() => {
                      setSidHealIds((prev) => {
                        if (prev.includes(card.id)) return prev.filter((id) => id !== card.id);
                        if (prev.length >= 2) return [prev[1], card.id];
                        return [...prev, card.id];
                      });
                    }}
                  />
                );
              })}
            </div>
            <button
              type="button"
              className="ek-play-cta"
              disabled={busy || sidHealIds.length !== 2}
              onClick={() => {
                if (sidHealIds.length !== 2) return;
                const [c1, c2] = sidHealIds;
                setSidHealOpen(false);
                setSidHealIds([]);
                void runAction(() => onSidKetchumHeal(c1, c2));
              }}
            >
              ✅ Xác nhận bỏ 2 lá (+1 HP)
            </button>
          </div>
        </div>
      )}

      {/* Modal: Choose Target for BANG! / Duel / Jail / Panic! / Cat Balou */}
      {targetingCard && (
        <div className="ek-modal-backdrop" onClick={() => setTargetingCard(null)}>
          <div
            className="ek-modal-box ek-modal-wide"
            role="dialog"
            aria-modal="true"
            onClick={(e) => e.stopPropagation()}
          >
            <div className="ek-modal-header">
              <h2>🎯 Chọn mục tiêu cho {BANG_CARD_META[targetingCard.type].title}</h2>
              <button
                type="button"
                className="ek-pass-btn"
                onClick={() => setTargetingCard(null)}
              >
                Hủy
              </button>
            </div>
            {eligibleTargetsForCard(targetingCard).length === 0 ? (
              <p>Không có đối thủ nào trong tầm hợp lệ cho lá bài này.</p>
            ) : (
              <div className="bg-target-list">
                {eligibleTargetsForCard(targetingCard).map((opp) => {
                  const canEq = Boolean(BANG_CARD_META[targetingCard.type].canTargetEquipment);
                  return (
                    <div key={opp.playerId} className="bg-target-row">
                      <div className="bg-target-info">
                        <strong>{opp.displayName}</strong> (🤠 {opp.characterName} · ❤️{opp.hp} · 📏
                        {opp.distanceFromViewer})
                      </div>
                      <div className="bg-target-btns">
                        <button
                          type="button"
                          className="ek-play-cta"
                          disabled={busy || (canEq && opp.handCount === 0)}
                          onClick={() =>
                            void runAction(async () => {
                              const cid = targetingCard.id;
                              setTargetingCard(null);
                              await onPlayCard(cid, opp.playerId, null);
                            })
                          }
                        >
                          {canEq ? `Bài trên tay (${opp.handCount})` : 'Chọn mục tiêu'}
                        </button>
                        {canEq && opp.weapon && (
                          <button
                            type="button"
                            className="ek-pass-btn"
                            disabled={busy}
                            onClick={() =>
                              void runAction(async () => {
                                const cid = targetingCard.id;
                                const eqId = opp.weapon!.id;
                                setTargetingCard(null);
                                await onPlayCard(cid, opp.playerId, eqId);
                              })
                            }
                          >
                            🔫 {BANG_CARD_META[opp.weapon.type].title}
                          </button>
                        )}
                        {canEq &&
                          opp.equipment.map((eq) => (
                            <button
                              key={eq.id}
                              type="button"
                              className="ek-pass-btn"
                              disabled={busy}
                              onClick={() =>
                                void runAction(async () => {
                                  const cid = targetingCard.id;
                                  setTargetingCard(null);
                                  await onPlayCard(cid, opp.playerId, eq.id);
                                })
                              }
                            >
                              {BANG_CARD_META[eq.type].icon} {BANG_CARD_META[eq.type].title}
                            </button>
                          ))}
                      </div>
                    </div>
                  );
                })}
              </div>
            )}
          </div>
        </div>
      )}

      {/* Modal: General Store */}
      {state.phase === 'PendingGeneralStore' && state.generalStore && (
        <div className="ek-modal-backdrop">
          <div className="ek-modal-box ek-modal-wide" role="dialog" aria-modal="true">
            <h2>🏪 Cửa hàng General Store</h2>
            <p>
              {isMyStoreTurn
                ? 'Tới lượt bạn! Hãy chọn 1 lá bài dưới đây để lấy về tay:'
                : `Đang chờ ${
                    state.players.find(
                      (p) => p.playerId === state.generalStore?.currentPickerPlayerId
                    )?.displayName ?? '...'
                  } chọn bài...`}
            </p>
            <div className="ek-favor-cards-grid">
              {state.generalStore.offeredCards.map((card) => (
                <BangCardView
                  key={card.id}
                  card={card}
                  disabled={!isMyStoreTurn || busy}
                  onClick={() =>
                    isMyStoreTurn && void runAction(() => onPickGeneralStoreCard(card.id))
                  }
                />
              ))}
            </div>
          </div>
        </div>
      )}

      {/* Modal: Inspect Opponent Equipment & Character */}
      {inspectedPlayerId &&
        (() => {
          const target = state.players.find((p) => p.playerId === inspectedPlayerId);
          if (!target) return null;
          const roleMeta = target.revealedRole ? BANG_ROLE_META[target.revealedRole] : null;
          return (
            <div className="ek-modal-backdrop" onClick={() => setInspectedPlayerId(null)}>
              <div
                className="ek-modal-box ek-modal-wide"
                role="dialog"
                aria-modal="true"
                onClick={(e) => e.stopPropagation()}
              >
                <div className="ek-modal-header">
                  <h2>
                    🔍 {target.isBot ? '🤖 ' : ''}
                    {target.displayName}
                  </h2>
                  <button
                    type="button"
                    className="ek-pass-btn"
                    onClick={() => setInspectedPlayerId(null)}
                  >
                    Đóng
                  </button>
                </div>

                <div className="bg-inspect-summary">
                  <div>
                    <strong>🤠 Nhân vật:</strong> {target.characterName} —{' '}
                    <span>{target.characterAbility}</span>
                  </div>
                  <div className="bg-inspect-meta-row">
                    <span>
                      <strong>Vai trò:</strong>{' '}
                      {roleMeta ? `${roleMeta.icon} ${roleMeta.label}` : '❓ Chưa tiết lộ'}
                    </span>
                    <span>
                      <strong>HP:</strong> {target.hp}/{target.maxHp}
                    </span>
                    <span>
                      <strong>Bài trên tay:</strong> {target.handCount} lá
                    </span>
                    {target.distanceFromViewer !== null && (
                      <span>
                        <strong>Khoảng cách từ bạn:</strong> {target.distanceFromViewer}
                      </span>
                    )}
                  </div>
                </div>

                <div>
                  <strong className="bg-inspect-section-title">
                    Trang bị trước mặt (chạm lá bài để phóng to):
                  </strong>
                  {!target.weapon && target.equipment.length === 0 ? (
                    <p className="bg-no-eq-text">
                      Hiện chưa có trang bị nào (đang dùng súng mặc định Colt .45 — tầm 1).
                    </p>
                  ) : (
                    <div className="ek-favor-cards-grid">
                      {target.weapon && (
                        <BangCardView
                          card={target.weapon}
                          onClick={() => setZoomedCard(target.weapon)}
                        />
                      )}
                      {target.equipment.map((eq) => (
                        <BangCardView
                          key={eq.id}
                          card={eq}
                          onClick={() => setZoomedCard(eq)}
                        />
                      ))}
                    </div>
                  )}
                </div>
              </div>
            </div>
          );
        })()}

      {/* Modal: Zoomed Card */}
      {zoomedCard && (
        <div className="ek-modal-backdrop" onClick={() => setZoomedCard(null)}>
          <div
            className="ek-zoom-modal"
            role="dialog"
            aria-modal="true"
            onClick={(e) => e.stopPropagation()}
          >
            <div className="bg-zoom-stage">
              <BangCardView card={zoomedCard} />
            </div>
            <div className="ek-zoom-caption">
              <strong>{BANG_CARD_META[zoomedCard.type].title}</strong>
              <span>{BANG_CARD_META[zoomedCard.type].desc}</span>
            </div>
            <button type="button" className="ek-pass-btn" onClick={() => setZoomedCard(null)}>
              Đóng
            </button>
          </div>
        </div>
      )}

      {/* Modal: Rules */}
      {showRulesModal && (
        <RulesModal initialGame="bang" onClose={() => setShowRulesModal(false)} />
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
              <h2>📜 Nhật ký BANG! (v{state.stateVersion})</h2>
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
          <div className="ek-modal-box ek-modal-wide" role="dialog" aria-modal="true">
            <h2>🏆 Kết thúc ván BANG!</h2>
            <p className="ek-winner-line">Phe chiến thắng: {state.winningTeam}</p>
            <ul className="ek-log-list">
              {state.players.map((p) => {
                const roleInfo = p.revealedRole ? BANG_ROLE_META[p.revealedRole] : null;
                return (
                  <li key={p.playerId} className="ek-log-item">
                    <strong>{p.displayName}</strong> ({p.characterName}) —{' '}
                    {roleInfo ? `${roleInfo.icon} ${roleInfo.label}` : p.revealedRole}{' '}
                    {p.isAlive ? '· ✅ Sống sót' : '· 💀 Đã bị loại'}
                  </li>
                );
              })}
            </ul>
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

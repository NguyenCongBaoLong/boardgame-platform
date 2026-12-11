import { useEffect, useMemo, useRef, useState, type PointerEvent as ReactPointerEvent } from 'react';
import { CARD_META, type Card, type CardType, type PlayerViewState } from '../types/game';
import { CardView } from './CardView';
import { RulesModal } from './RulesModal';

interface GameTableProps {
  state: PlayerViewState;
  signalRConnected: boolean;
  errorMessage: string | null;
  onPlayCards: (cardIds: string[]) => Promise<void>;
  onDrawCard: () => Promise<void>;
  onPlayNope: (nopeCardId: string) => Promise<void>;
  onPassNope: () => Promise<void>;
  onSelectTarget: (targetPlayerId: string) => Promise<void>;
  onGiveFavorCard: (cardId: string) => Promise<void>;
  onResolveThreeOfAKind: (targetPlayerId: string, requestedCardType: CardType) => Promise<void>;
  onPickDiscardCard: (cardId: string) => Promise<void>;
  onReinsertBomb: (insertIndex: number) => Promise<void>;
  onRestartGame: () => Promise<void>;
  onLeaveRoom: () => Promise<void>;
}

const AVATAR_COLORS = ['#ec4899', '#a855f7', '#06b6d4', '#f97316', '#22c55e'];

const PENDING_KIND_LABELS: Record<string, string> = {
  Skip: 'Skip',
  Attack: 'Attack',
  Shuffle: 'Shuffle',
  SeeTheFuture: 'See The Future',
  Favor: 'Favor',
  Reverse: 'Reverse (Đảo chiều)',
  DrawFromTheBottom: 'Draw From The Bottom',
  SuperSkip: 'Super Skip',
  SwapTopAndBottom: 'Swap Top & Bottom',
  SeeTheFuture5x: 'See The Future (5x)',
  TwoOfAKindSteal: 'Combo 2 lá',
  ThreeOfAKindDemand: 'Combo 3 lá',
  FiveDifferentPickDiscard: 'Combo 5 lá khác loại',
};

const REQUESTABLE_CARD_TYPES: CardType[] = [
  'Defuse',
  'Nope',
  'Attack',
  'Skip',
  'SeeTheFuture',
  'Shuffle',
  'Favor',
  'TacoCat',
  'BeardCat',
  'HairyPotatoCat',
  'Cattermelon',
  'RainbowRalphingCat',
  'Reverse',
  'DrawFromTheBottom',
  'FeralCat',
  'StreakingKitten',
  'SuperSkip',
  'SwapTopAndBottom',
  'SeeTheFuture5x',
];

function NopeTimerBar({ deadlineUtc }: { deadlineUtc: string | null }) {
  const [ratio, setRatio] = useState<number>(() => {
    if (!deadlineUtc) return 0;
    return Math.max(0, Math.min(1, (new Date(deadlineUtc).getTime() - Date.now()) / 5000));
  });

  useEffect(() => {
    if (!deadlineUtc) {
      setRatio(0);
      return;
    }
    const deadlineMs = new Date(deadlineUtc).getTime();
    const update = () => {
      setRatio(Math.max(0, Math.min(1, (deadlineMs - Date.now()) / 5000)));
    };
    update();
    const timer = window.setInterval(update, 60);
    return () => window.clearInterval(timer);
  }, [deadlineUtc]);

  return (
    <div className="ek-timer-track">
      <div className="ek-timer-fill" style={{ width: `${Math.round(ratio * 100)}%` }} />
    </div>
  );
}

export function GameTable({
  state,
  signalRConnected,
  errorMessage,
  onPlayCards,
  onDrawCard,
  onPlayNope,
  onPassNope,
  onSelectTarget,
  onGiveFavorCard,
  onResolveThreeOfAKind,
  onPickDiscardCard,
  onReinsertBomb,
  onRestartGame,
  onLeaveRoom,
}: GameTableProps) {
  const [selectedCardIds, setSelectedCardIds] = useState<string[]>([]);
  const [previewCardId, setPreviewCardId] = useState<string | null>(null);
  const [zoomedCard, setZoomedCard] = useState<Card | null>(null);
  const [threeOfAKindTargetId, setThreeOfAKindTargetId] = useState<string>('');
  const [threeOfAKindCardType, setThreeOfAKindCardType] = useState<CardType>('Defuse');
  const [handOrderIds, setHandOrderIds] = useState<string[]>([]);
  const [handContainerWidth, setHandContainerWidth] = useState<number>(0);
  const [draggingCardId, setDraggingCardId] = useState<string | null>(null);
  const [defuseIndex, setDefuseIndex] = useState<number>(0);
  const [showLogModal, setShowLogModal] = useState(false);
  const [showRulesModal, setShowRulesModal] = useState(false);
  const [busy, setBusy] = useState(false);

  const handStripRef = useRef<HTMLDivElement | null>(null);
  const cardRefs = useRef<Record<string, HTMLButtonElement | null>>({});
  const longPressTimerRef = useRef<number | null>(null);
  const dragSessionRef = useRef<{
    cardId: string;
    pointerId: number;
    startX: number;
    startY: number;
    lastX: number;
    mode: 'pending' | 'dragging' | 'scrolling';
  } | null>(null);
  const suppressClickRef = useRef(false);
  const lastTapRef = useRef<{ cardId: string; timeMs: number } | null>(null);

  useEffect(() => {
    setSelectedCardIds([]);
    setPreviewCardId(null);
  }, [state.stateVersion, state.phase]);

  // Measure hand container width so ALL cards dynamically fit in 1 row without horizontal scrolling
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

  // Keep user's custom card order in sync whenever cards are drawn/played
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
    return () => {
      if (longPressTimerRef.current !== null) {
        window.clearTimeout(longPressTimerRef.current);
      }
    };
  }, []);

  useEffect(() => {
    setDefuseIndex((prev) => Math.min(prev, state.drawPileCount));
  }, [state.drawPileCount]);

  const me = state.players.find((p) => p.playerId === state.viewerPlayerId);
  const opponents = state.players.filter((p) => p.playerId !== state.viewerPlayerId);
  const currentPlayer = state.players.find((p) => p.playerId === state.currentTurnPlayerId);
  const winner = state.players.find((p) => p.playerId === state.winnerPlayerId);

  const aliveCount = state.players.filter((p) => p.isAlive).length;
  const activeBombs = Math.max(0, aliveCount - 1);

  const isMyTurn =
    state.phase === 'TurnActionWindow' &&
    state.currentTurnPlayerId === state.viewerPlayerId &&
    Boolean(me?.isAlive);

  const canReactNope =
    state.phase === 'ReactionWindowNope' &&
    Boolean(state.pendingAction?.canViewerReactNope) &&
    Boolean(me?.isAlive);

  const orderedHand = useMemo(() => {
    const byId = new Map(state.myHand.map((c) => [c.id, c]));
    const result: Card[] = [];
    for (const id of handOrderIds) {
      const card = byId.get(id);
      if (card) {
        result.push(card);
        byId.delete(id);
      }
    }
    for (const remaining of byId.values()) {
      result.push(remaining);
    }
    return result;
  }, [state.myHand, handOrderIds]);

  // Dynamically compute negative margin-left so ALL cards fit in one screen width (like Tiến Lên)
  const handOverlapMarginPx = useMemo(() => {
    const count = orderedHand.length;
    if (count <= 1 || handContainerWidth <= 0) return 0;

    const cardWidth = handContainerWidth < 430 ? 96 : 114;
    const usableWidth = Math.max(200, handContainerWidth - 16);
    const totalUnoverlapped = count * cardWidth + (count - 1) * 4;
    if (totalUnoverlapped <= usableWidth) {
      return 4;
    }

    const step = (usableWidth - cardWidth) / (count - 1);
    const computed = Math.floor(step - cardWidth);
    // Keep at least ~20px exposed on the left of each card so the corner icon & tag stay readable
    return Math.max(-(cardWidth - 20), computed);
  }, [orderedHand.length, handContainerWidth]);

  const myNopeCards = useMemo(
    () => state.myHand.filter((c) => c.type === 'Nope'),
    [state.myHand]
  );

  const selectedCards = useMemo(
    () => state.myHand.filter((c) => selectedCardIds.includes(c.id)),
    [state.myHand, selectedCardIds]
  );

  const selectionValidation = useMemo(() => {
    if (selectedCards.length === 0) {
      return {
        valid: false,
        hint: `Lượt của bạn (${state.remainingDrawsForCurrentTurn} lượt rút) — chọn bài hoặc chạm bộ bài để rút`,
      };
    }
    if (selectedCards.length === 1) {
      const meta = CARD_META[selectedCards[0].type];
      if (meta.isSinglePlayable) {
        return { valid: true, hint: `Sẵn sàng đánh ${meta.title} (hoặc chọn thêm để ghép Combo)` };
      }
      return {
        valid: false,
        hint: `Đã chọn ${meta.title} — chọn thêm lá giống nhau (Combo 2/3) hoặc 4 lá khác loại (Combo 5)`,
      };
    }

    const distinctTypes = new Set(selectedCards.map((c) => c.type)).size;
    const isMatchingCombo = (() => {
      if (distinctTypes === 1) return true;
      const nonFeral = selectedCards.filter((c) => c.type !== 'FeralCat');
      if (nonFeral.length === selectedCards.length) return false;
      const nonFeralTypes = new Set(nonFeral.map((c) => c.type));
      return nonFeralTypes.size <= 1 && nonFeral.every((c) => CARD_META[c.type].isCatCard);
    })();

    if (selectedCards.length === 2) {
      if (isMatchingCombo) {
        return {
          valid: true,
          hint: `Combo 2 lá ${CARD_META[selectedCards[0].type].title} — cướp ngẫu nhiên 1 lá!`,
        };
      }
      return {
        valid: false,
        hint: 'Đã chọn 2 lá khác loại — chọn thêm 3 lá khác loại nữa để đánh Combo 5 lá',
      };
    }
    if (selectedCards.length === 3) {
      if (isMatchingCombo) {
        return {
          valid: true,
          hint: `Combo 3 lá ${CARD_META[selectedCards[0].type].title} — chọn đối thủ & gọi tên lá bài muốn cướp!`,
        };
      }
      if (distinctTypes === 3) {
        return {
          valid: false,
          hint: 'Đã chọn 3 lá khác loại — chọn thêm 2 lá khác loại nữa để đánh Combo 5 lá',
        };
      }
      return { valid: false, hint: 'Combo 3 lá phải cùng 1 loại, hoặc chọn 5 lá khác loại nhau' };
    }
    if (selectedCards.length === 4) {
      if (distinctTypes === 4) {
        return {
          valid: false,
          hint: 'Đã chọn 4 lá khác loại — chọn thêm 1 lá khác loại nữa để đánh Combo 5 lá!',
        };
      }
      return { valid: false, hint: 'Combo 5 lá phải gồm 5 lá khác loại hoàn toàn' };
    }
    if (selectedCards.length === 5) {
      if (distinctTypes === 5) {
        return {
          valid: true,
          hint: 'Combo 5 lá khác loại — chọn lấy 1 lá bất kỳ từ chồng bài bỏ!',
        };
      }
      return { valid: false, hint: 'Combo 5 lá bị trùng loại — cần 5 lá khác loại hoàn toàn' };
    }
    return { valid: false, hint: 'Chỉ chọn tối đa 5 lá bài' };
  }, [selectedCards, state.remainingDrawsForCurrentTurn]);

  const handleToggleCard = (card: Card) => {
    if (suppressClickRef.current) {
      suppressClickRef.current = false;
      return;
    }

    if (busy) return;

    // Detect double-tap / double-click (< 300ms on same card) for both mobile & desktop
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

    // Allow clicking a Nope card directly during ReactionWindowNope only when eligible to react
    if (canReactNope && card.type === 'Nope') {
      void runAction(() => onPlayNope(card.id));
      return;
    }

    if (!isMyTurn) {
      setPreviewCardId((prev) => (prev === card.id ? null : card.id));
      return;
    }

    setPreviewCardId(null);
    setSelectedCardIds((prev) => {
      if (prev.includes(card.id)) {
        return prev.filter((id) => id !== card.id);
      }
      if (prev.length >= 5) {
        return [...prev.slice(1), card.id];
      }
      return [...prev, card.id];
    });
  };

  const clearLongPressTimer = () => {
    if (longPressTimerRef.current !== null) {
      window.clearTimeout(longPressTimerRef.current);
      longPressTimerRef.current = null;
    }
  };

  // Global window pointer listeners so mobile touch dragging never drops when DOM nodes reorder
  useEffect(() => {
    const handleWindowPointerMove = (e: PointerEvent) => {
      const session = dragSessionRef.current;
      if (!session || session.pointerId !== e.pointerId) return;

      if (session.mode === 'pending') {
        const dx = Math.abs(e.clientX - session.startX);
        const dy = Math.abs(e.clientY - session.startY);
        if (dx > 10 || dy > 10) {
          // Swiping immediately before long-press -> scroll the hand strip smoothly
          clearLongPressTimer();
          session.mode = 'scrolling';
          suppressClickRef.current = true;
        } else {
          return;
        }
      }

      if (session.mode === 'scrolling') {
        const deltaX = e.clientX - session.lastX;
        session.lastX = e.clientX;
        if (handStripRef.current) {
          handStripRef.current.scrollLeft -= deltaX;
        }
        return;
      }

      // session.mode === 'dragging': reorder card based on pointer X
      if (handStripRef.current) {
        const stripRect = handStripRef.current.getBoundingClientRect();
        if (e.clientX < stripRect.left + 36) {
          handStripRef.current.scrollLeft -= 8;
        } else if (e.clientX > stripRect.right - 36) {
          handStripRef.current.scrollLeft += 8;
        }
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

    const handleWindowPointerEnd = (e: PointerEvent) => {
      const session = dragSessionRef.current;
      if (!session || session.pointerId !== e.pointerId) return;

      clearLongPressTimer();
      const wasInteractiveGesture = session.mode !== 'pending';
      dragSessionRef.current = null;
      setDraggingCardId(null);

      if (wasInteractiveGesture) {
        window.setTimeout(() => {
          suppressClickRef.current = false;
        }, 50);
      }
    };

    window.addEventListener('pointermove', handleWindowPointerMove, { passive: true });
    window.addEventListener('pointerup', handleWindowPointerEnd);
    window.addEventListener('pointercancel', handleWindowPointerEnd);
    return () => {
      window.removeEventListener('pointermove', handleWindowPointerMove);
      window.removeEventListener('pointerup', handleWindowPointerEnd);
      window.removeEventListener('pointercancel', handleWindowPointerEnd);
    };
  }, []);

  const handleCardPointerDown = (cardId: string, e: ReactPointerEvent<HTMLButtonElement>) => {
    if (e.button !== 0 && e.pointerType === 'mouse') return;

    clearLongPressTimer();
    dragSessionRef.current = {
      cardId,
      pointerId: e.pointerId,
      startX: e.clientX,
      startY: e.clientY,
      lastX: e.clientX,
      mode: 'pending',
    };

    longPressTimerRef.current = window.setTimeout(() => {
      const session = dragSessionRef.current;
      if (!session || session.cardId !== cardId || session.mode !== 'pending') return;
      session.mode = 'dragging';
      suppressClickRef.current = true;
      setDraggingCardId(cardId);
      if (typeof navigator !== 'undefined' && 'vibrate' in navigator) {
        navigator.vibrate(15);
      }
    }, 180);
  };

  const runAction = async (fn: () => Promise<void>) => {
    if (busy) return;
    setBusy(true);
    try {
      await fn();
    } finally {
      setBusy(false);
    }
  };

  const isChoosingTarget =
    state.phase === 'PendingChoiceTarget' &&
    Boolean(state.pendingAction?.isWaitingForTargetSelection) &&
    state.pendingAction?.actorPlayerId === state.viewerPlayerId;

  const isGivingFavorCard =
    state.phase === 'PendingChoiceTarget' &&
    Boolean(state.pendingAction?.isWaitingForFavorCard) &&
    state.pendingAction?.targetPlayerId === state.viewerPlayerId;

  const isChoosingThreeOfAKind =
    state.phase === 'PendingChoiceTarget' &&
    Boolean(state.pendingAction?.isWaitingForThreeOfAKindChoice) &&
    state.pendingAction?.actorPlayerId === state.viewerPlayerId;

  const isPickingDiscard =
    state.phase === 'PendingChoiceTarget' &&
    Boolean(state.pendingAction?.isWaitingForDiscardPick) &&
    state.pendingAction?.actorPlayerId === state.viewerPlayerId;

  const aliveOpponents = opponents.filter((o) => o.isAlive);
  const effectiveThreeTargetId =
    aliveOpponents.some((o) => o.playerId === threeOfAKindTargetId)
      ? threeOfAKindTargetId
      : (aliveOpponents[0]?.playerId ?? '');

  const isDefusing =
    state.phase === 'PendingChoiceDefuse' && state.defusingPlayerId === state.viewerPlayerId;

  const pendingActorName =
    state.players.find((p) => p.playerId === state.pendingAction?.actorPlayerId)?.displayName ??
    'Người chơi';

  const latestEvents = [...state.eventLog].reverse();
  const lastEvent = latestEvents[0];

  const mascotEmoji =
    state.phase === 'PendingChoiceDefuse'
      ? '🙀'
      : state.phase === 'ReactionWindowNope'
        ? '😼'
        : '🐱';

  return (
    <div className="ek-board-shell">
      <div className="ek-board-frame">
        {/* Top Utility Bar */}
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
            <span className="ek-room-chip">Phòng {state.roomCode}</span>
            <span
              className={`ek-circle-btn ek-status-circle ${signalRConnected ? 'is-online' : 'is-offline'}`}
              title={signalRConnected ? 'SignalR đã kết nối' : 'Đang kết nối lại...'}
            >
              {signalRConnected ? '⚡' : '📡'}
            </span>
            <button
              type="button"
              className="ek-circle-btn"
              title="Xem luật chơi Mèo Nổ"
              onClick={() => setShowRulesModal(true)}
            >
              📖
            </button>
            <button
              type="button"
              className="ek-circle-btn"
              title="Xem nhật ký ván đấu"
              onClick={() => setShowLogModal(true)}
            >
              📜
            </button>
          </div>
        </header>

        {/* Opponents Cat-Avatar Strip */}
        <section className="ek-opponents-row" aria-label="Đối thủ">
          {opponents.map((opp, idx) => {
            const avatarColor = AVATAR_COLORS[idx % AVATAR_COLORS.length];
            const initial = (opp.displayName.trim()[0] ?? '?').toUpperCase();
            return (
              <article
                key={opp.playerId}
                className={`ek-opp-card${opp.isCurrentTurn ? ' is-active-turn' : ''}${!opp.isAlive ? ' is-eliminated' : ''}`}
              >
                <div className="ek-cat-avatar" style={{ backgroundColor: avatarColor }}>
                  <span className="ek-cat-ear left" style={{ backgroundColor: avatarColor }} />
                  <span className="ek-cat-ear right" style={{ backgroundColor: avatarColor }} />
                  <span className="ek-cat-initial">{opp.isAlive ? initial : '💥'}</span>
                  <span className="ek-hand-count-bubble">{opp.handCount}</span>
                </div>
                <div className="ek-opp-name">
                  <span>{opp.displayName}</span>
                  {opp.isCurrentTurn && opp.isAlive && (
                    <span className="ek-opp-turns">×{state.remainingDrawsForCurrentTurn}</span>
                  )}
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

        {/* Cardboard Center Table */}
        <section className="ek-cardboard-table">
          <div className="ek-tape-label">HÀNG DỄ NỔ · NHẸ TAY 🐾</div>

          <div className="ek-table-center">
            {/* Draw Pile */}
            <button
              type="button"
              className={`ek-draw-pile${isMyTurn ? ' can-draw' : ''}`}
              disabled={!isMyTurn || busy || state.drawPileCount === 0}
              onClick={() => void runAction(onDrawCard)}
              title={isMyTurn ? 'Chạm để rút bài' : 'Chưa tới lượt rút bài'}
            >
              <div className="ek-draw-stack-bg" />
              <div className="ek-draw-card-back">
                <div className="ek-paw-emblem" aria-hidden="true">
                  {state.isTopCardFaceUpImplodingKitten ? '☢️' : '🐾'}
                </div>
                <span className="ek-deck-pill">
                  {state.isTopCardFaceUpImplodingKitten
                    ? `☢️ NỔ NGỬA! (${state.drawPileCount})`
                    : `${state.drawPileCount} lá`}
                </span>
              </div>
              {isMyTurn && <span className="ek-draw-cta">RÚT BÀI</span>}
            </button>

            {/* Center Cat Mascot */}
            <div className="ek-mascot" aria-hidden="true">
              <span>{mascotEmoji}</span>
            </div>

            {/* Discard Pile (click to zoom top card) */}
            <div
              className="ek-discard-pile"
              onClick={() => {
                if (state.topDiscardCard) {
                  setZoomedCard(state.topDiscardCard);
                }
              }}
              title={state.topDiscardCard ? 'Chạm để phóng to lá bài bỏ' : undefined}
            >
              {state.topDiscardCard ? (
                <CardView card={state.topDiscardCard} />
              ) : (
                <div className="ek-empty-discard-slot">
                  <span>🐾</span>
                  <small>Bài đã đánh</small>
                </div>
              )}
            </div>
          </div>

          {/* See The Future Overlay Strip inside Table */}
          {state.peekCards && state.peekCards.length > 0 && (
            <div className="ek-peek-drawer">
              <div className="ek-peek-title">🔮 Soi Bài — 3 lá trên cùng (chỉ bạn thấy)</div>
              <div className="ek-peek-row">
                {state.peekCards.map((card, idx) => (
                  <div key={card.id} className="ek-peek-item">
                    <span className="ek-peek-num">#{idx + 1}</span>
                    <CardView card={card} compact />
                  </div>
                ))}
              </div>
            </div>
          )}
        </section>

        {/* Bombs Remaining Pill */}
        <div className="ek-bomb-pill">
          💣 <strong>{activeBombs} Mèo Nổ</strong> đang nấp
          {!me?.isAlive && <span className="ek-dead-chip"> · 💥 Bạn đã bị nổ</span>}
        </div>

        {/* Status / Reaction + Primary Action Bar */}
        <section className="ek-action-bar" aria-live="polite">
          <div className="ek-status-box">
            {state.phase === 'ReactionWindowNope' && state.pendingAction ? (
              <>
                <div className="ek-status-line">
                  <strong>{pendingActorName}</strong> đánh{' '}
                  <span className="ek-highlight-action">
                    {PENDING_KIND_LABELS[state.pendingAction.kind] ?? state.pendingAction.kind}
                  </span>
                  {state.pendingAction.nopeCount > 0 && (
                    <span className="ek-nope-count-tag">
                      {' '}
                      · {state.pendingAction.nopeCount} Nope (
                      {state.pendingAction.nopeCount % 2 === 1 ? 'HỦY' : 'YUP'})
                    </span>
                  )}
                </div>
                <NopeTimerBar deadlineUtc={state.pendingAction.reactionDeadlineUtc} />
              </>
            ) : (
              <>
                <div className="ek-status-line">
                  {isMyTurn ? (
                    <span>{selectionValidation.hint}</span>
                  ) : currentPlayer ? (
                    <span>
                      Lượt của <strong>{currentPlayer.displayName}</strong> (
                      {state.remainingDrawsForCurrentTurn} lượt rút)
                    </span>
                  ) : (
                    <span>{lastEvent?.message ?? 'Đang chờ...'}</span>
                  )}
                </div>
                {lastEvent && (
                  <div className="ek-last-event-sub">{lastEvent.message}</div>
                )}
              </>
            )}
          </div>

          <div className="ek-action-buttons">
            {state.phase === 'ReactionWindowNope' && state.pendingAction ? (
              canReactNope ? (
                <>
                  <button
                    type="button"
                    className="ek-nope-cta"
                    disabled={busy || myNopeCards.length === 0}
                    onClick={() => void runAction(() => onPlayNope(myNopeCards[0].id))}
                  >
                    🙅 HUỶ KÈO!{myNopeCards.length > 0 ? ` (${myNopeCards.length})` : ''}
                  </button>
                  <button
                    type="button"
                    className="ek-pass-btn"
                    disabled={busy || state.pendingAction.hasViewerPassedNope}
                    onClick={() => void runAction(onPassNope)}
                  >
                    {state.pendingAction.hasViewerPassedNope ? 'Đã bỏ qua' : 'Bỏ qua'}
                  </button>
                </>
              ) : (
                <span className="ek-waiting-pill">⏳ Chờ đối thủ...</span>
              )
            ) : isMyTurn && selectionValidation.valid ? (
              <>
                <button
                  type="button"
                  className="ek-play-cta"
                  disabled={busy}
                  onClick={() => void runAction(() => onPlayCards(selectedCardIds))}
                >
                  ⚡ ĐÁNH BÀI!
                </button>
                {selectedCardIds.length > 1 && (
                  <button
                    type="button"
                    className="ek-pass-btn"
                    title="Bỏ chọn tất cả"
                    onClick={() => setSelectedCardIds([])}
                  >
                    ✕
                  </button>
                )}
              </>
            ) : isMyTurn ? (
              <>
                {selectedCardIds.length > 0 && (
                  <button
                    type="button"
                    className="ek-pass-btn"
                    title="Bỏ chọn"
                    onClick={() => setSelectedCardIds([])}
                  >
                    Bỏ chọn
                  </button>
                )}
                <button
                  type="button"
                  className="ek-play-cta ek-draw-bar-btn"
                  disabled={busy || state.drawPileCount === 0}
                  onClick={() => void runAction(onDrawCard)}
                >
                  🐾 RÚT BÀI
                </button>
              </>
            ) : (
              <button
                type="button"
                className="ek-pass-btn"
                onClick={() => setShowLogModal(true)}
              >
                📜 Nhật ký
              </button>
            )}
          </div>
        </section>

        {/* Bottom Full-Fit Overlapping Player Hand (no horizontal scrolling needed!) */}
        <section className="ek-hand-dock" aria-label="Bài của bạn">
          <div
            ref={handStripRef}
            className={`ek-hand-strip${draggingCardId ? ' is-reordering' : ''}`}
            style={{ ['--ek-card-overlap' as string]: `${handOverlapMarginPx}px` }}
          >
            {orderedHand.length === 0 ? (
              <div className="ek-empty-hand-msg">Bạn không còn lá bài nào trên tay.</div>
            ) : (
              orderedHand.map((card) => {
                const isElevated =
                  selectedCardIds.includes(card.id) || previewCardId === card.id;
                return (
                  <CardView
                    key={card.id}
                    card={card}
                    inHand
                    selected={isElevated}
                    dragging={draggingCardId === card.id}
                    cardRef={(el) => {
                      cardRefs.current[card.id] = el;
                    }}
                    onClick={() => handleToggleCard(card)}
                    onPointerDown={(e) => handleCardPointerDown(card.id, e)}
                    onContextMenu={(e) => e.preventDefault()}
                  />
                );
              })
            )}
          </div>

          {orderedHand.length > 1 && (
            <div className="ek-hand-footer-bar">
              <span className="ek-reorder-hint">
                {draggingCardId
                  ? '↔️ Đang kéo — di chuyển trái/phải để đổi vị trí'
                  : '💡 Chạm để chọn · Chạm đúp để phóng to · Nhấn giữ để sắp xếp'}
              </span>
            </div>
          )}
        </section>
      </div>

      {/* Modal: Zoomed Card Preview */}
      {zoomedCard && (
        <div className="ek-modal-backdrop" onClick={() => setZoomedCard(null)}>
          <div
            className="ek-zoom-modal"
            role="dialog"
            aria-modal="true"
            onClick={(e) => e.stopPropagation()}
          >
            <div className="ek-zoom-card-stage">
              <CardView card={zoomedCard} />
            </div>
            <div className="ek-zoom-caption">
              <strong>
                {CARD_META[zoomedCard.type].title} ({CARD_META[zoomedCard.type].subtitle})
              </strong>
              <span>{CARD_META[zoomedCard.type].shortDesc}</span>
            </div>
            <button
              type="button"
              className="ek-pass-btn"
              onClick={() => setZoomedCard(null)}
            >
              Đóng
            </button>
          </div>
        </div>
      )}

      {/* Modal: Rules */}
      {showRulesModal && (
        <RulesModal initialGame="exploding-kittens" onClose={() => setShowRulesModal(false)} />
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
              <h2>📜 Nhật ký ván đấu (v{state.stateVersion})</h2>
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

      {/* Modal: Choose Target */}
      {isChoosingTarget && (
        <div className="ek-modal-backdrop">
          <div className="ek-modal-box" role="dialog" aria-modal="true">
            <h2>🎯 Chọn người chơi mục tiêu</h2>
            <p>
              {state.pendingAction?.kind === 'Favor'
                ? 'Chọn đối thủ phải đưa cho bạn 1 lá bài (Xin Vía):'
                : 'Chọn đối thủ để cướp ngẫu nhiên 1 lá bài:'}
            </p>
            <div className="ek-modal-choices">
              {opponents
                .filter((o) => o.isAlive)
                .map((opp) => (
                  <button
                    key={opp.playerId}
                    type="button"
                    className="ek-play-cta"
                    disabled={busy}
                    onClick={() => void runAction(() => onSelectTarget(opp.playerId))}
                  >
                    {opp.displayName} ({opp.handCount} lá)
                  </button>
                ))}
            </div>
          </div>
        </div>
      )}

      {/* Modal: Give Favor Card */}
      {isGivingFavorCard && (
        <div className="ek-modal-backdrop">
          <div className="ek-modal-box ek-modal-wide" role="dialog" aria-modal="true">
            <h2>🙏 Bạn bị dính Xin Vía!</h2>
            <p>
              <strong>{pendingActorName}</strong> yêu cầu bạn chọn 1 lá bài trên tay để đưa cho họ:
            </p>
            <div className="ek-favor-cards-grid">
              {state.myHand.map((card) => (
                <CardView
                  key={card.id}
                  card={card}
                  disabled={busy}
                  onClick={() => void runAction(() => onGiveFavorCard(card.id))}
                />
              ))}
            </div>
          </div>
        </div>
      )}

      {/* Modal: Combo 3 of a Kind — Pick Target & Card Type */}
      {isChoosingThreeOfAKind && (
        <div className="ek-modal-backdrop">
          <div className="ek-modal-box ek-modal-wide" role="dialog" aria-modal="true">
            <h2>🎯 Combo 3 lá giống nhau!</h2>
            <p>Chọn đối thủ và gọi tên loại lá bài bạn muốn cướp:</p>

            <div className="ek-combo-section">
              <strong className="ek-combo-label">1. Chọn đối thủ:</strong>
              <div className="ek-defuse-presets">
                {aliveOpponents.map((opp) => (
                  <button
                    key={opp.playerId}
                    type="button"
                    className={`ek-pass-btn${effectiveThreeTargetId === opp.playerId ? ' is-chosen' : ''}`}
                    onClick={() => setThreeOfAKindTargetId(opp.playerId)}
                  >
                    {opp.displayName} ({opp.handCount} lá)
                  </button>
                ))}
              </div>
            </div>

            <div className="ek-combo-section">
              <strong className="ek-combo-label">2. Gọi tên loại bài muốn cướp:</strong>
              <div className="ek-cardtype-grid">
                {REQUESTABLE_CARD_TYPES.map((type) => {
                  const meta = CARD_META[type];
                  return (
                    <button
                      key={type}
                      type="button"
                      className={`ek-pass-btn ek-cardtype-btn${threeOfAKindCardType === type ? ' is-chosen' : ''}`}
                      onClick={() => setThreeOfAKindCardType(type)}
                    >
                      <span>{meta.cornerIcon}</span> {meta.title}
                    </button>
                  );
                })}
              </div>
            </div>

            <button
              type="button"
              className="ek-play-cta"
              disabled={busy || !effectiveThreeTargetId}
              onClick={() =>
                void runAction(() =>
                  onResolveThreeOfAKind(effectiveThreeTargetId, threeOfAKindCardType)
                )
              }
            >
              Xác nhận cướp {CARD_META[threeOfAKindCardType].title}
            </button>
          </div>
        </div>
      )}

      {/* Modal: Combo 5 Different Cards — Pick Card from Discard Pile */}
      {isPickingDiscard && (
        <div className="ek-modal-backdrop">
          <div className="ek-modal-box ek-modal-wide" role="dialog" aria-modal="true">
            <h2>♻️ Combo 5 lá khác loại!</h2>
            <p>Chọn 1 lá bài bất kỳ từ chồng bài bỏ để lấy về tay bạn:</p>
            <div className="ek-favor-cards-grid">
              {(state.selectableDiscardCards ?? []).map((card) => (
                <CardView
                  key={card.id}
                  card={card}
                  disabled={busy}
                  onClick={() => void runAction(() => onPickDiscardCard(card.id))}
                />
              ))}
            </div>
          </div>
        </div>
      )}

      {/* Modal: Defuse Reinsert Exploding Kitten */}
      {isDefusing && (
        <div className="ek-modal-backdrop">
          <div className="ek-modal-box" role="dialog" aria-modal="true">
            <h2>✂️ Đã Gỡ Bom Mèo Nổ!</h2>
            <p>
              Chọn vị trí bí mật để nhét lại Mèo Nổ vào bộ bài ({state.drawPileCount} lá còn lại):
            </p>
            <div className="ek-defuse-presets">
              <button type="button" className="ek-pass-btn" onClick={() => setDefuseIndex(0)}>
                Trên cùng (0)
              </button>
              {state.drawPileCount >= 1 && (
                <button type="button" className="ek-pass-btn" onClick={() => setDefuseIndex(1)}>
                  Lá thứ 2 (1)
                </button>
              )}
              {state.drawPileCount >= 2 && (
                <button type="button" className="ek-pass-btn" onClick={() => setDefuseIndex(2)}>
                  Lá thứ 3 (2)
                </button>
              )}
              <button
                type="button"
                className="ek-pass-btn"
                onClick={() => setDefuseIndex(state.drawPileCount)}
              >
                Dưới cùng ({state.drawPileCount})
              </button>
              <button
                type="button"
                className="ek-pass-btn"
                onClick={() =>
                  setDefuseIndex(Math.floor(Math.random() * (state.drawPileCount + 1)))
                }
              >
                Ngẫu nhiên
              </button>
            </div>

            <label className="ek-slider-label">
              Vị trí đã chọn: <strong>{defuseIndex}</strong> (0 = trên cùng,{' '}
              {state.drawPileCount} = dưới cùng)
              <input
                type="range"
                min={0}
                max={state.drawPileCount}
                value={defuseIndex}
                onChange={(e) => setDefuseIndex(Number(e.target.value))}
              />
            </label>

            <button
              type="button"
              className="ek-play-cta"
              disabled={busy}
              onClick={() => void runAction(() => onReinsertBomb(defuseIndex))}
            >
              Xác nhận đặt lại bom
            </button>
          </div>
        </div>
      )}

      {/* Modal: Game Over */}
      {state.phase === 'GameOver' && (
        <div className="ek-modal-backdrop">
          <div className="ek-modal-box" role="dialog" aria-modal="true">
            <h2>🏆 Trò chơi kết thúc!</h2>
            <p className="ek-winner-line">
              Người chiến thắng: <strong>{winner?.displayName ?? 'Không xác định'}</strong>
            </p>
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
                <p className="ek-sub-hint">Đang chờ chủ phòng bắt đầu ván mới...</p>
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

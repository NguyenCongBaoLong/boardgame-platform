import { useEffect, useMemo, useRef, useState, type PointerEvent as ReactPointerEvent } from 'react';
import {
  UNO_COLOR_META,
  UNO_VALUE_DISPLAY,
  type UnoCard,
  type UnoColor,
  type UnoPlayerViewState,
} from '../types/uno';
import { RulesModal } from './RulesModal';
import { UnoCardView } from './UnoCardView';
import '../uno.css';

interface UnoTableProps {
  state: UnoPlayerViewState;
  signalRConnected: boolean;
  errorMessage: string | null;
  onPlayCard: (cardId: string, chosenWildColor?: UnoColor | null) => Promise<void>;
  onDrawCard: () => Promise<void>;
  onPassTurn: () => Promise<void>;
  onCallUno: () => Promise<void>;
  onCatchUno: (targetPlayerId: string) => Promise<void>;
  onRestartGame: () => Promise<void>;
  onLeaveRoom: () => Promise<void>;
}

const WILD_COLORS: UnoColor[] = ['Red', 'Yellow', 'Green', 'Blue'];

export function UnoTable({
  state,
  signalRConnected,
  errorMessage,
  onPlayCard,
  onDrawCard,
  onPassTurn,
  onCallUno,
  onCatchUno,
  onRestartGame,
  onLeaveRoom,
}: UnoTableProps) {
  const [selectedCardId, setSelectedCardId] = useState<string | null>(null);
  const [wildPendingCard, setWildPendingCard] = useState<UnoCard | null>(null);
  const [zoomedCard, setZoomedCard] = useState<UnoCard | null>(null);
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
    setWildPendingCard(null);
  }, [state.stateVersion, state.phase]);

  useEffect(() => {
    const ids = state.myHand.map((c) => c.id);
    const idSet = new Set(ids);
    setHandOrderIds((prev) => {
      const kept = prev.filter((id) => idSet.has(id));
      const keptSet = new Set(kept);
      const added = ids.filter((id) => !keptSet.has(id));
      return [...kept, ...added];
    });
  }, [state.myHand]);

  useEffect(() => {
    const el = handStripRef.current;
    if (!el) return;
    const updateWidth = () => setHandContainerWidth(el.clientWidth);
    updateWidth();
    if (typeof ResizeObserver !== 'undefined') {
      const obs = new ResizeObserver(updateWidth);
      obs.observe(el);
      return () => obs.disconnect();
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
      const s = dragSessionRef.current;
      if (!s || s.pointerId !== e.pointerId) return;
      if (s.mode === 'pending') {
        if (Math.abs(e.clientX - s.startX) > 10 || Math.abs(e.clientY - s.startY) > 10) {
          clearLongPressTimer();
          dragSessionRef.current = null;
        }
        return;
      }

      setHandOrderIds((prev) => {
        const fromIdx = prev.indexOf(s.cardId);
        if (fromIdx === -1) return prev;
        let targetIdx = fromIdx;
        for (let i = 0; i < prev.length; i++) {
          const el = cardRefs.current[prev[i]];
          if (!el) continue;
          const rect = el.getBoundingClientRect();
          const cx = rect.left + rect.width / 2;
          if (i < fromIdx && e.clientX < cx) {
            targetIdx = i;
            break;
          }
          if (i > fromIdx && e.clientX > cx) {
            targetIdx = i;
          }
        }
        if (targetIdx === fromIdx) return prev;
        const next = [...prev];
        const [moved] = next.splice(fromIdx, 1);
        next.splice(targetIdx, 0, moved);
        return next;
      });
    };

    const onEnd = (e: PointerEvent) => {
      const s = dragSessionRef.current;
      if (!s || s.pointerId !== e.pointerId) return;
      clearLongPressTimer();
      const wasDragging = s.mode === 'dragging';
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
  const winner = state.players.find((p) => p.playerId === state.winnerPlayerId);

  const isMyTurn =
    state.phase === 'Playing' && state.currentTurnPlayerId === state.viewerPlayerId;

  const playableSet = useMemo(() => new Set(state.playableCardIds), [state.playableCardIds]);

  const orderedHand = useMemo(() => {
    const byId = new Map(state.myHand.map((c) => [c.id, c]));
    const result: UnoCard[] = [];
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
    const cardW = handContainerWidth < 430 ? 86 : 102;
    const usable = Math.max(200, handContainerWidth - 16);
    if (count * cardW + (count - 1) * 4 <= usable) return 4;
    const step = (usable - cardW) / (count - 1);
    return Math.max(-(cardW - 22), Math.floor(step - cardW));
  }, [orderedHand.length, handContainerWidth]);

  const selectedCard = useMemo(
    () => orderedHand.find((c) => c.id === selectedCardId) ?? null,
    [orderedHand, selectedCardId]
  );

  const canPlaySelected = Boolean(isMyTurn && selectedCard && playableSet.has(selectedCard.id));
  const canCallUno = Boolean(
    state.phase === 'Playing' && me && me.handCount <= 2 && !me.hasCalledUno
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

  const handleCardClick = (card: UnoCard) => {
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

  const handlePlaySelected = () => {
    if (!selectedCard || !canPlaySelected || busy) return;
    if (selectedCard.color === 'Wild') {
      setWildPendingCard(selectedCard);
      return;
    }
    void runAction(() => onPlayCard(selectedCard.id, null));
  };

  const activeColorMeta = UNO_COLOR_META[state.activeColor] ?? UNO_COLOR_META.Red;
  const latestEvents = [...state.eventLog].reverse();
  const lastEvent = latestEvents[0];

  return (
    <div className="uno-shell">
      <div className="uno-frame">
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
            <span className="ek-room-chip">🎨 UNO! · {state.roomCode}</span>
            <span
              className={`ek-circle-btn ek-status-circle ${signalRConnected ? 'is-online' : 'is-offline'}`}
            >
              {signalRConnected ? '⚡' : '📡'}
            </span>
            <button
              type="button"
              className="ek-circle-btn"
              title="Xem luật chơi UNO!"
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

        {/* Opponents Strip */}
        <section className="uno-opponents-row" aria-label="Đối thủ">
          {opponents.map((opp) => (
            <article
              key={opp.playerId}
              className={`uno-opp-card${opp.isCurrentTurn ? ' is-turn' : ''}`}
            >
              <div className="uno-opp-name">
                <strong>
                  {opp.isBot ? '🤖 ' : ''}
                  {opp.displayName}
                </strong>
                <span className="uno-count-pill">🃏 {opp.handCount}</span>
              </div>
              {opp.handCount === 1 && opp.hasCalledUno && (
                <span className="uno-badge-called">UNO!</span>
              )}
              {opp.canBeCaughtUno && (
                <button
                  type="button"
                  className="uno-catch-btn"
                  disabled={busy}
                  onClick={() => void runAction(() => onCatchUno(opp.playerId))}
                >
                  🚨 Bắt UNO (+2)
                </button>
              )}
            </article>
          ))}
        </section>

        {errorMessage && (
          <div className="ek-toast-error" role="alert">
            {errorMessage}
          </div>
        )}

        {/* Center UNO Table */}
        <section
          className="uno-table-arena"
          style={{ ['--uno-active-color' as string]: activeColorMeta.hex }}
        >
          <div className="uno-arena-meta">
            <span className="uno-color-pill">
              <span
                className="uno-color-swatch"
                style={{ backgroundColor: activeColorMeta.hex }}
              />
              Màu hiện tại: <strong>{activeColorMeta.label}</strong>
            </span>
            <span className="uno-dir-pill">
              {state.direction === 1 ? '↻ Thuận chiều' : '↺ Ngược chiều'}
            </span>
          </div>

          <div className="uno-piles-row">
            {/* Draw Pile */}
            <button
              type="button"
              className={`uno-draw-deck${isMyTurn ? ' can-draw' : ''}`}
              disabled={!isMyTurn || busy || (state.hasDrawnThisTurn && state.pendingDrawCount === 0)}
              onClick={() => void runAction(onDrawCard)}
              title="Chạm để rút bài"
            >
              <div className="uno-deck-oval">UNO</div>
              <span className="ek-deck-pill">{state.drawPileCount} lá</span>
            </button>

            {/* Top Discard Card */}
            <div
              className="uno-discard-wrap"
              onClick={() => state.topDiscardCard && setZoomedCard(state.topDiscardCard)}
            >
              {state.topDiscardCard && <UnoCardView card={state.topDiscardCard} />}
            </div>
          </div>

          {state.pendingDrawCount > 0 && (
            <div className="uno-penalty-banner">
              🔥 Đang cộng dồn phạt <strong>+{state.pendingDrawCount} lá</strong>! Chồng thêm lá{' '}
              <strong>+2</strong> hoặc bấm <strong>Rút +{state.pendingDrawCount}</strong>.
            </div>
          )}
        </section>

        {/* Status + Primary Action Bar */}
        <section className="ek-action-bar">
          <div className="ek-status-box">
            <div className="ek-status-line">
              {isMyTurn ? (
                selectedCard ? (
                  canPlaySelected ? (
                    <span>
                      Sẵn sàng đánh:{' '}
                      <strong>
                        {UNO_COLOR_META[selectedCard.color].label}{' '}
                        {UNO_VALUE_DISPLAY[selectedCard.value].title}
                      </strong>
                    </span>
                  ) : (
                    <span>Lá bài đang chọn không khớp màu/số hiện tại</span>
                  )
                ) : state.hasDrawnThisTurn ? (
                  <span>Bạn vừa rút bài — đánh lá hợp lệ hoặc bấm Bỏ qua lượt</span>
                ) : (
                  <span>Lượt của bạn — chọn lá bài sáng viền hoặc chạm bộ bài để rút</span>
                )
              ) : (
                <span>
                  Lượt của <strong>{currentPlayer?.displayName ?? '...'}</strong>
                </span>
              )}
            </div>
            {lastEvent && <div className="ek-last-event-sub">{lastEvent.message}</div>}
          </div>

          <div className="ek-action-buttons">
            {canCallUno && (
              <button
                type="button"
                className="uno-shout-btn"
                disabled={busy}
                onClick={() => void runAction(onCallUno)}
              >
                📣 UNO!
              </button>
            )}

            {isMyTurn && canPlaySelected ? (
              <button
                type="button"
                className="ek-play-cta"
                disabled={busy}
                onClick={handlePlaySelected}
              >
                ⚡ ĐÁNH BÀI!
              </button>
            ) : isMyTurn && state.hasDrawnThisTurn && state.pendingDrawCount === 0 ? (
              <button
                type="button"
                className="ek-pass-btn"
                disabled={busy}
                onClick={() => void runAction(onPassTurn)}
              >
                ⏭️ Bỏ qua lượt
              </button>
            ) : isMyTurn ? (
              <button
                type="button"
                className="ek-play-cta ek-draw-bar-btn"
                disabled={busy}
                onClick={() => void runAction(onDrawCard)}
              >
                {state.pendingDrawCount > 0 ? `Rút +${state.pendingDrawCount}` : '🃏 Rút 1 lá'}
              </button>
            ) : (
              <button type="button" className="ek-pass-btn" onClick={() => setShowLogModal(true)}>
                📜 Nhật ký
              </button>
            )}
          </div>
        </section>

        {/* Bottom Full-Fit Hand */}
        <section className="ek-hand-dock" aria-label="Bài của bạn">
          <div
            ref={handStripRef}
            className={`ek-hand-strip${draggingCardId ? ' is-reordering' : ''}`}
            style={{ ['--ek-card-overlap' as string]: `${handOverlapMarginPx}px` }}
          >
            {orderedHand.length === 0 ? (
              <div className="ek-empty-hand-msg">Bạn đã hết bài!</div>
            ) : (
              orderedHand.map((card) => {
                const isPlayable = isMyTurn && playableSet.has(card.id);
                return (
                  <UnoCardView
                    key={card.id}
                    card={card}
                    inHand
                    selected={selectedCardId === card.id}
                    playable={isPlayable}
                    dimmed={isMyTurn && !isPlayable}
                    dragging={draggingCardId === card.id}
                    cardRef={(el) => {
                      cardRefs.current[card.id] = el;
                    }}
                    onClick={() => handleCardClick(card)}
                    onPointerDown={(e) => handleCardPointerDown(card.id, e)}
                    onContextMenu={(e) => e.preventDefault()}
                  />
                );
              })
            )}
          </div>
          {orderedHand.length > 1 && (
            <div className="ek-hand-footer-bar">
              <span className="ek-reorder-hint uno-hint-light">
                💡 Chạm để chọn · Chạm đúp để phóng to · Nhấn giữ để sắp xếp
              </span>
            </div>
          )}
        </section>
      </div>

      {/* Modal: Wild Color Picker */}
      {wildPendingCard && (
        <div className="ek-modal-backdrop" onClick={() => setWildPendingCard(null)}>
          <div
            className="ek-modal-box"
            role="dialog"
            aria-modal="true"
            onClick={(e) => e.stopPropagation()}
          >
            <h2>🎨 Chọn màu mới</h2>
            <p>Chọn màu bạn muốn chuyển sang cho lá {UNO_VALUE_DISPLAY[wildPendingCard.value].title}:</p>
            <div className="uno-color-picker-grid">
              {WILD_COLORS.map((c) => (
                <button
                  key={c}
                  type="button"
                  className="uno-color-choice-btn"
                  style={{ backgroundColor: UNO_COLOR_META[c].hex }}
                  disabled={busy}
                  onClick={() =>
                    void runAction(async () => {
                      const cid = wildPendingCard.id;
                      setWildPendingCard(null);
                      await onPlayCard(cid, c);
                    })
                  }
                >
                  {UNO_COLOR_META[c].label}
                </button>
              ))}
            </div>
            <button
              type="button"
              className="ek-pass-btn"
              onClick={() => setWildPendingCard(null)}
            >
              Hủy
            </button>
          </div>
        </div>
      )}

      {/* Modal: Zoomed Card */}
      {zoomedCard && (
        <div className="ek-modal-backdrop" onClick={() => setZoomedCard(null)}>
          <div
            className="ek-zoom-modal"
            role="dialog"
            aria-modal="true"
            onClick={(e) => e.stopPropagation()}
          >
            <div className="uno-zoom-stage">
              <UnoCardView card={zoomedCard} />
            </div>
            <div className="ek-zoom-caption">
              <strong>
                {UNO_COLOR_META[zoomedCard.color].label} — {UNO_VALUE_DISPLAY[zoomedCard.value].title}
              </strong>
            </div>
            <button type="button" className="ek-pass-btn" onClick={() => setZoomedCard(null)}>
              Đóng
            </button>
          </div>
        </div>
      )}

      {/* Modal: Rules */}
      {showRulesModal && (
        <RulesModal initialGame="uno" onClose={() => setShowRulesModal(false)} />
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
              <h2>📜 Nhật ký UNO! (v{state.stateVersion})</h2>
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
            <h2>🏆 Kết thúc ván UNO!</h2>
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

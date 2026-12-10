import { useEffect, useState } from 'react';
import {
  NINJA_CARD_META,
  NINJA_HOUSE_META,
  type NinjaCard,
  type NinjaNightStep,
  type NinjaPlayerViewState,
} from '../types/ninja';
import { NinjaCardView } from './NinjaCardView';
import { RulesModal } from './RulesModal';
import '../ninja.css';

interface NinjaTableProps {
  state: NinjaPlayerViewState;
  signalRConnected: boolean;
  errorMessage: string | null;
  onSubmitDraftPick: (cardId: string) => Promise<void>;
  onPlayNightCard: (
    cardId: string,
    targetPlayerId?: string | null,
    secondTargetPlayerId?: string | null
  ) => Promise<void>;
  onPassNightStep: () => Promise<void>;
  onResolveShinobiDecision: (killTarget: boolean) => Promise<void>;
  onStartNextRound: () => Promise<void>;
  onRestartGame: () => Promise<void>;
  onLeaveRoom: () => Promise<void>;
}

const NIGHT_STEPS: { id: NinjaNightStep; label: string; icon: string }[] = [
  { id: 'Spy', label: '1. Spy', icon: '🕵️' },
  { id: 'Mystic', label: '2. Mystic', icon: '🔮' },
  { id: 'Trickster', label: '3. Trickster', icon: '🎭' },
  { id: 'BlindAssassin', label: '4. Assassin', icon: '🗡️' },
  { id: 'Shinobi', label: '5. Shinobi', icon: '🥷' },
];

export function NinjaTable({
  state,
  signalRConnected,
  errorMessage,
  onSubmitDraftPick,
  onPlayNightCard,
  onPassNightStep,
  onResolveShinobiDecision,
  onStartNextRound,
  onRestartGame,
  onLeaveRoom,
}: NinjaTableProps) {
  const [targetingCard, setTargetingCard] = useState<NinjaCard | null>(null);
  const [swapFirstId, setSwapFirstId] = useState<string | null>(null);
  const [hideHouse, setHideHouse] = useState(false);
  const [showLogModal, setShowLogModal] = useState(false);
  const [showRulesModal, setShowRulesModal] = useState(false);
  const [busy, setBusy] = useState(false);

  useEffect(() => {
    setTargetingCard(null);
    setSwapFirstId(null);
  }, [state.stateVersion, state.phase]);

  const me = state.players.find((p) => p.playerId === state.viewerPlayerId);
  const isMyNightTurn =
    state.phase === 'NightPhase' && state.activeNightPlayerId === state.viewerPlayerId;
  const isMyShinobiDecision =
    state.phase === 'ShinobiDecision' &&
    state.shinobiDecision?.actorPlayerId === state.viewerPlayerId;

  const isDraftPhase = state.phase === 'DraftStep1' || state.phase === 'DraftStep2';

  const runAction = async (fn: () => Promise<void>) => {
    if (busy) return;
    setBusy(true);
    try {
      await fn();
    } finally {
      setBusy(false);
    }
  };

  const myHouseMeta = state.myHouseCard ? NINJA_HOUSE_META[state.myHouseCard.house] : null;
  const latestEvents = [...state.eventLog].reverse();
  const lastEvent = latestEvents[0];

  const handleSelectTarget = (targetId: string) => {
    if (!targetingCard || busy) return;
    const meta = NINJA_CARD_META[targetingCard.type];
    if (meta.needsTwoTargets) {
      if (!swapFirstId) {
        setSwapFirstId(targetId);
        return;
      }
      if (swapFirstId === targetId) {
        setSwapFirstId(null);
        return;
      }
      const cid = targetingCard.id;
      const first = swapFirstId;
      setTargetingCard(null);
      setSwapFirstId(null);
      void runAction(() => onPlayNightCard(cid, first, targetId));
      return;
    }

    const cid = targetingCard.id;
    setTargetingCard(null);
    void runAction(() => onPlayNightCard(cid, targetId, null));
  };

  return (
    <div className="nj-shell">
      <div className="nj-frame">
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
            <span className="ek-room-chip">
              🥷 Vòng {state.roundNumber} · {state.roomCode}
            </span>
            <span
              className={`ek-circle-btn ek-status-circle ${signalRConnected ? 'is-online' : 'is-offline'}`}
            >
              {signalRConnected ? '⚡' : '📡'}
            </span>
            <button
              type="button"
              className="ek-circle-btn"
              title="Xem luật Night of the Ninja"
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

        {/* 5 Night Steps Stepper */}
        <div className="nj-stepper" aria-label="Tiến trình Đêm">
          {NIGHT_STEPS.map((s) => {
            const active =
              (state.phase === 'NightPhase' || state.phase === 'ShinobiDecision') &&
              state.currentNightStep === s.id;
            return (
              <span key={s.id} className={`nj-step-pill${active ? ' is-active' : ''}`}>
                {s.icon} {s.label}
              </span>
            );
          })}
        </div>

        {errorMessage && (
          <div className="ek-toast-error" role="alert">
            {errorMessage}
          </div>
        )}

        {/* My Secret House Card */}
        {state.myHouseCard && myHouseMeta && (
          <section className={`nj-my-house tone-${myHouseMeta.tone}`}>
            <div>
              <div className="nj-my-house-label">Thẻ Gia tộc bí mật của bạn (Mục tiêu: 10 🏆)</div>
              <div className="nj-my-house-value">
                {hideHouse ? (
                  '🙈 Đã che thẻ Gia tộc'
                ) : (
                  <>
                    {myHouseMeta.icon} <strong>{myHouseMeta.label}</strong>
                    {state.myHouseCard.house !== 'Ronin' && (
                      <span className="nj-rank-badge">Rank {state.myHouseCard.rank}</span>
                    )}
                  </>
                )}
              </div>
            </div>
            <div className="nj-my-house-right">
              <span className="nj-honor-pill">🏆 {me?.honorPoints ?? 0}/10</span>
              <button
                type="button"
                className="ek-pass-btn"
                onClick={() => setHideHouse((v) => !v)}
              >
                {hideHouse ? 'Hiện' : 'Che'}
              </button>
            </div>
          </section>
        )}

        {/* Players Grid (with Honor, Alive/Killed, Public House & Private Spy Intel!) */}
        <section className="nj-players-grid" aria-label="Danh sách Ninja">
          {state.players.map((p) => {
            const isMe = p.playerId === state.viewerPlayerId;
            const revealedMeta = p.revealedHouse ? NINJA_HOUSE_META[p.revealedHouse.house] : null;
            const intelMeta = p.myIntelOnPlayer ? NINJA_HOUSE_META[p.myIntelOnPlayer.house] : null;

            return (
              <article
                key={p.playerId}
                className={[
                  'nj-player-card',
                  p.isActiveNightActor ? 'is-active' : '',
                  !p.isAlive ? 'is-killed' : '',
                  isMe ? 'is-me' : '',
                ]
                  .filter(Boolean)
                  .join(' ')}
              >
                <div className="nj-player-top">
                  <strong>
                    {p.isBot ? '🤖 ' : ''}
                    {p.displayName}
                    {isMe ? ' (Bạn)' : ''}
                  </strong>
                  <span className="nj-honor-mini">🏆 {p.honorPoints}</span>
                </div>

                <div className="nj-player-status">
                  <span>{p.isAlive ? '🥷 Còn sống' : '💀 Đã bị ám sát'}</span>
                  {isDraftPhase ? (
                    <span className="nj-draft-tag">
                      {p.hasSubmittedDraft ? '✅ Đã chọn' : '⏳ Đang Draft'}
                    </span>
                  ) : (
                    <span>🃏 {p.handCount} lá</span>
                  )}
                </div>

                {/* Publicly revealed house (at Dawn or Troublemaker) */}
                {!isMe && revealedMeta && p.revealedHouse && (
                  <div className={`nj-house-chip tone-${revealedMeta.tone}`}>
                    {revealedMeta.icon} {revealedMeta.label}
                    {p.revealedHouse.house !== 'Ronin' ? ` #${p.revealedHouse.rank}` : ''}
                  </div>
                )}

                {/* Private Spy/Mystic/Shinobi Intel — ONLY visible to viewer! */}
                {!isMe && !revealedMeta && intelMeta && p.myIntelOnPlayer && (
                  <div className={`nj-intel-chip tone-${intelMeta.tone}`}>
                    🕵️ Đã soi: {intelMeta.icon} {intelMeta.label}
                    {p.myIntelOnPlayer.house !== 'Ronin' ? ` #${p.myIntelOnPlayer.rank}` : ''}
                    {p.myIntelOnPlayer.seenCardTitle ? ` · ${p.myIntelOnPlayer.seenCardTitle}` : ''}
                  </div>
                )}
              </article>
            );
          })}
        </section>

        {/* Center Interactive Area: Draft / Night Action / Dawn Reveal */}
        <section className="nj-arena">
          {isDraftPhase ? (
            <div className="nj-draft-box">
              <h2>
                {state.phase === 'DraftStep1'
                  ? '📜 Bước Draft 1/2: Chọn giữ 1 trong 3 lá bài Ninja'
                  : '📜 Bước Draft 2/2: Chọn giữ 1 trong 2 lá vừa nhận'}
              </h2>
              {state.hasViewerSubmittedDraft ? (
                <p className="nj-wait-text">
                  ✅ Bạn đã chọn xong! Đang chờ các Ninja khác chọn bài...
                </p>
              ) : (
                <div className="nj-cards-row">
                  {state.myDraftPack.map((card) => (
                    <NinjaCardView
                      key={card.id}
                      card={card}
                      playable
                      disabled={busy}
                      onClick={() => void runAction(() => onSubmitDraftPick(card.id))}
                    />
                  ))}
                </div>
              )}
            </div>
          ) : state.phase === 'RoundReveal' ? (
            <div className="nj-dawn-box">
              <h2>🌅 Bình minh vòng {state.roundNumber}!</h2>
              <p>{state.lastRoundSummary}</p>
              {me?.isHost ? (
                <button
                  type="button"
                  className="ek-play-cta"
                  disabled={busy}
                  onClick={() => void runAction(onStartNextRound)}
                >
                  🏮 Sang vòng {state.roundNumber + 1}
                </button>
              ) : (
                <p className="nj-wait-text">Đang chờ chủ phòng mở vòng tiếp theo...</p>
              )}
            </div>
          ) : (
            <div className="nj-night-box">
              <div className="nj-night-status">
                {isMyNightTurn ? (
                  <>
                    <strong>
                      🌙 Tới lượt bạn hành động — Pha {state.currentNightStep}!
                    </strong>
                    <p>
                      Chọn lá bài sáng viền bên dưới để sử dụng, hoặc bấm{' '}
                      <strong>Ẩn mình (Bỏ qua)</strong> để giữ bí mật.
                    </p>
                  </>
                ) : (
                  <>
                    <strong>🌙 Đang diễn ra Pha {state.currentNightStep}</strong>
                    <p>{lastEvent?.message ?? 'Đang chờ Ninja hành động trong bóng tối...'}</p>
                  </>
                )}
              </div>

              {isMyNightTurn && (
                <button
                  type="button"
                  className="ek-pass-btn"
                  disabled={busy}
                  onClick={() => void runAction(onPassNightStep)}
                >
                  🫥 Ẩn mình (Bỏ qua pha này)
                </button>
              )}
            </div>
          )}
        </section>

        {/* My Hand (2 Ninja Cards) */}
        <section className="nj-hand-box">
          <h3>Bài Ninja trên tay bạn ({state.myHand.length} lá)</h3>
          <div className="nj-cards-row">
            {state.myHand.length === 0 ? (
              <p className="nj-wait-text">Chưa có lá bài nào (hoặc bạn đã đánh hết trong vòng này).</p>
            ) : (
              state.myHand.map((card) => {
                const meta = NINJA_CARD_META[card.type];
                const canPlayNow = isMyNightTurn && meta.nightStep === state.currentNightStep;
                return (
                  <NinjaCardView
                    key={card.id}
                    card={card}
                    playable={canPlayNow}
                    disabled={!canPlayNow || busy}
                    onClick={() => {
                      if (!canPlayNow) return;
                      setSwapFirstId(null);
                      setTargetingCard(card);
                    }}
                  />
                );
              })
            )}
          </div>
        </section>
      </div>

      {/* Modal: Choose Target for Night Card */}
      {targetingCard && (
        <div className="ek-modal-backdrop" onClick={() => setTargetingCard(null)}>
          <div
            className="ek-modal-box"
            role="dialog"
            aria-modal="true"
            onClick={(e) => e.stopPropagation()}
          >
            <div className="ek-modal-header">
              <h2>
                {NINJA_CARD_META[targetingCard.type].icon}{' '}
                {NINJA_CARD_META[targetingCard.type].title}
              </h2>
              <button
                type="button"
                className="ek-pass-btn"
                onClick={() => setTargetingCard(null)}
              >
                Hủy
              </button>
            </div>
            <p>
              {NINJA_CARD_META[targetingCard.type].needsTwoTargets
                ? swapFirstId
                  ? 'Chọn người chơi thứ 2 để tráo thẻ Gia tộc:'
                  : 'Chọn người chơi thứ 1 để tráo thẻ Gia tộc:'
                : 'Chọn 1 Ninja còn sống làm mục tiêu:'}
            </p>
            <div className="ek-modal-choices">
              {state.players
                .filter(
                  (p) =>
                    p.isAlive &&
                    (NINJA_CARD_META[targetingCard.type].needsTwoTargets ||
                      p.playerId !== state.viewerPlayerId)
                )
                .map((p) => (
                  <button
                    key={p.playerId}
                    type="button"
                    className={`ek-play-cta${swapFirstId === p.playerId ? ' nj-selected-swap' : ''}`}
                    disabled={busy}
                    onClick={() => handleSelectTarget(p.playerId)}
                  >
                    {p.isBot ? '🤖 ' : ''}
                    {p.displayName}
                    {p.playerId === state.viewerPlayerId ? ' (Bạn)' : ''}
                    {swapFirstId === p.playerId ? ' ✓ (Đã chọn #1)' : ''}
                  </button>
                ))}
            </div>
          </div>
        </div>
      )}

      {/* Modal: Shinobi Kill or Spare Decision */}
      {isMyShinobiDecision && state.shinobiDecision && (
        <div className="ek-modal-backdrop">
          <div className="ek-modal-box" role="dialog" aria-modal="true">
            <h2>🥷 Quyết định của Shinobi!</h2>
            {(() => {
              const target = state.players.find(
                (p) => p.playerId === state.shinobiDecision?.targetPlayerId
              );
              const house = state.shinobiDecision.targetHouse;
              const houseMeta = house ? NINJA_HOUSE_META[house.house] : null;
              return (
                <>
                  <p>
                    Bạn vừa nhìn trộm thẻ Gia tộc của{' '}
                    <strong>{target?.displayName ?? 'mục tiêu'}</strong>:
                  </p>
                  {house && houseMeta && (
                    <div className={`nj-shinobi-reveal tone-${houseMeta.tone}`}>
                      {houseMeta.icon} <strong>{houseMeta.label}</strong>
                      {house.house !== 'Ronin' ? ` — Rank ${house.rank}` : ''}
                    </div>
                  )}
                  <div className="nj-shinobi-btns">
                    <button
                      type="button"
                      className="ek-nope-cta"
                      disabled={busy}
                      onClick={() => void runAction(() => onResolveShinobiDecision(true))}
                    >
                      🗡️ Ám sát ngay!
                    </button>
                    <button
                      type="button"
                      className="ek-play-cta ek-draw-bar-btn"
                      disabled={busy}
                      onClick={() => void runAction(() => onResolveShinobiDecision(false))}
                    >
                      🕊️ Tha mạng
                    </button>
                  </div>
                </>
              );
            })()}
          </div>
        </div>
      )}

      {/* Modal: Rules */}
      {showRulesModal && (
        <RulesModal initialGame="ninja" onClose={() => setShowRulesModal(false)} />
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
              <h2>📜 Nhật ký Đêm của Ninja</h2>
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
            <h2>🏆 Kết thúc Night of the Ninja!</h2>
            <p className="ek-winner-line">
              Quán quân Danh dự:{' '}
              {state.players
                .filter((p) => state.winnerPlayerIds.includes(p.playerId))
                .map((p) => `${p.displayName} (${p.honorPoints} 🏆)`)
                .join(', ')}
            </p>
            <p>{state.lastRoundSummary}</p>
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

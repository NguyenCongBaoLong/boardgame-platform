import { useEffect, useState } from 'react';
import { RulesModal } from './RulesModal';
import {
  WEREWOLF_ROLE_MAP,
  type WerewolfPlayerViewState,
} from '../types/werewolf';
import '../werewolf.css';

interface WerewolfTableProps {
  state: WerewolfPlayerViewState;
  signalRConnected: boolean;
  errorMessage: string | null;
  onCupidLink: (a: string, b: string) => Promise<void>;
  onBodyguardProtect: (targetId: string) => Promise<void>;
  onSeerInspect: (targetId: string) => Promise<void>;
  onWolfSeerInspect: (targetId: string) => Promise<void>;
  onWolfVoteBite: (
    targetId: string,
    useAlphaCurse: boolean,
    secondTargetId: string | null
  ) => Promise<void>;
  onWitchAct: (healTargetId: string | null, poisonTargetId: string | null) => Promise<void>;
  onHunterShoot: (targetId: string) => Promise<void>;
  onStartDayVoting: () => Promise<void>;
  onCastDayVote: (targetId: string | null) => Promise<void>;
  onRestartGame: () => Promise<void>;
  onLeaveRoom: () => void;
}

export function WerewolfTable({
  state,
  signalRConnected,
  errorMessage,
  onCupidLink,
  onBodyguardProtect,
  onSeerInspect,
  onWolfSeerInspect,
  onWolfVoteBite,
  onWitchAct,
  onHunterShoot,
  onStartDayVoting,
  onCastDayVote,
  onRestartGame,
  onLeaveRoom,
}: WerewolfTableProps) {
  const [hideIdentity, setHideIdentity] = useState(false);
  const [showRules, setShowRules] = useState(false);
  const [showLog, setShowLog] = useState(false);

  // Interactive selections
  const [cupidPicks, setCupidPicks] = useState<string[]>([]);
  const [wolfPrimaryId, setWolfPrimaryId] = useState<string | null>(null);
  const [wolfSecondId, setWolfSecondId] = useState<string | null>(null);
  const [useAlphaCurse, setUseAlphaCurse] = useState(false);
  const [witchHealId, setWitchHealId] = useState<string | null>(null);
  const [witchPoisonId, setWitchPoisonId] = useState<string | null>(null);

  const me = state.players.find((p) => p.id === state.viewerPlayerId);
  const isHost = Boolean(me?.isHost);
  const myRoleMeta = state.myRole ? WEREWOLF_ROLE_MAP[state.myRole] : null;
  const isNight = state.phase === 'NightActions' || state.phase === 'NightWitch';

  useEffect(() => {
    setCupidPicks([]);
    setWolfPrimaryId(null);
    setWolfSecondId(null);
    setUseAlphaCurse(false);
    setWitchHealId(null);
    setWitchPoisonId(null);
  }, [state.phase, state.dayNumber]);

  const handlePlayerCardClick = (targetId: string) => {
    const target = state.players.find((p) => p.id === targetId);
    if (!target || !target.isAlive) return;

    // 1) Cupid Night 1
    if (state.needsCupidAction) {
      setCupidPicks((prev) => {
        if (prev.includes(targetId)) return prev.filter((id) => id !== targetId);
        if (prev.length >= 2) return [prev[1], targetId];
        return [...prev, targetId];
      });
      return;
    }

    // 2) Bodyguard
    if (state.needsBodyguardAction) {
      if (targetId === state.lastProtectedPlayerId) return;
      void onBodyguardProtect(targetId);
      return;
    }

    // 3) Seer
    if (state.needsSeerAction && targetId !== state.viewerPlayerId) {
      void onSeerInspect(targetId);
      return;
    }

    // 4) WolfSeer (must inspect before or alongside wolf bite)
    if (state.needsWolfSeerAction && targetId !== state.viewerPlayerId) {
      void onWolfSeerInspect(targetId);
      return;
    }

    // 5) Wolf Bite selection
    if (state.needsWolfAction && !target.isWolfTeammate && targetId !== state.viewerPlayerId) {
      if (state.wolvesBitesAllowedTonight >= 2) {
        if (wolfPrimaryId === targetId) {
          setWolfPrimaryId(null);
        } else if (wolfSecondId === targetId) {
          setWolfSecondId(null);
        } else if (!wolfPrimaryId) {
          setWolfPrimaryId(targetId);
        } else {
          setWolfSecondId(targetId);
        }
      } else {
        setWolfPrimaryId((prev) => (prev === targetId ? null : targetId));
      }
      return;
    }

    // 6) Witch Poison selection
    if (state.needsWitchAction && state.witchCanPoison && targetId !== state.viewerPlayerId) {
      setWitchPoisonId((prev) => (prev === targetId ? null : targetId));
      return;
    }

    // 7) Hunter Revenge
    if (state.needsHunterAction && targetId !== state.viewerPlayerId) {
      void onHunterShoot(targetId);
      return;
    }

    // 8) Day Voting
    if (state.phase === 'DayVoting' && state.myIsAlive && !state.myHasVotedDay) {
      void onCastDayVote(targetId);
    }
  };

  const hasAnyClickableAction =
    state.needsCupidAction ||
    state.needsBodyguardAction ||
    state.needsSeerAction ||
    state.needsWolfSeerAction ||
    state.needsWolfAction ||
    (state.needsWitchAction && state.witchCanPoison) ||
    state.needsHunterAction ||
    (state.phase === 'DayVoting' && state.myIsAlive && !state.myHasVotedDay);

  return (
    <div className={`ww-screen ${isNight ? 'is-night' : 'is-day'}`}>
      {/* Top Bar */}
      <header className="ww-topbar">
        <div className="ww-topbar-left">
          <span className="ww-brand">🐺 MA SÓI</span>
          <span className="ww-pill">
            {isNight ? `🌙 Đêm ${state.dayNumber}` : `☀️ Ngày ${state.dayNumber}`}
          </span>
          <span className="ww-pill">
            Còn sống: {state.players.filter((p) => p.isAlive).length}/{state.players.length}
          </span>
          <span className={`ww-conn-pill${signalRConnected ? ' ok' : ''}`}>
            {signalRConnected ? '● Live' : '○ Mất nối'}
          </span>
        </div>
        <div className="ww-topbar-right">
          <button type="button" className="ww-btn-ghost" onClick={() => setShowLog((v) => !v)}>
            📜 Nhật ký ({state.actionLog.length})
          </button>
          <button type="button" className="ww-btn-ghost" onClick={() => setShowRules(true)}>
            📖 Luật
          </button>
          <button type="button" className="ww-btn-ghost danger" onClick={onLeaveRoom}>
            🚪 Thoát
          </button>
        </div>
      </header>

      <main className="ww-main">
        {/* Secret Role Identity Card */}
        {myRoleMeta && (
          <section className={`ww-identity-card faction-${myRoleMeta.faction.toLowerCase()}`}>
            <div className="ww-identity-top">
              <div>
                <span className="ww-eyebrow">
                  VAI TRÒ BÍ MẬT CỦA BẠN {!state.myIsAlive && '· 💀 BẠN ĐÃ CHẾT'}
                </span>
                {hideIdentity ? (
                  <h2 className="ww-hidden-text">🔒 Đang ẩn vai (bấm Hiện để xem)</h2>
                ) : (
                  <h2>
                    {myRoleMeta.icon} {myRoleMeta.name}{' '}
                    <span className={`ww-faction-badge ${myRoleMeta.faction.toLowerCase()}`}>
                      {myRoleMeta.faction === 'Werewolf'
                        ? 'PHE SÓI'
                        : myRoleMeta.faction === 'Neutral'
                          ? 'PHE THỨ 3'
                          : 'PHE DÂN'}
                    </span>
                    {state.myLoverName && (
                      <span className="ww-lover-badge">💘 Cặp đôi: {state.myLoverName}</span>
                    )}
                  </h2>
                )}
              </div>
              <button
                type="button"
                className="ww-btn-ghost"
                onClick={() => setHideIdentity((v) => !v)}
              >
                {hideIdentity ? '👁️ Hiện vai' : '🙈 Ẩn vai'}
              </button>
            </div>

            {!hideIdentity && (
              <>
                <p className="ww-role-desc">{myRoleMeta.desc}</p>
                {state.myPrivateIntel.length > 0 && (
                  <div className="ww-intel-box">
                    <strong>🔍 Nhật ký mật của bạn:</strong>
                    {state.myPrivateIntel.map((line, i) => (
                      <div key={i} className="ww-intel-line">
                        {line}
                      </div>
                    ))}
                  </div>
                )}
              </>
            )}
          </section>
        )}

        {/* Announcements */}
        {state.lastNightAnnouncement && state.phase !== 'NightActions' && state.phase !== 'NightWitch' && (
          <div className="ww-announce-banner">{state.lastNightAnnouncement}</div>
        )}
        {state.lastDayAnnouncement && (
          <div className="ww-announce-banner day">{state.lastDayAnnouncement}</div>
        )}
        {errorMessage && <div className="ww-error-banner">⚠️ {errorMessage}</div>}

        {/* Phase Action Panel */}
        <section className="ww-action-panel">
          {state.phase === 'NightActions' && (
            <>
              <div className="ww-phase-title">🌙 BAN ĐÊM {state.dayNumber} — Cả làng nhắm mắt</div>
              {state.needsCupidAction && (
                <div className="ww-action-controls">
                  <p>
                    💘 <strong>Thần Tình Yêu:</strong> Hãy chạm chọn 2 người trên vòng tròn để ghép
                    đôi ({cupidPicks.length}/2).
                  </p>
                  <button
                    type="button"
                    className="ww-btn-primary"
                    disabled={cupidPicks.length !== 2}
                    onClick={() => void onCupidLink(cupidPicks[0], cupidPicks[1])}
                  >
                    💘 Ghép đôi 2 người đã chọn
                  </button>
                </div>
              )}

              {state.needsBodyguardAction && (
                <p className="ww-highlight">
                  🛡️ <strong>Bảo Vệ:</strong> Chạm vào 1 người bên dưới để bảo vệ đêm nay (không
                  chọn lại người đêm trước).
                </p>
              )}

              {state.needsSeerAction && (
                <p className="ww-highlight">
                  🔮 <strong>Tiên Tri:</strong> Chạm vào 1 người bên dưới để soi phe của họ!
                </p>
              )}

              {state.needsWolfSeerAction && (
                <p className="ww-highlight">
                  🔮🐺 <strong>Sói Tiên Tri:</strong> Chạm vào 1 người bên dưới để soi vai trò chính
                  xác trước khi cắn!
                </p>
              )}

              {state.needsWolfAction && !state.needsWolfSeerAction && (
                <div className="ww-action-controls">
                  <p className="ww-highlight">
                    🐺 <strong>Phe Sói:</strong> Chạm chọn{' '}
                    {state.wolvesBitesAllowedTonight >= 2 ? 'tối đa 2 nạn nhân (Sói Con báo thù!)' : '1 nạn nhân'}{' '}
                    bên dưới rồi bấm xác nhận cắn!
                  </p>
                  {state.canUseAlphaCurse && (
                    <label className="ww-curse-toggle">
                      <input
                        type="checkbox"
                        checked={useAlphaCurse}
                        onChange={(e) => setUseAlphaCurse(e.target.checked)}
                      />
                      <span>🩸 Dùng quyền Sói Nguyền (biến nạn nhân thành Ma Sói thay vì giết — 1 lần/ván)</span>
                    </label>
                  )}
                  <button
                    type="button"
                    className="ww-btn-danger"
                    disabled={!wolfPrimaryId}
                    onClick={() =>
                      wolfPrimaryId && void onWolfVoteBite(wolfPrimaryId, useAlphaCurse, wolfSecondId)
                    }
                  >
                    🐺 Xác nhận cắn{' '}
                    {wolfPrimaryId
                      ? state.players.find((p) => p.id === wolfPrimaryId)?.displayName
                      : '(chưa chọn)'}
                    {wolfSecondId
                      ? ` & ${state.players.find((p) => p.id === wolfSecondId)?.displayName}`
                      : ''}
                  </button>
                </div>
              )}

              {!state.needsCupidAction &&
                !state.needsBodyguardAction &&
                !state.needsSeerAction &&
                !state.needsWolfSeerAction &&
                !state.needsWolfAction && (
                  <p className="ww-wait-text">
                    🌙 Cả làng đang ngủ say... Đang chờ các vai chức năng hoàn tất hành động đêm.
                  </p>
                )}
            </>
          )}

          {state.phase === 'NightWitch' && (
            <>
              <div className="ww-phase-title">🧙‍♀️ BAN ĐÊM {state.dayNumber} — Phù Thủy thức dậy</div>
              {state.needsWitchAction ? (
                <div className="ww-action-controls">
                  {state.witchSeesVictimIds.length > 0 ? (
                    <p className="ww-highlight">
                      🩸 Đêm nay bị Sói cắn:{' '}
                      <strong>
                        {state.witchSeesVictimIds
                          .map((id) => state.players.find((p) => p.id === id)?.displayName ?? id)
                          .join(', ')}
                      </strong>
                    </p>
                  ) : (
                    <p>✨ Đêm nay không có ai bị Sói cắn (Bảo Vệ đã đỡ trúng hoặc Già Làng chặn).</p>
                  )}

                  <div className="ww-witch-row">
                    {state.witchCanHeal &&
                      state.witchSeesVictimIds.map((vid) => {
                        const vName = state.players.find((p) => p.id === vid)?.displayName ?? vid;
                        const active = witchHealId === vid;
                        return (
                          <button
                            key={vid}
                            type="button"
                            className={`ww-btn-heal${active ? ' active' : ''}`}
                            onClick={() => setWitchHealId(active ? null : vid)}
                          >
                            {active ? `✅ Sẽ cứu ${vName}` : `🧪 Dùng Bình Cứu cho ${vName}`}
                          </button>
                        );
                      })}

                    {state.witchCanPoison && (
                      <span className="ww-poison-hint">
                        {witchPoisonId
                          ? `☠️ Đang chọn đầu độc: ${state.players.find((p) => p.id === witchPoisonId)?.displayName} (bấm lại để bỏ)`
                          : '☠️ Còn Bình Độc: chạm 1 người bên dưới nếu muốn đầu độc'}
                      </span>
                    )}
                  </div>

                  <button
                    type="button"
                    className="ww-btn-primary"
                    onClick={() => void onWitchAct(witchHealId, witchPoisonId)}
                  >
                    ✅ Hoàn tất lượt Phù Thủy
                  </button>
                </div>
              ) : (
                <p className="ww-wait-text">🧙‍♀️ Đang chờ Phù Thủy quyết định...</p>
              )}
            </>
          )}

          {state.phase === 'HunterRevenge' && (
            <>
              <div className="ww-phase-title">🔫 THỢ SĂN RÚT SÚNG BẮN KÉO THEO!</div>
              {state.needsHunterAction ? (
                <p className="ww-highlight">
                  🔫 Bạn là Thợ Săn! Hãy bấm chọn <strong>1 người còn sống</strong> bên dưới để kéo
                  theo cùng chết!
                </p>
              ) : (
                <p className="ww-wait-text">⏳ Đang chờ Thợ Săn chọn mục tiêu bắn kéo theo...</p>
              )}
            </>
          )}

          {state.phase === 'DayDiscussion' && (
            <div className="ww-day-row">
              <div>
                <div className="ww-phase-title">☀️ NGÀY {state.dayNumber} — THẢO LUẬN</div>
                <p className="ww-wait-text">
                  Cả làng bật 🎙️ Mic hoặc 💬 Chat để suy luận tìm Ma Sói!
                </p>
              </div>
              {(isHost || state.myIsAlive) && (
                <button
                  type="button"
                  className="ww-btn-primary"
                  onClick={() => void onStartDayVoting()}
                >
                  ⚖️ Mở Bỏ Phiếu Treo Cổ
                </button>
              )}
            </div>
          )}

          {state.phase === 'DayVoting' && (
            <>
              <div className="ww-phase-title">⚖️ NGÀY {state.dayNumber} — BỎ PHIẾU TREO CỔ</div>
              {state.myIsAlive ? (
                !state.myHasVotedDay ? (
                  <div className="ww-day-row">
                    <p className="ww-highlight">
                      👇 Chạm chọn 1 người bên dưới để bỏ phiếu treo cổ, hoặc bỏ phiếu trắng:
                    </p>
                    <button
                      type="button"
                      className="ww-btn-ghost"
                      onClick={() => void onCastDayVote(null)}
                    >
                      ✋ Bỏ phiếu trắng (Skip)
                    </button>
                  </div>
                ) : (
                  <p className="ww-wait-text">
                    ✓ Bạn đã bỏ phiếu{' '}
                    <strong>
                      {state.myDayVoteTargetId
                        ? state.players.find((p) => p.id === state.myDayVoteTargetId)?.displayName
                        : 'Phiếu trắng'}
                    </strong>
                    . Đang chờ những người còn lại...
                  </p>
                )
              ) : (
                <p className="ww-wait-text">💀 Bạn đã chết — đang theo dõi làng bỏ phiếu...</p>
              )}
            </>
          )}

          {state.phase === 'GameOver' && (
            <div className="ww-gameover-box">
              <h2>{state.winSummary}</h2>
              {isHost && (
                <button type="button" className="ww-btn-primary" onClick={() => void onRestartGame()}>
                  🔄 Chơi ván Ma Sói mới (giữ bộ vai)
                </button>
              )}
            </div>
          )}
        </section>

        {/* Village Circle Grid */}
        <section className="ww-players-grid">
          {state.players.map((p) => {
            const isMe = p.id === state.viewerPlayerId;
            const revealedMeta = p.revealedRole ? WEREWOLF_ROLE_MAP[p.revealedRole] : null;
            const isSelected =
              cupidPicks.includes(p.id) ||
              wolfPrimaryId === p.id ||
              wolfSecondId === p.id ||
              witchPoisonId === p.id;
            const isLockedGuard =
              state.needsBodyguardAction && p.id === state.lastProtectedPlayerId;
            const clickable = hasAnyClickableAction && p.isAlive && !isLockedGuard;

            return (
              <button
                key={p.id}
                type="button"
                disabled={!clickable}
                onClick={() => handlePlayerCardClick(p.id)}
                className={[
                  'ww-player-card',
                  isMe ? 'is-me' : '',
                  !p.isAlive ? 'is-dead' : '',
                  clickable ? 'clickable' : '',
                  isSelected ? 'selected' : '',
                  p.isWolfTeammate ? 'wolf-ally' : '',
                ]
                  .filter(Boolean)
                  .join(' ')}
              >
                <div className="ww-card-head">
                  <span className="ww-card-name">
                    {!p.isAlive ? '💀 ' : p.isBot ? '🤖 ' : '👤 '}
                    {p.displayName}
                    {isMe ? ' (Bạn)' : ''}
                  </span>
                  {!p.isAlive && <span className="ww-dead-tag">Đã chết</span>}
                </div>

                <div className="ww-card-badges">
                  {p.isWolfTeammate && !hideIdentity && (
                    <span className="ww-badge wolf">🐺 Đồng đội Sói</span>
                  )}
                  {p.isMyLover && !hideIdentity && (
                    <span className="ww-badge lover">💘 Người yêu</span>
                  )}
                  {isLockedGuard && <span className="ww-badge muted">Đã bảo vệ đêm qua</span>}
                  {state.phase === 'DayVoting' && p.hasVotedDay && (
                    <span className="ww-badge voted">✓ Đã vote</span>
                  )}
                  {state.phase === 'DayVoting' && p.votesReceived > 0 && (
                    <span className="ww-badge tally">⚖️ {p.votesReceived} phiếu</span>
                  )}
                </div>

                {state.phase === 'GameOver' && revealedMeta && (
                  <div className={`ww-card-reveal ${revealedMeta.faction.toLowerCase()}`}>
                    {revealedMeta.icon} {revealedMeta.name}
                  </div>
                )}
              </button>
            );
          })}
        </section>

        {showLog && (
          <section className="ww-log-panel">
            <h3>📜 Nhật ký làng</h3>
            <div className="ww-log-list">
              {[...state.actionLog].reverse().map((line, i) => (
                <div key={i} className="ww-log-item">
                  {line}
                </div>
              ))}
            </div>
          </section>
        )}
      </main>

      {showRules && <RulesModal initialGame="werewolf" onClose={() => setShowRules(false)} />}
    </div>
  );
}

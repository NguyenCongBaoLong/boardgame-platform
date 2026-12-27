import { useEffect, useState } from 'react';
import { RulesModal } from './RulesModal';
import {
  AVALON_ROLE_META,
  getKnownTagLabel,
  type AvalonPlayerViewState,
  type AvalonRole,
} from '../types/avalon';
import '../avalon.css';

function getAvalonRoleArt(role: AvalonRole): string {
  switch (role) {
    case 'Merlin':
      return '/assets/avalon/merlin.webp';
    case 'Percival':
    case 'LoyalServant':
      return '/assets/avalon/knight.webp';
    case 'Assassin':
    case 'Oberon':
      return '/assets/avalon/assassin.svg';
    default:
      return '/assets/avalon/morgana.svg';
  }
}

interface AvalonTableProps {
  state: AvalonPlayerViewState;
  signalRConnected: boolean;
  errorMessage: string | null;
  onProposeTeam: (playerIds: string[]) => Promise<void>;
  onSubmitTeamVote: (approve: boolean) => Promise<void>;
  onSubmitQuestCard: (success: boolean) => Promise<void>;
  onAssassinate: (targetPlayerId: string) => Promise<void>;
  onUseLadyOfTheLake: (targetPlayerId: string) => Promise<void>;
  onRestartGame: () => Promise<void>;
  onLeaveRoom: () => void;
}

export function AvalonTable({
  state,
  signalRConnected,
  errorMessage,
  onProposeTeam,
  onSubmitTeamVote,
  onSubmitQuestCard,
  onAssassinate,
  onUseLadyOfTheLake,
  onRestartGame,
  onLeaveRoom,
}: AvalonTableProps) {
  const [selectedIds, setSelectedIds] = useState<string[]>([]);
  const [assassinTargetId, setAssassinTargetId] = useState<string | null>(null);
  const [ladyTargetId, setLadyTargetId] = useState<string | null>(null);
  const [hideIdentity, setHideIdentity] = useState(false);
  const [showRules, setShowRules] = useState(false);
  const [showLog, setShowLog] = useState(false);

  const me = state.players.find((p) => p.id === state.viewerPlayerId);
  const isHost = Boolean(me?.isHost);
  const isLeader = state.leaderPlayerId === state.viewerPlayerId;
  const currentQuest = state.quests[state.currentQuestIndex];
  const roleMeta = state.myRole ? AVALON_ROLE_META[state.myRole] : null;

  // Reset local selections whenever phase or quest changes
  useEffect(() => {
    setSelectedIds([]);
    setAssassinTargetId(null);
    setLadyTargetId(null);
  }, [state.phase, state.currentQuestIndex, state.leaderIndex]);

  const toggleSelectMember = (pid: string) => {
    if (state.phase === 'TeamBuilding' && isLeader && currentQuest) {
      setSelectedIds((prev) => {
        if (prev.includes(pid)) return prev.filter((id) => id !== pid);
        if (prev.length >= currentQuest.requiredTeamSize) return prev;
        return [...prev, pid];
      });
      return;
    }

    if (state.phase === 'LadyOfTheLake' && state.canUseLadyOfTheLake) {
      const target = state.players.find((p) => p.id === pid);
      if (!target || pid === state.viewerPlayerId || target.wasLadyHolder) return;
      setLadyTargetId((prev) => (prev === pid ? null : pid));
      return;
    }

    if (state.phase === 'Assassination' && state.canAssassinate) {
      const target = state.players.find((p) => p.id === pid);
      if (!target) return;
      // Don't allow selecting known Evil teammates or self
      if (pid === state.viewerPlayerId) return;
      if (target.knownTag === 'EvilTeammate') return;
      setAssassinTargetId((prev) => (prev === pid ? null : pid));
    }
  };

  const leaderName =
    state.players.find((p) => p.id === state.leaderPlayerId)?.displayName ?? 'Đội trưởng';

  return (
    <div className="av-screen">
      {/* Top Bar */}
      <header className="av-topbar">
        <div className="av-topbar-left">
          <span className="av-brand">🏰 AVALON</span>
          <span className="av-room-pill">Phòng: {state.roomCode}</span>
          <span className={`av-conn-pill${signalRConnected ? ' ok' : ''}`}>
            {signalRConnected ? '● Live' : '○ Mất kết nối'}
          </span>
        </div>
        <div className="av-topbar-right">
          <button type="button" className="av-btn-ghost" onClick={() => setShowLog((v) => !v)}>
            📜 Nhật ký ({state.actionLog.length})
          </button>
          <button type="button" className="av-btn-ghost" onClick={() => setShowRules(true)}>
            📖 Luật
          </button>
          <button type="button" className="av-btn-ghost danger" onClick={onLeaveRoom}>
            🚪 Thoát
          </button>
        </div>
      </header>

      <main className="av-main">
        {/* Quest Track & Rejection Track */}
        <section className="av-board-strip">
          <div className="av-quests-row">
            {state.quests.map((q, idx) => {
              const isCurrent = idx === state.currentQuestIndex && state.phase !== 'GameOver';
              return (
                <div
                  key={q.questNumber}
                  className={`av-quest-medal ${q.outcome.toLowerCase()}${isCurrent ? ' current' : ''}`}
                >
                  <div className="av-quest-num">NV {q.questNumber}</div>
                  <div className="av-quest-size">
                    {q.outcome === 'Succeeded'
                      ? '🏆'
                      : q.outcome === 'Failed'
                        ? '💥'
                        : `${q.requiredTeamSize} người`}
                  </div>
                  {q.outcome !== 'Pending' ? (
                    <div className="av-quest-votes">
                      ✅{q.successVotes} / 💀{q.failVotes}
                    </div>
                  ) : q.requiredFails >= 2 ? (
                    <div className="av-quest-twofail">Cần 2 💀</div>
                  ) : (
                    <div className="av-quest-sub">1 💀 là thua</div>
                  )}
                </div>
              );
            })}
          </div>

          <div className="av-tracks-meta">
            <div className="av-score-pills">
              <span className="av-score good">🛡️ Phe Thiện: {state.goodScore}/3</span>
              <span className="av-score evil">😈 Phe Ác: {state.evilScore}/3</span>
              {state.lastVoteRound && (
                <span className="av-room-pill">
                  🗳️ Phiếu gần nhất: ✅ {state.lastVoteRound.approveCount} / ❌{' '}
                  {state.lastVoteRound.rejectCount} (Ẩn danh)
                </span>
              )}
            </div>
            <div className="av-reject-track">
              <span>Từ chối liên tiếp:</span>
              {[1, 2, 3, 4, 5].map((n) => (
                <span
                  key={n}
                  className={`av-reject-dot${n <= state.rejectedProposalsCount ? ' filled' : ''}${n === 5 ? ' skull' : ''}`}
                >
                  {n === 5 ? '💀' : n}
                </span>
              ))}
            </div>
          </div>
        </section>

        {/* Secret Identity Card */}
        {roleMeta && (
          <section className={`av-identity-card ${roleMeta.alignment.toLowerCase()}`}>
            <div className="av-identity-top">
              <div className="av-identity-lead">
                {!hideIdentity && state.myRole ? (
                  <div className={`av-role-portrait ${roleMeta.alignment.toLowerCase()}`}>
                    <img src={getAvalonRoleArt(state.myRole)} alt={roleMeta.name} />
                  </div>
                ) : (
                  <div className="av-role-portrait locked" aria-hidden="true">🔒</div>
                )}
                <div>
                  <span className="av-identity-eyebrow">VAI TRÒ BÍ MẬT CỦA BẠN</span>
                  {hideIdentity ? (
                    <h2 className="av-identity-hidden">🔒 Đang ẩn vai trò (bấm Hiện để xem)</h2>
                  ) : (
                    <h2>
                      {roleMeta.icon} {roleMeta.name}{' '}
                      <span className={`av-align-badge ${roleMeta.alignment.toLowerCase()}`}>
                        {roleMeta.alignment === 'Good' ? 'PHE THIỆN' : 'PHE ÁC'}
                      </span>
                    </h2>
                  )}
                </div>
              </div>
              <button
                type="button"
                className="av-btn-ghost"
                onClick={() => setHideIdentity((v) => !v)}
              >
                {hideIdentity ? '👁️ Hiện vai' : '🙈 Ẩn vai'}
              </button>
            </div>

            {!hideIdentity && (
              <>
                <p className="av-identity-desc">{roleMeta.desc}</p>
                {state.knownIntel.length > 0 && (
                  <div className="av-intel-row">
                    <strong>🔍 Tầm nhìn ban đêm:</strong>
                    {state.knownIntel.map((intel) => {
                      const lbl = getKnownTagLabel(intel.tag);
                      return (
                        <span key={intel.playerId} className={`av-intel-chip ${lbl.tone}`}>
                          {intel.displayName} — {lbl.text}
                        </span>
                      );
                    })}
                  </div>
                )}
              </>
            )}
          </section>
        )}

        {errorMessage && <div className="av-error-banner">⚠️ {errorMessage}</div>}

        {/* Prominent Anonymous Vote Result Banner */}
        {state.lastVoteRound && state.phase !== 'TeamVoting' && (
          <div
            className={`av-last-vote-banner ${state.lastVoteRound.approved ? 'approved' : 'rejected'}`}
          >
            <div className="av-last-vote-left">
              <strong>
                🗳️ Kết quả bỏ phiếu lập đội (NV {state.lastVoteRound.questNumber} • Lần{' '}
                {state.lastVoteRound.proposalNumber} • Ẩn danh):
              </strong>{' '}
              <span className="av-vote-count yes">
                ✅ {state.lastVoteRound.approveCount} Đồng ý
              </span>{' '}
              /{' '}
              <span className="av-vote-count no">
                ❌ {state.lastVoteRound.rejectCount} Phản đối
              </span>
            </div>
            <span className="av-last-vote-verdict">
              {state.lastVoteRound.approved ? '✅ ĐỘI ĐƯỢC THÔNG QUA' : '❌ ĐỘI BỊ TỪ CHỐI'}
            </span>
          </div>
        )}

        {/* Phase Action Banner */}
        <section className="av-action-panel">
          {state.phase === 'TeamBuilding' && currentQuest && (
            <>
              <div className="av-phase-title">
                👑 Giai đoạn 1: Chọn đội Nhiệm vụ {currentQuest.questNumber} (cần{' '}
                <strong>{currentQuest.requiredTeamSize}</strong> người)
              </div>
              {isLeader ? (
                <div className="av-action-controls">
                  <p>
                    Bạn là <strong>Đội trưởng</strong>! Hãy bấm chọn đúng{' '}
                    <strong>{currentQuest.requiredTeamSize}</strong> hiệp sĩ ở danh sách bên dưới (đã
                    chọn {selectedIds.length}/{currentQuest.requiredTeamSize}).
                  </p>
                  <button
                    type="button"
                    className="av-btn-primary"
                    disabled={selectedIds.length !== currentQuest.requiredTeamSize}
                    onClick={() => void onProposeTeam(selectedIds)}
                  >
                    ⚔️ Đề cử đội ({selectedIds.length}/{currentQuest.requiredTeamSize})
                  </button>
                </div>
              ) : (
                <p className="av-phase-wait">
                  ⏳ Đang chờ Đội trưởng <strong>{leaderName}</strong> chọn{' '}
                  {currentQuest.requiredTeamSize} thành viên đi làm nhiệm vụ...
                </p>
              )}
            </>
          )}

          {state.phase === 'TeamVoting' && currentQuest && (
            <>
              <div className="av-phase-title">
                🗳️ Giai đoạn 2: Bỏ phiếu duyệt đội Nhiệm vụ {currentQuest.questNumber}
              </div>
              <p>
                Đội trưởng <strong>{leaderName}</strong> đề cử:{' '}
                <strong>
                  {state.proposedTeamIds
                    .map((id) => state.players.find((p) => p.id === id)?.displayName ?? id)
                    .join(', ')}
                </strong>
              </p>
              {!state.myHasVoted ? (
                <div className="av-vote-buttons">
                  <button
                    type="button"
                    className="av-btn-approve"
                    onClick={() => void onSubmitTeamVote(true)}
                  >
                    ✅ ĐỒNG Ý (Approve)
                  </button>
                  <button
                    type="button"
                    className="av-btn-reject"
                    onClick={() => void onSubmitTeamVote(false)}
                  >
                    ❌ PHẢN ĐỐI (Reject)
                  </button>
                </div>
              ) : (
                <p className="av-phase-wait">
                  ✓ Bạn đã bỏ phiếu{' '}
                  <strong>{state.myVote ? '✅ ĐỒNG Ý' : '❌ PHẢN ĐỐI'}</strong>. Đang chờ những
                  người còn lại...
                </p>
              )}
            </>
          )}

          {state.phase === 'QuestExecution' && currentQuest && (
            <>
              <div className="av-phase-title">
                ⚔️ Giai đoạn 3: Thực hiện Nhiệm vụ {currentQuest.questNumber}
                {currentQuest.requiredFails >= 2 && ' (Cần 2 lá Phá hoại để thất bại)'}
              </div>
              {state.myOnMission ? (
                !state.myHasSubmittedQuestCard ? (
                  <div className="av-vote-buttons">
                    <button
                      type="button"
                      className="av-btn-approve"
                      onClick={() => void onSubmitQuestCard(true)}
                    >
                      🏆 THÀNH CÔNG (Success)
                    </button>
                    {state.canPlayFail ? (
                      <button
                        type="button"
                        className="av-btn-reject"
                        onClick={() => void onSubmitQuestCard(false)}
                      >
                        💀 PHÁ HOẠI (Fail)
                      </button>
                    ) : (
                      <span className="av-good-only-note">
                        🛡️ Phe Thiện chỉ được nộp thẻ Thành Công
                      </span>
                    )}
                  </div>
                ) : (
                  <p className="av-phase-wait">
                    ✓ Bạn đã nộp thẻ nhiệm vụ bí mật. Đang chờ các thành viên khác trong đội...
                  </p>
                )
              ) : (
                <p className="av-phase-wait">
                  ⏳ Đội nhiệm vụ đang bí mật bỏ phiếu Thành công / Phá hoại...
                </p>
              )}
            </>
          )}

          {state.phase === 'LadyOfTheLake' && (
            <>
              <div className="av-phase-title">
                🌊 QUÝ BÀ HỒ NƯỚC (LADY OF THE LAKE) — SOI PHE BÍ MẬT!
              </div>
              {state.canUseLadyOfTheLake ? (
                <div className="av-action-controls">
                  <p>
                    Bạn đang giữ token <strong>🌊 Quý Bà Hồ Nước</strong>! Hãy chọn 1 người chơi
                    chưa từng giữ token ở bên dưới để <strong>soi bí mật phe Thiện / phe Ác</strong> của họ:
                  </p>
                  <button
                    type="button"
                    className="av-btn-gold"
                    disabled={!ladyTargetId}
                    onClick={() => ladyTargetId && void onUseLadyOfTheLake(ladyTargetId)}
                  >
                    🌊 Soi phe{' '}
                    {ladyTargetId
                      ? state.players.find((p) => p.id === ladyTargetId)?.displayName
                      : '(chưa chọn)'}
                  </button>
                </div>
              ) : (
                <p className="av-phase-wait">
                  ⏳ Đang chờ{' '}
                  <strong>
                    {state.players.find((p) => p.id === state.ladyHolderPlayerId)?.displayName ??
                      '...'}
                  </strong>{' '}
                  dùng 🌊 Quý Bà Hồ Nước để soi phe bí mật 1 người chơi...
                </p>
              )}
            </>
          )}

          {state.phase === 'Assassination' && (
            <>
              <div className="av-phase-title">
                🗡️ GIAI ĐOẠN ÁM SÁT — CƠ HỘI LẬT KÈO CỦA PHE ÁC!
              </div>
              {state.canAssassinate ? (
                <div className="av-action-controls">
                  <p>
                    Bạn là <strong>Sát Thủ (Assassin)</strong>! Hãy chọn 1 người phe Thiện mà bạn
                    nghi là <strong>Merlin</strong> ở bên dưới rồi bấm Ám Sát!
                  </p>
                  <button
                    type="button"
                    className="av-btn-reject"
                    disabled={!assassinTargetId}
                    onClick={() => assassinTargetId && void onAssassinate(assassinTargetId)}
                  >
                    🗡️ Ám sát{' '}
                    {assassinTargetId
                      ? state.players.find((p) => p.id === assassinTargetId)?.displayName
                      : '(chưa chọn)'}
                  </button>
                </div>
              ) : (
                <p className="av-phase-wait">
                  ⏳ Phe Thiện đã đạt 3 nhiệm vụ! Đang chờ <strong>Sát Thủ</strong> chỉ định mục
                  tiêu ám sát Merlin...
                </p>
              )}
            </>
          )}

          {state.phase === 'GameOver' && (
            <div className={`av-gameover-box ${state.winningAlignment?.toLowerCase() ?? ''}`}>
              <h2>
                {state.winningAlignment === 'Good'
                  ? '🏆 PHE THIỆN CHIẾN THẮNG!'
                  : '😈 PHE ÁC CHIẾN THẮNG!'}
              </h2>
              <p>{state.winReason}</p>
              {isHost && (
                <button
                  type="button"
                  className="av-btn-gold"
                  onClick={() => void onRestartGame()}
                >
                  🔄 Chơi ván Avalon mới
                </button>
              )}
            </div>
          )}
        </section>

        {/* Round Table Players Grid */}
        <section className="av-players-grid">
          {state.players.map((p) => {
            const isSelectedForTeam = selectedIds.includes(p.id);
            const isSelectedForKill = assassinTargetId === p.id;
            const isSelectedForLady = ladyTargetId === p.id;
            const isClickable =
              (state.phase === 'TeamBuilding' && isLeader) ||
              (state.phase === 'LadyOfTheLake' &&
                state.canUseLadyOfTheLake &&
                p.id !== state.viewerPlayerId &&
                !p.wasLadyHolder) ||
              (state.phase === 'Assassination' &&
                state.canAssassinate &&
                p.id !== state.viewerPlayerId &&
                p.knownTag !== 'EvilTeammate');

            const revealedMeta = p.revealedRole ? AVALON_ROLE_META[p.revealedRole] : null;
            const knownLbl =
              !hideIdentity && p.knownTag && state.phase !== 'GameOver'
                ? getKnownTagLabel(p.knownTag)
                : null;

            return (
              <button
                key={p.id}
                type="button"
                disabled={!isClickable}
                onClick={() => toggleSelectMember(p.id)}
                className={[
                  'av-player-card',
                  p.id === state.viewerPlayerId ? 'is-me' : '',
                  p.isLeader ? 'is-leader' : '',
                  p.isOnProposedTeam || isSelectedForTeam ? 'on-team' : '',
                  isSelectedForKill ? 'kill-target' : '',
                  state.assassinatedPlayerId === p.id ? 'assassinated' : '',
                  isClickable ? 'clickable' : '',
                  state.phase === 'GameOver' && p.revealedAlignment
                    ? `reveal-${p.revealedAlignment.toLowerCase()}`
                    : '',
                ]
                  .filter(Boolean)
                  .join(' ')}
              >
                <div className="av-player-head">
                  <span className="av-player-name">
                    {p.isLeader && <span title="Đội trưởng">👑 </span>}
                    {p.isBot ? '🤖 ' : ''}
                    {p.displayName}
                    {p.id === state.viewerPlayerId ? ' (Bạn)' : ''}
                  </span>
                  {!p.isConnected && !p.isBot && <span className="av-offline-tag">Mất mạng</span>}
                </div>

                <div className="av-player-badges">
                  {(p.isOnProposedTeam || isSelectedForTeam) && (
                    <span className="av-badge team">⚔️ Trong đội</span>
                  )}
                  {p.hasLadyToken && <span className="av-badge voted">🌊 Quý Bà Hồ Nước</span>}
                  {p.wasLadyHolder && !p.hasLadyToken && (
                    <span className="av-badge">✓ Đã từng giữ Hồ Nước</span>
                  )}
                  {isSelectedForLady && <span className="av-badge team">🔍 Chọn soi</span>}
                  {isSelectedForKill && <span className="av-badge kill">🎯 Mục tiêu</span>}
                  {state.assassinatedPlayerId === p.id && (
                    <span className="av-badge kill">🗡️ Bị ám sát</span>
                  )}

                  {state.phase === 'TeamVoting' && p.hasVoted && (
                    <span className="av-badge voted">✓ Đã bỏ phiếu (ẩn)</span>
                  )}
                  {state.phase === 'QuestExecution' && p.hasSubmittedQuestCard && (
                    <span className="av-badge voted">📩 Đã nộp thẻ</span>
                  )}
                </div>

                {knownLbl && (
                  <div className={`av-card-intel ${knownLbl.tone}`}>{knownLbl.text}</div>
                )}

                {state.phase === 'GameOver' && revealedMeta && (
                  <div className={`av-card-reveal ${revealedMeta.alignment.toLowerCase()}`}>
                    {revealedMeta.icon} {revealedMeta.name}
                  </div>
                )}
              </button>
            );
          })}
        </section>

        {/* Action Log Drawer */}
        {showLog && (
          <section className="av-log-panel">
            <h3>📜 Nhật ký ván đấu</h3>
            <div className="av-log-list">
              {[...state.actionLog].reverse().map((line, i) => (
                <div key={i} className="av-log-item">
                  {line}
                </div>
              ))}
            </div>
          </section>
        )}
      </main>

      {showRules && <RulesModal initialGame="avalon" onClose={() => setShowRules(false)} />}
    </div>
  );
}

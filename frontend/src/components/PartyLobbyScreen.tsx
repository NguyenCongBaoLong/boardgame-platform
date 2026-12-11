import { useState } from 'react';
import { GAME_CATALOG, type PartyRoomViewDto } from '../services/partyApi';
import type { GameKind } from '../services/roomApi';
import { RulesModal } from './RulesModal';
import '../party.css';

interface PartyLobbyScreenProps {
  party: PartyRoomViewDto;
  connected: boolean;
  errorMessage: string | null;
  onSelectGame: (game: GameKind) => Promise<void>;
  onToggleExpansion: (expansionId: string) => Promise<void>;
  onAddBot: () => Promise<void>;
  onRemoveBot: (botId: string) => Promise<void>;
  onStartGame: () => Promise<void>;
  onLeaveParty: () => void;
}

export function PartyLobbyScreen({
  party,
  connected,
  errorMessage,
  onSelectGame,
  onToggleExpansion,
  onAddBot,
  onRemoveBot,
  onStartGame,
  onLeaveParty,
}: PartyLobbyScreenProps) {
  const [copied, setCopied] = useState(false);
  const [showRules, setShowRules] = useState(false);

  const selectedMeta =
    GAME_CATALOG.find((g) => g.id === party.selectedGame) ?? GAME_CATALOG[0];
  const memberCount = party.members.length;
  const isCountValid =
    memberCount >= selectedMeta.minPlayers && memberCount <= selectedMeta.maxPlayers;
  const canAddBot = party.isHost && memberCount < selectedMeta.maxPlayers;

  const handleCopyCode = async () => {
    try {
      await navigator.clipboard.writeText(party.roomCode);
      setCopied(true);
      window.setTimeout(() => setCopied(false), 1800);
    } catch {
      // Ignore clipboard failure
    }
  };

  return (
    <div className="pt-screen">
      <div className="pt-shell">
        {/* Top Bar */}
        <header className="pt-header">
          <div className="pt-header-left">
            <div className="pt-eyebrow">SẢNH PHÒNG CHUNG · BOARD GAME PLATFORM</div>
            <div className="pt-code-row">
              <span className="pt-code-label">Mã phòng:</span>
              <strong className="pt-code-badge">{party.roomCode}</strong>
              <button
                type="button"
                className="pt-btn-gold"
                onClick={() => void handleCopyCode()}
              >
                {copied ? '✅ Đã sao chép' : '📋 Sao chép mã'}
              </button>
            </div>
          </div>

          <div className="pt-header-right">
            <span className={`pt-conn-pill${connected ? ' ok' : ''}`}>
              {connected ? '● Đã kết nối' : '○ Đang nối...'}
            </span>
            <button type="button" className="pt-btn-ghost" onClick={() => setShowRules(true)}>
              📖 Luật {selectedMeta.name}
            </button>
            <button type="button" className="pt-btn-ghost danger" onClick={onLeaveParty}>
              🚪 Rời phòng
            </button>
          </div>
        </header>

        {errorMessage && <div className="pt-error-banner">⚠️ {errorMessage}</div>}

        <div className="pt-grid">
          {/* Left Column: Players & Bot Setup */}
          <aside className="pt-members-panel">
            <div className="pt-panel-head">
              <h2>
                👥 Thành viên ({memberCount}/{selectedMeta.maxPlayers})
              </h2>
              {party.isHost && (
                <button
                  type="button"
                  className="pt-btn-ghost"
                  disabled={!canAddBot}
                  onClick={() => void onAddBot()}
                >
                  🤖 + Thêm Máy
                </button>
              )}
            </div>

            <div className="pt-member-list">
              {party.members.map((m, idx) => (
                <div
                  key={m.id}
                  className={`pt-member-row${m.id === party.viewerMemberId ? ' is-me' : ''}`}
                >
                  <span className="pt-member-idx">#{idx + 1}</span>
                  <span className="pt-member-name">
                    {m.isBot ? '🤖 ' : m.isHost ? '👑 ' : '👤 '}
                    {m.displayName}
                    {m.id === party.viewerMemberId ? ' (Bạn)' : ''}
                  </span>
                  {!m.isConnected && !m.isBot && (
                    <span className="pt-offline-tag">Mất mạng</span>
                  )}
                  {party.isHost && m.isBot && (
                    <button
                      type="button"
                      className="pt-remove-bot"
                      onClick={() => void onRemoveBot(m.id)}
                      title="Xoá máy"
                    >
                      ✕
                    </button>
                  )}
                </div>
              ))}
            </div>

            <div className="pt-share-tip">
              💡 Gửi mã <strong>{party.roomCode}</strong> cho bạn bè — họ chỉ cần nhập mã là vào
              thẳng sảnh này! Bạn cũng có thể bật <strong>🎙️ Mic</strong> ở góc dưới phải để nói
              chuyện ngay từ bây giờ.
            </div>
          </aside>

          {/* Right Column: Game Picker + Expansions/Settings + Start */}
          <section className="pt-config-panel">
            <div className="pt-panel-head">
              <h2>
                🎮 Chọn trò chơi{' '}
                {!party.isHost && <small className="pt-host-only">(Chủ phòng đang chọn)</small>}
              </h2>
            </div>

            <div className="pt-games-grid">
              {GAME_CATALOG.map((g) => {
                const isSelected = g.id === party.selectedGame;
                return (
                  <button
                    key={g.id}
                    type="button"
                    disabled={!party.isHost}
                    className={`pt-game-tile${isSelected ? ' is-selected' : ''}`}
                    onClick={() => void onSelectGame(g.id)}
                  >
                    <div className="pt-game-tile-top">
                      <span className="pt-game-icon">{g.icon}</span>
                      <span className="pt-game-cap">
                        {g.minPlayers}–{g.maxPlayers} người
                      </span>
                    </div>
                    <strong className="pt-game-name">{g.name}</strong>
                    <span className="pt-game-tag">{g.tagline}</span>
                  </button>
                );
              })}
            </div>

            {/* Expansions & Game Options */}
            <div className="pt-expansions-box">
              <div className="pt-exp-head">
                <h3>
                  🧩 Thiết lập &amp; Phiên bản mở rộng — {selectedMeta.icon} {selectedMeta.name}
                </h3>
              </div>
              <div className="pt-exp-list">
                {selectedMeta.expansions.map((exp, idx) => {
                  const isBase = idx === 0;
                  const isChecked = isBase || party.enabledExpansions.includes(exp.id);
                  return (
                    <label
                      key={exp.id}
                      className={`pt-exp-item${exp.comingSoon ? ' coming-soon' : ''}${isChecked ? ' active' : ''}`}
                    >
                      <input
                        type="checkbox"
                        checked={isChecked}
                        disabled={isBase || Boolean(exp.comingSoon) || !party.isHost}
                        onChange={() => void onToggleExpansion(exp.id)}
                      />
                      <div className="pt-exp-info">
                        <strong>
                          {exp.name}
                          {exp.comingSoon && (
                            <span className="pt-soon-badge">Sắp phát triển</span>
                          )}
                        </strong>
                        <small>{exp.desc}</small>
                      </div>
                    </label>
                  );
                })}
              </div>
            </div>

            {/* Start Bar */}
            <footer className="pt-start-footer">
              {party.isHost ? (
                <button
                  type="button"
                  className="pt-btn-start"
                  disabled={!isCountValid}
                  onClick={() => void onStartGame()}
                >
                  {isCountValid
                    ? `🚀 Bắt đầu ${selectedMeta.icon} ${selectedMeta.name} (${memberCount} người)`
                    : memberCount < selectedMeta.minPlayers
                      ? `Cần thêm ${selectedMeta.minPlayers - memberCount} người nữa (hoặc bấm + Thêm Máy)`
                      : `${selectedMeta.name} tối đa ${selectedMeta.maxPlayers} người — hãy bớt ${memberCount - selectedMeta.maxPlayers} máy`}
                </button>
              ) : (
                <div className="pt-wait-host">
                  ⏳ Đang chờ chủ phòng bắt đầu{' '}
                  <strong>
                    {selectedMeta.icon} {selectedMeta.name}
                  </strong>
                  ...
                </div>
              )}
            </footer>
          </section>
        </div>
      </div>

      {showRules && (
        <RulesModal initialGame={party.selectedGame} onClose={() => setShowRules(false)} />
      )}
    </div>
  );
}

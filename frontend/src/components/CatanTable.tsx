import { useState, type CSSProperties } from 'react';
import {
  CATAN_RES_META,
  CATAN_TRADE_RES,
  type CatanDevCardKind,
  type CatanPlayerViewState,
  type CatanResource,
} from '../types/catan';
import { RulesModal } from './RulesModal';
import '../catan.css';

interface CatanTableProps {
  state: CatanPlayerViewState;
  signalRConnected: boolean;
  errorMessage: string | null;
  onPlaceSettlement: (vertexId: number) => Promise<void>;
  onPlaceRoad: (edgeId: number) => Promise<void>;
  onUpgradeCity: (vertexId: number) => Promise<void>;
  onRollDice: () => Promise<void>;
  onMoveRobber: (hexId: number) => Promise<void>;
  onBankTrade: (give: CatanResource, receive: CatanResource) => Promise<void>;
  onOfferTrade: (toPlayerId: string, give: CatanResource, giveAmt: number, want: CatanResource, wantAmt: number) => Promise<void>;
  onAcceptTrade: (tradeId: string) => Promise<void>;
  onRejectTrade: (tradeId: string) => Promise<void>;
  onBuyDevCard: () => Promise<void>;
  onPlayDevCard: (kind: CatanDevCardKind, chosenRes?: CatanResource | null) => Promise<void>;
  onEndTurn: () => Promise<void>;
  onRestartGame: () => Promise<void>;
  onLeaveRoom: () => void;
}

type BuildMode = 'none' | 'road' | 'settlement' | 'city';

const DIE_PIPS: Record<number, number[]> = {
  1: [4],
  2: [2, 6],
  3: [2, 4, 6],
  4: [0, 2, 6, 8],
  5: [0, 2, 4, 6, 8],
  6: [0, 2, 3, 5, 6, 8],
};

function DieFace({ value }: { value: number }) {
  const pips = DIE_PIPS[value] ?? [];
  return (
    <div className={`ct-die${value === 0 ? ' empty' : ''}`} aria-label={value > 0 ? `Xúc xắc ${value}` : 'Chưa đổ'}>
      {value === 0 ? (
        <span className="ct-die-q">?</span>
      ) : (
        Array.from({ length: 9 }).map((_, idx) => (
          <span key={idx} className={`ct-pip${pips.includes(idx) ? ' on' : ''}${value === 1 ? ' red' : ''}`} />
        ))
      )}
    </div>
  );
}

const CATAN_RES_ART: Record<CatanResource, string> = {
  Wood: '/assets/catan/wood.webp',
  Brick: '/assets/catan/brick.webp',
  Sheep: '/assets/catan/sheep.webp',
  Wheat: '/assets/catan/wheat.webp',
  Ore: '/assets/catan/ore.svg',
  Desert: '/assets/catan/desert.svg',
};

const CATAN_ALL_RES: CatanResource[] = ['Wood', 'Brick', 'Sheep', 'Wheat', 'Ore', 'Desert'];

function pipDots(token: number): number {
  switch (token) {
    case 6:
    case 8:
      return 5;
    case 5:
    case 9:
      return 4;
    case 4:
    case 10:
      return 3;
    case 3:
    case 11:
      return 2;
    case 2:
    case 12:
      return 1;
    default:
      return 0;
  }
}

const DEV_CARD_META: Record<CatanDevCardKind, { icon: string; title: string; desc: string; needsRes: boolean }> = {
  Knight: { icon: '⚔️', title: 'Hiệp Sĩ', desc: 'Dời Kẻ Cướp & cướp 1 lá (+1 Quân đội)', needsRes: false },
  YearOfPlenty: { icon: '🌾', title: 'Mùa Bội Thu', desc: 'Nhận ngay +2 tài nguyên tùy chọn', needsRes: true },
  Monopoly: { icon: '💰', title: 'Độc Quyền', desc: 'Gom toàn bộ 1 loại tài nguyên cả bàn', needsRes: true },
  VictoryPoint: { icon: '⭐', title: 'Điểm Chiến Thắng', desc: '+1 điểm bí mật', needsRes: false },
};

function hexPoints(cx: number, cy: number, size = 55): string {
  const pts: string[] = [];
  for (let i = 0; i < 6; i++) {
    const angle = (Math.PI / 180) * (60 * i - 30);
    pts.push(`${(cx + size * Math.cos(angle)).toFixed(1)},${(cy + size * Math.sin(angle)).toFixed(1)}`);
  }
  return pts.join(' ');
}

export function CatanTable({
  state,
  signalRConnected,
  errorMessage,
  onPlaceSettlement,
  onPlaceRoad,
  onUpgradeCity,
  onRollDice,
  onMoveRobber,
  onBankTrade,
  onOfferTrade,
  onAcceptTrade,
  onRejectTrade,
  onBuyDevCard,
  onPlayDevCard,
  onEndTurn,
  onRestartGame,
  onLeaveRoom,
}: CatanTableProps) {
  const [buildMode, setBuildMode] = useState<BuildMode>('none');
  const [tradeGive, setTradeGive] = useState<CatanResource>('Wood');
  const [tradeGet, setTradeGet] = useState<CatanResource>('Brick');
  const [tradeTargetId, setTradeTargetId] = useState<string>('');
  const [tradeGiveAmt, setTradeGiveAmt] = useState<number>(1);
  const [tradeWantAmt, setTradeWantAmt] = useState<number>(1);
  const [showTrade, setShowTrade] = useState(false);
  const [pendingDevPick, setPendingDevPick] = useState<CatanDevCardKind | null>(null);
  const [showRules, setShowRules] = useState(false);
  const [showLog, setShowLog] = useState(false);

  const me = state.players.find((p) => p.id === state.viewerPlayerId);
  const isHost = Boolean(me?.isHost);
  const colorById = new Map(state.players.map((p) => [p.id, p.color]));
  const totalMyResources = CATAN_TRADE_RES.reduce((acc, r) => acc + (state.myResources[r] ?? 0), 0);
  const diceSum = state.lastDie1 + state.lastDie2;
  const lastDiceLog = [...state.actionLog].reverse().find((line) => line.startsWith('🎲'));

  const effectiveMode: BuildMode =
    state.isMyTurn && state.phase === 'SetupSettlement'
      ? 'settlement'
      : state.isMyTurn && state.phase === 'SetupRoad'
        ? 'road'
        : state.isMyTurn && state.phase === 'MainTurn'
          ? buildMode
          : 'none';

  return (
    <div className="ct-screen">
      <header className="ct-topbar">
        <div className="ct-top-left">
          <span className="ct-brand">🏝️ CATAN</span>
          <span className="ct-pill">Phòng: {state.roomCode}</span>
          <span className="ct-pill">Vòng {state.turnNumber}</span>
          {state.lastDie1 > 0 && (
            <span className="ct-pill dice">🎲 {state.lastDie1}+{state.lastDie2} = {state.lastDie1 + state.lastDie2}</span>
          )}
          <span className={`ct-pill${signalRConnected ? ' ok' : ''}`}>{signalRConnected ? '● Live' : '○ Mất nối'}</span>
        </div>
        <div className="ct-top-right">
          <button type="button" className="ct-btn-ghost" onClick={() => setShowLog((v) => !v)}>📜 Nhật ký</button>
          <button type="button" className="ct-btn-ghost" onClick={() => setShowRules(true)}>📖 Luật</button>
          <button type="button" className="ct-btn-ghost danger" onClick={onLeaveRoom}>🚪 Thoát</button>
        </div>
      </header>

      <main className="ct-main">
        {/* Players Strip */}
        <section className="ct-players-row">
          {state.players.map((p) => (
            <div key={p.id} className={`ct-player-card${p.isCurrentTurn ? ' active' : ''}`} style={{ borderColor: p.color }}>
              <div className="ct-p-head">
                <span className="ct-color-dot" style={{ background: p.color }} />
                <strong>{p.isBot ? '🤖 ' : ''}{p.displayName}{p.id === state.viewerPlayerId ? ' (Bạn)' : ''}</strong>
                <span className="ct-vp">⭐ {p.id === state.viewerPlayerId ? state.myTotalVp : p.publicVp}/10</span>
              </div>
              <div className="ct-p-meta">
                <span>🃏 {p.totalResources} TN</span>
                <span>⚔️ {p.knightsPlayed}</span>
                {p.hasLongestRoad && <span>🛣️ +2đ</span>}
                {p.hasLargestArmy && <span>🛡️ +2đ</span>}
              </div>
            </div>
          ))}
        </section>

        {errorMessage && <div className="ct-error">⚠️ {errorMessage}</div>}

        {/* Prominent Dice Roll Stage */}
        {state.phase !== 'WaitingForPlayers' && (
          <section className={`ct-dice-stage${diceSum === 7 ? ' robber' : diceSum === 6 || diceSum === 8 ? ' hot' : ''}`}>
            <div className="ct-dice-pair">
              <DieFace value={state.lastDie1} />
              <span className="ct-dice-plus">+</span>
              <DieFace value={state.lastDie2} />
              <span className="ct-dice-eq">=</span>
              <div className={`ct-dice-sum${diceSum === 7 ? ' robber' : diceSum === 6 || diceSum === 8 ? ' hot' : ''}`}>
                {diceSum > 0 ? diceSum : '—'}
              </div>
            </div>
            <div className="ct-dice-info">
              <div className="ct-dice-label">
                {state.phase === 'SetupSettlement' || state.phase === 'SetupRoad'
                  ? '🏝️ Giai đoạn khởi đầu — Đặt Làng & Đường trước khi đổ xúc xắc'
                  : diceSum === 7
                    ? '🏴‍☠️ RA SỐ 7! Kẻ Cướp xuất hiện — người cầm >7 lá bị mất một nửa!'
                    : lastDiceLog ?? '🎲 Sẵn sàng đổ 2 xúc xắc để thu hoạch tài nguyên!'}
              </div>
              {state.isMyTurn && state.phase === 'RollDice' && (
                <button type="button" className="ct-btn-gold ct-roll-cta" onClick={() => void onRollDice()}>
                  🎲 ĐỔ 2 XÚC XẮC!
                </button>
              )}
            </div>
          </section>
        )}

        {/* Turn Action Banner */}
        <section className="ct-banner">
          {state.phase === 'GameOver' ? (
            <div className="ct-banner-row">
              <strong>{state.winSummary}</strong>
              {isHost && (
                <button type="button" className="ct-btn-gold" onClick={() => void onRestartGame()}>🔄 Chơi ván mới</button>
              )}
            </div>
          ) : !state.isMyTurn ? (
            <span>
              ⏳ Đang là lượt của{' '}
              <strong>{state.players.find((p) => p.id === state.currentPlayerId)?.displayName ?? '...'}</strong>...
            </span>
          ) : state.phase === 'SetupSettlement' ? (
            <strong>🏠 Lượt khởi đầu: Bấm vào 1 chấm tròn trắng trên bản đồ để đặt Làng!</strong>
          ) : state.phase === 'SetupRoad' ? (
            <strong>🛣️ Lượt khởi đầu: Bấm vào 1 đoạn cạnh sát Làng vừa đặt để xây Đường!</strong>
          ) : state.phase === 'RollDice' ? (
            <div className="ct-banner-row">
              <strong>🎲 Tới lượt bạn! Hãy đổ 2 xúc xắc để sản xuất tài nguyên:</strong>
              <button type="button" className="ct-btn-gold" onClick={() => void onRollDice()}>🎲 Đổ xúc xắc!</button>
            </div>
          ) : state.phase === 'MoveRobber' ? (
            <strong>🏴‍☠️ Bấm trực tiếp vào 1 ô lục giác đất bất kỳ trên đảo để di chuyển Kẻ Cướp!</strong>
          ) : (
            <div className="ct-banner-row">
              <div className="ct-build-btns">
                <button
                  type="button"
                  className={`ct-tool-btn${buildMode === 'road' ? ' on' : ''}`}
                  onClick={() => setBuildMode((m) => (m === 'road' ? 'none' : 'road'))}
                >
                  🛣️ Đường (🪵🧱)
                </button>
                <button
                  type="button"
                  className={`ct-tool-btn${buildMode === 'settlement' ? ' on' : ''}`}
                  onClick={() => setBuildMode((m) => (m === 'settlement' ? 'none' : 'settlement'))}
                >
                  🏠 Làng (🪵🧱🐑🌾)
                </button>
                <button
                  type="button"
                  className={`ct-tool-btn${buildMode === 'city' ? ' on' : ''}`}
                  onClick={() => setBuildMode((m) => (m === 'city' ? 'none' : 'city'))}
                >
                  🏰 Thành phố (2🌾3🪨)
                </button>
                <button type="button" className="ct-tool-btn" onClick={() => void onBuyDevCard()}>
                  📜 Thẻ PT (🐑🌾🪨)
                </button>
                <button type="button" className="ct-tool-btn" onClick={() => setShowTrade((v) => !v)}>
                  🤝 Giao dịch
                </button>
              </div>
              <button
                type="button"
                className="ct-btn-gold"
                onClick={() => {
                  setBuildMode('none');
                  void onEndTurn();
                }}
              >
                ⏭️ Hết lượt
              </button>
            </div>
          )}
        </section>

        {/* Pending Player-to-Player Trade Offers */}
        {state.pendingTrades && state.pendingTrades.length > 0 && (
          <section className="ct-trade-bar" style={{ flexDirection: 'column', alignItems: 'stretch', gap: '0.4rem' }}>
            {state.pendingTrades.map((t) => {
              const isIncoming = t.toPlayerId === state.viewerPlayerId;
              const isOutgoing = t.fromPlayerId === state.viewerPlayerId;
              return (
                <div key={t.id} style={{ display: 'flex', flexWrap: 'wrap', alignItems: 'center', justifyContent: 'space-between', gap: '0.5rem' }}>
                  <span>
                    🤝 <strong>{t.fromPlayerName}</strong> muốn đổi{' '}
                    <strong>{t.giveAmount} {CATAN_RES_META[t.giveResource].emoji}</strong> lấy{' '}
                    <strong>{t.wantAmount} {CATAN_RES_META[t.wantResource].emoji}</strong> của{' '}
                    <strong>{t.toPlayerName}</strong>
                  </span>
                  <div style={{ display: 'flex', gap: '0.35rem' }}>
                    {isIncoming && (
                      <>
                        <button type="button" className="ct-btn-gold" onClick={() => void onAcceptTrade(t.id)}>✅ Đồng ý</button>
                        <button type="button" className="ct-btn-ghost danger" onClick={() => void onRejectTrade(t.id)}>❌ Từ chối</button>
                      </>
                    )}
                    {isOutgoing && (
                      <button type="button" className="ct-btn-ghost danger" onClick={() => void onRejectTrade(t.id)}>❌ Hủy</button>
                    )}
                  </div>
                </div>
              );
            })}
          </section>
        )}

        {/* Bank & Player Trade Drawer */}
        {showTrade && state.isMyTurn && state.phase === 'MainTurn' && (
          <section className="ct-trade-bar" style={{ flexDirection: 'column', alignItems: 'stretch', gap: '0.55rem' }}>
            <div style={{ display: 'flex', flexWrap: 'wrap', alignItems: 'center', gap: '0.45rem' }}>
              <span>🏦 Ngân hàng 4:1 — Đổi 4</span>
              <select value={tradeGive} onChange={(e) => setTradeGive(e.target.value as CatanResource)}>
                {CATAN_TRADE_RES.map((r) => (
                  <option key={r} value={r}>{CATAN_RES_META[r].emoji} {CATAN_RES_META[r].label} (có {state.myResources[r] ?? 0})</option>
                ))}
              </select>
              <span>lấy 1</span>
              <select value={tradeGet} onChange={(e) => setTradeGet(e.target.value as CatanResource)}>
                {CATAN_TRADE_RES.map((r) => (
                  <option key={r} value={r}>{CATAN_RES_META[r].emoji} {CATAN_RES_META[r].label}</option>
                ))}
              </select>
              <button type="button" className="ct-btn-gold" onClick={() => void onBankTrade(tradeGive, tradeGet)}>
                Đổi 4:1
              </button>
            </div>
            <div style={{ display: 'flex', flexWrap: 'wrap', alignItems: 'center', gap: '0.45rem', borderTop: '1px solid rgba(255,255,255,0.12)', paddingTop: '0.45rem' }}>
              <span>🤝 Đổi với:</span>
              <select
                value={tradeTargetId || (state.players.find((p) => p.id !== state.viewerPlayerId)?.id ?? '')}
                onChange={(e) => setTradeTargetId(e.target.value)}
              >
                {state.players
                  .filter((p) => p.id !== state.viewerPlayerId)
                  .map((p) => (
                    <option key={p.id} value={p.id}>{p.isBot ? '🤖 ' : ''}{p.displayName} ({p.totalResources} TN)</option>
                  ))}
              </select>
              <span>Đưa</span>
              <select value={tradeGiveAmt} onChange={(e) => setTradeGiveAmt(Number(e.target.value))}>
                {[1, 2, 3, 4].map((n) => <option key={n} value={n}>{n}</option>)}
              </select>
              <span>{CATAN_RES_META[tradeGive].emoji}</span>
              <span>lấy</span>
              <select value={tradeWantAmt} onChange={(e) => setTradeWantAmt(Number(e.target.value))}>
                {[1, 2, 3, 4].map((n) => <option key={n} value={n}>{n}</option>)}
              </select>
              <span>{CATAN_RES_META[tradeGet].emoji}</span>
              <button
                type="button"
                className="ct-btn-gold"
                onClick={() => {
                  const target = tradeTargetId || state.players.find((p) => p.id !== state.viewerPlayerId)?.id;
                  if (target) void onOfferTrade(target, tradeGive, tradeGiveAmt, tradeGet, tradeWantAmt);
                }}
              >
                Gửi đề nghị
              </button>
            </div>
          </section>
        )}

        {/* Interactive 19-Hex Catan Island SVG */}
        <section className="ct-board-wrap">
          <svg viewBox="0 0 560 480" className="ct-svg">
            <defs>
              <radialGradient id="ct-ocean-grad" cx="50%" cy="46%" r="62%">
                <stop offset="0%" stopColor="#0284c7" />
                <stop offset="65%" stopColor="#0369a1" />
                <stop offset="100%" stopColor="#0c4a6e" />
              </radialGradient>
              {CATAN_ALL_RES.map((res) => (
                <pattern
                  key={res}
                  id={`ct-hex-art-${res}`}
                  patternContentUnits="objectBoundingBox"
                  width="1"
                  height="1"
                >
                  <image
                    href={CATAN_RES_ART[res]}
                    width="1"
                    height="1"
                    preserveAspectRatio="xMidYMid slice"
                  />
                </pattern>
              ))}
            </defs>

            {/* Ocean with subtle sea rings */}
            <rect width="560" height="480" rx="22" fill="url(#ct-ocean-grad)" />
            <circle cx="280" cy="240" r="228" fill="none" stroke="rgba(186,230,253,0.16)" strokeWidth="2" strokeDasharray="8 10" />

            {/* 19 Terrain Hexes */}
            {state.hexes.map((h) => {
              const isRobber = h.id === state.robberHexId;
              const isHot = h.numberToken === 6 || h.numberToken === 8;
              const dots = pipDots(h.numberToken);
              return (
                <g
                  key={h.id}
                  style={{ cursor: state.isMyTurn && state.phase === 'MoveRobber' ? 'pointer' : 'default' }}
                  onClick={() => {
                    if (state.isMyTurn && state.phase === 'MoveRobber') void onMoveRobber(h.id);
                  }}
                >
                  <polygon
                    points={hexPoints(h.x, h.y)}
                    fill={`url(#ct-hex-art-${h.resource})`}
                    stroke="#fef3c7"
                    strokeWidth="2.8"
                  />
                  {h.numberToken > 0 && (
                    <>
                      <circle
                        cx={h.x}
                        cy={h.y + 4}
                        r="16.5"
                        fill="rgba(254,249,195,0.95)"
                        stroke={isHot ? '#b91c1c' : '#44403c'}
                        strokeWidth={isHot ? '2.2' : '1.6'}
                      />
                      <text
                        x={h.x}
                        y={h.y + 7}
                        textAnchor="middle"
                        fontSize="13.5"
                        fontWeight="900"
                        fill={isHot ? '#dc2626' : '#1c1917'}
                      >
                        {h.numberToken}
                      </text>
                      <text
                        x={h.x}
                        y={h.y + 16}
                        textAnchor="middle"
                        fontSize="7"
                        letterSpacing="0.8"
                        fill={isHot ? '#dc2626' : '#44403c'}
                      >
                        {'•'.repeat(dots)}
                      </text>
                    </>
                  )}
                  {isRobber && (
                    <g>
                      <circle cx={h.x + 22} cy={h.y - 16} r="13" fill="rgba(15,23,42,0.85)" stroke="#f87171" strokeWidth="1.8" />
                      <text x={h.x + 22} y={h.y - 11} textAnchor="middle" fontSize="15">🏴‍☠️</text>
                    </g>
                  )}
                </g>
              );
            })}

            {/* 72 Edges (Roads) */}
            {state.edges.map((e) => {
              const a = state.vertices[e.vertexA];
              const b = state.vertices[e.vertexB];
              if (!a || !b) return null;
              const ownerColor = e.ownerPlayerId ? colorById.get(e.ownerPlayerId) : null;
              const clickable = effectiveMode === 'road' && !e.ownerPlayerId;
              return (
                <g key={e.id}>
                  {ownerColor && (
                    <line x1={a.x} y1={a.y} x2={b.x} y2={b.y} stroke={ownerColor} strokeWidth="7" strokeLinecap="round" />
                  )}
                  {clickable && (
                    <line
                      x1={a.x}
                      y1={a.y}
                      x2={b.x}
                      y2={b.y}
                      stroke="rgba(254,240,138,0.75)"
                      strokeWidth="9"
                      strokeLinecap="round"
                      style={{ cursor: 'pointer' }}
                      onClick={() => void onPlaceRoad(e.id)}
                    />
                  )}
                </g>
              );
            })}

            {/* 54 Vertices (Settlements & Cities) */}
            {state.vertices.map((v) => {
              const ownerColor = v.ownerPlayerId ? colorById.get(v.ownerPlayerId) : null;
              const canBuildHere = effectiveMode === 'settlement' && !v.ownerPlayerId;
              const canUpgradeHere = effectiveMode === 'city' && v.ownerPlayerId === state.viewerPlayerId && !v.isCity;

              if (!ownerColor && !canBuildHere) return null;
              return (
                <g
                  key={v.id}
                  style={{ cursor: canBuildHere || canUpgradeHere ? 'pointer' : 'default' }}
                  onClick={() => {
                    if (canBuildHere) void onPlaceSettlement(v.id);
                    else if (canUpgradeHere) void onUpgradeCity(v.id);
                  }}
                >
                  {ownerColor ? (
                    <>
                      <circle
                        cx={v.x}
                        cy={v.y}
                        r={v.isCity ? 12 : 8.5}
                        fill={ownerColor}
                        stroke={canUpgradeHere ? '#fde047' : '#ffffff'}
                        strokeWidth={canUpgradeHere ? 3 : 2}
                      />
                      {v.isCity && (
                        <text x={v.x} y={v.y + 4} textAnchor="middle" fontSize="11" fill="#fff">🏰</text>
                      )}
                    </>
                  ) : (
                    <circle cx={v.x} cy={v.y} r="7.5" fill="rgba(255,255,255,0.85)" stroke="#1c1917" strokeWidth="1.8" />
                  )}
                </g>
              );
            })}
          </svg>
        </section>

        {/* My Resources & Dev Cards */}
        <section className="ct-hand-panel">
          <div className="ct-hand-header">
            <strong>🃏 Bài Tài Nguyên của bạn ({totalMyResources} lá)</strong>
            {totalMyResources > 7 && (
              <span className="ct-hand-warn">⚠️ Cầm &gt;7 lá — dễ bị cướp mất nửa khi ra 7!</span>
            )}
          </div>
          <div className="ct-res-row">
            {CATAN_TRADE_RES.map((r) => {
              const count = state.myResources[r] ?? 0;
              const meta = CATAN_RES_META[r];
              return (
                <div
                  key={r}
                  className={`ct-res-card${count === 0 ? ' empty' : ''}`}
                  style={{ '--res-color': meta.fill } as CSSProperties}
                >
                  <span className="ct-res-badge">×{count}</span>
                  <div className="ct-res-art-frame">
                    <img src={CATAN_RES_ART[r]} alt={meta.label} className="ct-res-art-img" />
                  </div>
                  <span className="ct-res-name">{meta.emoji} {meta.label}</span>
                </div>
              );
            })}
          </div>

          <div className="ct-dev-section">
            <div className="ct-hand-header">
              <strong>📜 Thẻ Phát Triển trên tay ({state.myDevCards.length} thẻ)</strong>
              {state.devCardPlayedThisTurn && (
                <span className="ct-dev-used-pill">✓ Đã dùng 1 thẻ trong lượt này</span>
              )}
            </div>
            {state.myDevCards.length === 0 ? (
              <div className="ct-dev-empty">
                Chưa có thẻ nào — mua bằng 🐑 Cừu + 🌾 Lúa + 🪨 Đá ở thanh hành động trên (thẻ vừa mua sẽ dùng được từ lượt sau).
              </div>
            ) : (
              <div className="ct-dev-grid">
                {state.myDevCards.map((d, i) => {
                  const meta = DEV_CARD_META[d];
                  const canPlay = state.isMyTurn && state.phase === 'MainTurn' && !state.devCardPlayedThisTurn;
                  return (
                    <div key={`${d}-${i}`} className={`ct-dev-card${canPlay ? ' playable' : ''}`}>
                      <div className="ct-dev-top">
                        <span className="ct-dev-icon">{meta.icon}</span>
                        <strong>{meta.title}</strong>
                      </div>
                      <p className="ct-dev-desc">{meta.desc}</p>
                      <button
                        type="button"
                        className="ct-btn-gold ct-dev-btn"
                        disabled={!canPlay}
                        onClick={() => {
                          if (meta.needsRes) {
                            setPendingDevPick(d);
                          } else {
                            void onPlayDevCard(d, null);
                          }
                        }}
                      >
                        Dùng thẻ
                      </button>
                    </div>
                  );
                })}
              </div>
            )}

            {pendingDevPick && state.isMyTurn && state.phase === 'MainTurn' && (
              <div className="ct-dev-picker">
                <span>
                  {DEV_CARD_META[pendingDevPick].icon} Chọn tài nguyên cho{' '}
                  <strong>{DEV_CARD_META[pendingDevPick].title}</strong>:
                </span>
                <div className="ct-dev-picker-btns">
                  {CATAN_TRADE_RES.map((r) => (
                    <button
                      key={r}
                      type="button"
                      className="ct-tool-btn"
                      onClick={() => {
                        const kind = pendingDevPick;
                        setPendingDevPick(null);
                        void onPlayDevCard(kind, r);
                      }}
                    >
                      {CATAN_RES_META[r].emoji} {CATAN_RES_META[r].label}
                    </button>
                  ))}
                  <button
                    type="button"
                    className="ct-btn-ghost danger"
                    onClick={() => setPendingDevPick(null)}
                  >
                    ✕ Hủy
                  </button>
                </div>
              </div>
            )}
          </div>

          <div className="ct-cost-ref">
            <span>🛣️ Đường: 🪵+🧱</span>
            <span>🏠 Làng: 🪵+🧱+🐑+🌾</span>
            <span>🏰 Thành phố: 2🌾+3🪨</span>
            <span>📜 Thẻ PT: 🐑+🌾+🪨</span>
          </div>
        </section>

        {showLog && (
          <section className="ct-log-box">
            <h4>📜 Nhật ký đảo Catan</h4>
            {[...state.actionLog].reverse().map((line, i) => (
              <div key={i} className="ct-log-line">{line}</div>
            ))}
          </section>
        )}
      </main>

      {showRules && <RulesModal initialGame="catan" onClose={() => setShowRules(false)} />}
    </div>
  );
}

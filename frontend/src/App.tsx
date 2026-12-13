import { lazy, Suspense, useCallback, useEffect, useRef, useState } from 'react';
import { LobbyScreen } from './components/LobbyScreen';
import { PartyLobbyScreen } from './components/PartyLobbyScreen';
import { AvalonHubClient } from './services/avalonHubClient';
import { BangHubClient } from './services/bangHubClient';
import { GameHubClient } from './services/gameHubClient';
import { NanaHubClient } from './services/nanaHubClient';
import { NinjaHubClient } from './services/ninjaHubClient';
import {
  clearPartySession,
  createPartyRoom,
  joinPartyRoom,
  leavePartyRoomHttp,
  loadPartySession,
  PartyHubClient,
  savePartySession,
  type PartyRoomViewDto,
} from './services/partyApi';
import { clearRoomSession, type StoredGameSession } from './services/roomApi';
import { SideEffectsHubClient } from './services/sideEffectsHubClient';
import { SkullHubClient } from './services/skullHubClient';
import { SplendorHubClient } from './services/splendorHubClient';
import { UnoHubClient } from './services/unoHubClient';
import { CatanHubClient } from './services/catanHubClient';
import { MrJackHubClient } from './services/mrJackHubClient';
import { RaptorHubClient } from './services/raptorHubClient';
import { SevenRoninHubClient } from './services/sevenRoninHubClient';
import { WerewolfHubClient } from './services/werewolfHubClient';
import type { AvalonPlayerViewState } from './types/avalon';
import type { BangPlayerViewState } from './types/bang';
import type { CatanPlayerViewState } from './types/catan';
import type { HubActionResult, PlayerViewState, RoomAuthSession } from './types/game';
import type { MrJackPlayerViewState } from './types/mrJack';
import type { NanaPlayerViewState } from './types/nana';
import type { NinjaPlayerViewState } from './types/ninja';
import type { RaptorPlayerViewState } from './types/raptor';
import type { SevenRoninPlayerViewState } from './types/sevenRonin';
import type { SideEffectsPlayerViewState } from './types/sideEffects';
import type { SkullPlayerViewState } from './types/skull';
import type { SplendorPlayerViewState } from './types/splendor';
import type { UnoPlayerViewState } from './types/uno';
import type { WerewolfPlayerViewState } from './types/werewolf';
import './App.css';

// Code-split every game's UI & CSS so players only download the game they actually enter!
const GameTable = lazy(() =>
  import('./components/GameTable').then((m) => ({ default: m.GameTable }))
);
const BangTable = lazy(() =>
  import('./components/BangTable').then((m) => ({ default: m.BangTable }))
);
const UnoTable = lazy(() =>
  import('./components/UnoTable').then((m) => ({ default: m.UnoTable }))
);
const NinjaTable = lazy(() =>
  import('./components/NinjaTable').then((m) => ({ default: m.NinjaTable }))
);
const NanaTable = lazy(() =>
  import('./components/NanaTable').then((m) => ({ default: m.NanaTable }))
);
const AvalonTable = lazy(() =>
  import('./components/AvalonTable').then((m) => ({ default: m.AvalonTable }))
);
const SplendorTable = lazy(() =>
  import('./components/SplendorTable').then((m) => ({ default: m.SplendorTable }))
);
const SkullTable = lazy(() =>
  import('./components/SkullTable').then((m) => ({ default: m.SkullTable }))
);
const SideEffectsTable = lazy(() =>
  import('./components/SideEffectsTable').then((m) => ({ default: m.SideEffectsTable }))
);
const WerewolfTable = lazy(() =>
  import('./components/WerewolfTable').then((m) => ({ default: m.WerewolfTable }))
);
const RaptorTable = lazy(() =>
  import('./components/RaptorTable').then((m) => ({ default: m.RaptorTable }))
);
const SevenRoninTable = lazy(() =>
  import('./components/SevenRoninTable').then((m) => ({ default: m.SevenRoninTable }))
);
const MrJackTable = lazy(() =>
  import('./components/MrJackTable').then((m) => ({ default: m.MrJackTable }))
);
const CatanTable = lazy(() =>
  import('./components/CatanTable').then((m) => ({ default: m.CatanTable }))
);
const RoomChatWidget = lazy(() =>
  import('./components/RoomChatWidget').then((m) => ({ default: m.RoomChatWidget }))
);

function LoadingFallback() {
  return <div className="lazy-loading-screen">🎲 Đang tải bàn chơi...</div>;
}

export function App() {
  const partyHubRef = useRef<PartyHubClient | null>(null);
  const ekHubRef = useRef<GameHubClient | null>(null);
  const bangHubRef = useRef<BangHubClient | null>(null);
  const unoHubRef = useRef<UnoHubClient | null>(null);
  const ninjaHubRef = useRef<NinjaHubClient | null>(null);
  const nanaHubRef = useRef<NanaHubClient | null>(null);
  const avalonHubRef = useRef<AvalonHubClient | null>(null);
  const splendorHubRef = useRef<SplendorHubClient | null>(null);
  const skullHubRef = useRef<SkullHubClient | null>(null);
  const sideEffectsHubRef = useRef<SideEffectsHubClient | null>(null);
  const werewolfHubRef = useRef<WerewolfHubClient | null>(null);
  const raptorHubRef = useRef<RaptorHubClient | null>(null);
  const sevenRoninHubRef = useRef<SevenRoninHubClient | null>(null);
  const mrJackHubRef = useRef<MrJackHubClient | null>(null);
  const catanHubRef = useRef<CatanHubClient | null>(null);

  const connectedGameKeyRef = useRef<string | null>(null);

  const [partySession, setPartySession] = useState<RoomAuthSession | null>(null);
  const [partyState, setPartyState] = useState<PartyRoomViewDto | null>(null);
  const [partyConnected, setPartyConnected] = useState(false);

  const [ekState, setEkState] = useState<PlayerViewState | null>(null);
  const [bangState, setBangState] = useState<BangPlayerViewState | null>(null);
  const [unoState, setUnoState] = useState<UnoPlayerViewState | null>(null);
  const [ninjaState, setNinjaState] = useState<NinjaPlayerViewState | null>(null);
  const [nanaState, setNanaState] = useState<NanaPlayerViewState | null>(null);
  const [avalonState, setAvalonState] = useState<AvalonPlayerViewState | null>(null);
  const [splendorState, setSplendorState] = useState<SplendorPlayerViewState | null>(null);
  const [skullState, setSkullState] = useState<SkullPlayerViewState | null>(null);
  const [sideEffectsState, setSideEffectsState] = useState<SideEffectsPlayerViewState | null>(null);
  const [werewolfState, setWerewolfState] = useState<WerewolfPlayerViewState | null>(null);
  const [raptorState, setRaptorState] = useState<RaptorPlayerViewState | null>(null);
  const [sevenRoninState, setSevenRoninState] = useState<SevenRoninPlayerViewState | null>(null);
  const [mrJackState, setMrJackState] = useState<MrJackPlayerViewState | null>(null);
  const [catanState, setCatanState] = useState<CatanPlayerViewState | null>(null);

  const [signalRConnected, setSignalRConnected] = useState(false);
  const [busy, setBusy] = useState(false);
  const [errorMessage, setErrorMessage] = useState<string | null>(null);

  if (!partyHubRef.current) partyHubRef.current = new PartyHubClient();
  if (!ekHubRef.current) ekHubRef.current = new GameHubClient();
  if (!bangHubRef.current) bangHubRef.current = new BangHubClient();
  if (!unoHubRef.current) unoHubRef.current = new UnoHubClient();
  if (!ninjaHubRef.current) ninjaHubRef.current = new NinjaHubClient();
  if (!nanaHubRef.current) nanaHubRef.current = new NanaHubClient();
  if (!avalonHubRef.current) avalonHubRef.current = new AvalonHubClient();
  if (!splendorHubRef.current) splendorHubRef.current = new SplendorHubClient();
  if (!skullHubRef.current) skullHubRef.current = new SkullHubClient();
  if (!sideEffectsHubRef.current) sideEffectsHubRef.current = new SideEffectsHubClient();
  if (!werewolfHubRef.current) werewolfHubRef.current = new WerewolfHubClient();
  if (!raptorHubRef.current) raptorHubRef.current = new RaptorHubClient();
  if (!sevenRoninHubRef.current) sevenRoninHubRef.current = new SevenRoninHubClient();
  if (!mrJackHubRef.current) mrJackHubRef.current = new MrJackHubClient();
  if (!catanHubRef.current) catanHubRef.current = new CatanHubClient();

  const disconnectAllGameHubs = useCallback(async () => {
    connectedGameKeyRef.current = null;
    await Promise.allSettled([
      ekHubRef.current!.disconnect(),
      bangHubRef.current!.disconnect(),
      unoHubRef.current!.disconnect(),
      ninjaHubRef.current!.disconnect(),
      nanaHubRef.current!.disconnect(),
      avalonHubRef.current!.disconnect(),
      splendorHubRef.current!.disconnect(),
      skullHubRef.current!.disconnect(),
      sideEffectsHubRef.current!.disconnect(),
      werewolfHubRef.current!.disconnect(),
      raptorHubRef.current!.disconnect(),
      sevenRoninHubRef.current!.disconnect(),
      mrJackHubRef.current!.disconnect(),
      catanHubRef.current!.disconnect(),
    ]);
    setRaptorState(null);
    setSevenRoninState(null);
    setMrJackState(null);
    setCatanState(null);
    setEkState(null);
    setBangState(null);
    setUnoState(null);
    setNinjaState(null);
    setNanaState(null);
    setAvalonState(null);
    setSplendorState(null);
    setSkullState(null);
    setSideEffectsState(null);
    setWerewolfState(null);
    setSignalRConnected(false);
  }, []);

  const connectGameSession = useCallback(
    async (session: StoredGameSession) => {
      const key = `${session.gameType}:${session.roomCode}:${session.playerId}`;
      if (connectedGameKeyRef.current === key) return;

      await disconnectAllGameHubs();
      connectedGameKeyRef.current = key;
      setErrorMessage(null);

      try {
        let result: HubActionResult;
        if (session.gameType === 'bang') {
          result = await bangHubRef.current!.connect(
            session,
            (s) => {
              setBangState(s);
              setErrorMessage(null);
            },
            setSignalRConnected
          );
        } else if (session.gameType === 'uno') {
          result = await unoHubRef.current!.connect(
            session,
            (s) => {
              setUnoState(s);
              setErrorMessage(null);
            },
            setSignalRConnected
          );
        } else if (session.gameType === 'ninja') {
          result = await ninjaHubRef.current!.connect(
            session,
            (s) => {
              setNinjaState(s);
              setErrorMessage(null);
            },
            setSignalRConnected
          );
        } else if (session.gameType === 'nana') {
          result = await nanaHubRef.current!.connect(
            session,
            (s) => {
              setNanaState(s);
              setErrorMessage(null);
            },
            setSignalRConnected
          );
        } else if (session.gameType === 'avalon') {
          result = await avalonHubRef.current!.connect(
            session,
            (s) => {
              setAvalonState(s);
              setErrorMessage(null);
            },
            setSignalRConnected
          );
        } else if (session.gameType === 'splendor') {
          result = await splendorHubRef.current!.connect(
            session,
            (s) => {
              setSplendorState(s);
              setErrorMessage(null);
            },
            setSignalRConnected
          );
        } else if (session.gameType === 'skull') {
          result = await skullHubRef.current!.connect(
            session,
            (s) => {
              setSkullState(s);
              setErrorMessage(null);
            },
            setSignalRConnected
          );
        } else if (session.gameType === 'side-effects') {
          result = await sideEffectsHubRef.current!.connect(
            session,
            (s) => {
              setSideEffectsState(s);
              setErrorMessage(null);
            },
            setSignalRConnected
          );
        } else if (session.gameType === 'werewolf') {
          result = await werewolfHubRef.current!.connect(
            session,
            (s) => {
              setWerewolfState(s);
              setErrorMessage(null);
            },
            setSignalRConnected
          );
        } else if (session.gameType === 'raptor') {
          result = await raptorHubRef.current!.connect(
            session,
            (s) => {
              setRaptorState(s);
              setErrorMessage(null);
            },
            setSignalRConnected
          );
        } else if (session.gameType === 'seven-ronin') {
          result = await sevenRoninHubRef.current!.connect(
            session,
            (s) => {
              setSevenRoninState(s);
              setErrorMessage(null);
            },
            setSignalRConnected
          );
        } else if (session.gameType === 'mr-jack') {
          result = await mrJackHubRef.current!.connect(
            session,
            (s) => {
              setMrJackState(s);
              setErrorMessage(null);
            },
            setSignalRConnected
          );
        } else if (session.gameType === 'catan') {
          result = await catanHubRef.current!.connect(
            session,
            (s) => {
              setCatanState(s);
              setErrorMessage(null);
            },
            setSignalRConnected
          );
        } else {
          result = await ekHubRef.current!.connect(
            session,
            (s) => {
              setEkState(s);
              setErrorMessage(null);
            },
            setSignalRConnected
          );
        }

        if (!result.ok) {
          connectedGameKeyRef.current = null;
          setErrorMessage(result.error ?? 'Không thể kết nối vào bàn chơi.');
        }
      } catch (err) {
        connectedGameKeyRef.current = null;
        setErrorMessage(err instanceof Error ? err.message : 'Lỗi kết nối bàn chơi.');
      }
    },
    [disconnectAllGameHubs]
  );

  const connectPartySession = useCallback(
    async (session: RoomAuthSession) => {
      setBusy(true);
      setErrorMessage(null);
      try {
        await disconnectAllGameHubs();
        const result = await partyHubRef.current!.connect(
          session,
          (nextParty) => {
            setPartyState(nextParty);
            setErrorMessage(null);
          },
          (ok) => setPartyConnected(ok)
        );
        if (!result.ok) {
          clearPartySession();
          setPartySession(null);
          setPartyState(null);
          setErrorMessage(result.error ?? 'Không thể kết nối vào phòng.');
          await partyHubRef.current!.disconnect();
        } else {
          setPartySession(session);
        }
      } catch (err) {
        setErrorMessage(
          `${err instanceof Error ? err.message : 'Lỗi kết nối phòng.'} — Hãy F5 để thử lại hoặc nhập lại mã phòng.`
        );
        setPartyState(null);
      } finally {
        setBusy(false);
      }
    },
    [disconnectAllGameHubs]
  );

  // Sync active game hub automatically whenever partyState.activeGame changes
  useEffect(() => {
    if (!partyState) return;
    if (partyState.activeGame) {
      const ag = partyState.activeGame;
      void connectGameSession({
        gameType: ag.gameType,
        roomCode: ag.gameRoomCode,
        playerId: ag.gamePlayerId,
        reconnectToken: ag.gameReconnectToken,
        displayName: ag.displayName,
      });
    } else if (connectedGameKeyRef.current !== null) {
      void disconnectAllGameHubs();
    }
  }, [partyState, connectGameSession, disconnectAllGameHubs]);

  // Restore saved Party session on page load / refresh
  useEffect(() => {
    clearRoomSession(); // Clean up legacy direct-game session key
    const saved = loadPartySession();
    if (saved) {
      void connectPartySession(saved);
    }
    return () => {
      void partyHubRef.current?.disconnect();
      void disconnectAllGameHubs();
    };
  }, [connectPartySession, disconnectAllGameHubs]);

  const handleCreateParty = async (displayName: string) => {
    setBusy(true);
    setErrorMessage(null);
    try {
      const session = await createPartyRoom(displayName);
      savePartySession(session);
      await connectPartySession(session);
    } catch (error) {
      setErrorMessage(error instanceof Error ? error.message : 'Không thể tạo phòng.');
      setBusy(false);
    }
  };

  const handleJoinParty = async (roomCode: string, displayName: string) => {
    setBusy(true);
    setErrorMessage(null);
    try {
      const session = await joinPartyRoom(roomCode, displayName);
      savePartySession(session);
      await connectPartySession(session);
    } catch (error) {
      setErrorMessage(error instanceof Error ? error.message : 'Không thể vào phòng.');
      setBusy(false);
    }
  };

  const handleLeaveParty = async () => {
    const currentSession = partySession;
    clearPartySession();
    let leftViaHub = false;
    try {
      const res = await partyHubRef.current?.leaveParty();
      leftViaHub = Boolean(res?.ok);
    } catch {
      leftViaHub = false;
    }
    if (!leftViaHub && currentSession) {
      await leavePartyRoomHttp(
        currentSession.roomCode,
        currentSession.playerId,
        currentSession.reconnectToken
      );
    }
    await disconnectAllGameHubs();
    await partyHubRef.current?.disconnect();
    setPartySession(null);
    setPartyState(null);
    setPartyConnected(false);
    setErrorMessage(null);
  };

  const handleHubResult = (res: HubActionResult) => {
    if (!res.ok) {
      setErrorMessage(res.error ?? 'Thao tác không hợp lệ.');
    } else {
      setErrorMessage(null);
    }
  };

  const activeGameView = (() => {
    if (werewolfState) {
      return (
        <WerewolfTable
          state={werewolfState}
          signalRConnected={signalRConnected}
          errorMessage={errorMessage}
          onCupidLink={async (a, b) =>
            handleHubResult(await werewolfHubRef.current!.cupidLink(a, b))
          }
          onBodyguardProtect={async (t) =>
            handleHubResult(await werewolfHubRef.current!.bodyguardProtect(t))
          }
          onSeerInspect={async (t) =>
            handleHubResult(await werewolfHubRef.current!.seerInspect(t))
          }
          onWolfSeerInspect={async (t) =>
            handleHubResult(await werewolfHubRef.current!.wolfSeerInspect(t))
          }
          onWolfVoteBite={async (t, curse, t2) =>
            handleHubResult(await werewolfHubRef.current!.wolfVoteBite(t, curse, t2))
          }
          onWitchAct={async (heal, poison) =>
            handleHubResult(await werewolfHubRef.current!.witchAct(heal, poison))
          }
          onHunterShoot={async (t) =>
            handleHubResult(await werewolfHubRef.current!.hunterShoot(t))
          }
          onStartDayVoting={async () =>
            handleHubResult(await werewolfHubRef.current!.startDayVoting())
          }
          onCastDayVote={async (t) =>
            handleHubResult(await werewolfHubRef.current!.castDayVote(t))
          }
          onRestartGame={async () => handleHubResult(await werewolfHubRef.current!.restartGame())}
          onLeaveRoom={handleLeaveParty}
        />
      );
    }

    if (sideEffectsState) {
      return (
        <SideEffectsTable
          state={sideEffectsState}
          signalRConnected={signalRConnected}
          errorMessage={errorMessage}
          onPlayCard={async (cardId, targetPlayerId, targetDisorder) =>
            handleHubResult(
              await sideEffectsHubRef.current!.playCard(cardId, targetPlayerId, targetDisorder)
            )
          }
          onEndTurn={async () => handleHubResult(await sideEffectsHubRef.current!.endTurn())}
          onDiscardCard={async (cardId) =>
            handleHubResult(await sideEffectsHubRef.current!.discardCard(cardId))
          }
          onCycleCard={async (cardId) =>
            handleHubResult(await sideEffectsHubRef.current!.cycleCard(cardId))
          }
          onProposeTrade={async (toPlayerId, offeredCardId) =>
            handleHubResult(
              await sideEffectsHubRef.current!.proposeTrade(toPlayerId, offeredCardId)
            )
          }
          onAcceptTrade={async (tradeId, returnCardId) =>
            handleHubResult(await sideEffectsHubRef.current!.acceptTrade(tradeId, returnCardId))
          }
          onDeclineTrade={async (tradeId) =>
            handleHubResult(await sideEffectsHubRef.current!.declineTrade(tradeId))
          }
          onRestartGame={async () =>
            handleHubResult(await sideEffectsHubRef.current!.restartGame())
          }
          onLeaveRoom={handleLeaveParty}
        />
      );
    }

    if (raptorState) {
      return (
        <RaptorTable
          state={raptorState}
          signalRConnected={signalRConnected}
          errorMessage={errorMessage}
          onChooseCard={async (num) => handleHubResult(await raptorHubRef.current!.chooseCard(num))}
          onPerformAction={async (act, uid, r, c) =>
            handleHubResult(await raptorHubRef.current!.performAction(act, uid, r, c))
          }
          onEndActions={async () => handleHubResult(await raptorHubRef.current!.endActions())}
          onRestartGame={async () => handleHubResult(await raptorHubRef.current!.restartGame())}
          onLeaveRoom={handleLeaveParty}
        />
      );
    }

    if (sevenRoninState) {
      return (
        <SevenRoninTable
          state={sevenRoninState}
          signalRConnected={signalRConnected}
          errorMessage={errorMessage}
          onSubmitRoninDeployment={async (map) =>
            handleHubResult(await sevenRoninHubRef.current!.submitRoninDeployment(map))
          }
          onSubmitNinjaDeployment={async (map) =>
            handleHubResult(await sevenRoninHubRef.current!.submitNinjaDeployment(map))
          }
          onRestartGame={async () => handleHubResult(await sevenRoninHubRef.current!.restartGame())}
          onLeaveRoom={handleLeaveParty}
        />
      );
    }

    if (mrJackState) {
      return (
        <MrJackTable
          state={mrJackState}
          signalRConnected={signalRConnected}
          errorMessage={errorMessage}
          onMoveCharacter={async (cid, r, c) =>
            handleHubResult(await mrJackHubRef.current!.moveCharacter(cid, r, c))
          }
          onToggleLamp={async (r, c) =>
            handleHubResult(await mrJackHubRef.current!.toggleLamp(r, c))
          }
          onSkipLewisLamp={async () =>
            handleHubResult(await mrJackHubRef.current!.skipLewisLamp())
          }
          onAccuseCharacter={async (cid) =>
            handleHubResult(await mrJackHubRef.current!.accuseCharacter(cid))
          }
          onRestartGame={async () => handleHubResult(await mrJackHubRef.current!.restartGame())}
          onLeaveRoom={handleLeaveParty}
        />
      );
    }

    if (catanState) {
      return (
        <CatanTable
          state={catanState}
          signalRConnected={signalRConnected}
          errorMessage={errorMessage}
          onPlaceSettlement={async (vid) =>
            handleHubResult(await catanHubRef.current!.placeSettlement(vid))
          }
          onPlaceRoad={async (eid) => handleHubResult(await catanHubRef.current!.placeRoad(eid))}
          onUpgradeCity={async (vid) =>
            handleHubResult(await catanHubRef.current!.upgradeCity(vid))
          }
          onRollDice={async () => handleHubResult(await catanHubRef.current!.rollDice())}
          onMoveRobber={async (hid) => handleHubResult(await catanHubRef.current!.moveRobber(hid))}
          onBankTrade={async (give, get) =>
            handleHubResult(await catanHubRef.current!.bankTrade(give, get))
          }
          onOfferTrade={async (toId, give, giveAmt, want, wantAmt) =>
            handleHubResult(await catanHubRef.current!.offerTrade(toId, give, giveAmt, want, wantAmt))
          }
          onAcceptTrade={async (tradeId) =>
            handleHubResult(await catanHubRef.current!.acceptTrade(tradeId))
          }
          onRejectTrade={async (tradeId) =>
            handleHubResult(await catanHubRef.current!.rejectTrade(tradeId))
          }
          onBuyDevCard={async () => handleHubResult(await catanHubRef.current!.buyDevCard())}
          onPlayDevCard={async (kind, res) =>
            handleHubResult(await catanHubRef.current!.playDevCard(kind, res))
          }
          onEndTurn={async () => handleHubResult(await catanHubRef.current!.endTurn())}
          onRestartGame={async () => handleHubResult(await catanHubRef.current!.restartGame())}
          onLeaveRoom={handleLeaveParty}
        />
      );
    }

    if (skullState) {
      return (
        <SkullTable
          state={skullState}
          signalRConnected={signalRConnected}
          errorMessage={errorMessage}
          onPlaceDisc={async (disc) => handleHubResult(await skullHubRef.current!.placeDisc(disc))}
          onPlaceBid={async (bid) => handleHubResult(await skullHubRef.current!.placeBid(bid))}
          onPassBid={async () => handleHubResult(await skullHubRef.current!.passBid())}
          onRevealTopDisc={async (targetId) =>
            handleHubResult(await skullHubRef.current!.revealTopDisc(targetId))
          }
          onChooseDiscToLose={async (disc) =>
            handleHubResult(await skullHubRef.current!.chooseDiscToLose(disc))
          }
          onStartNextRound={async () =>
            handleHubResult(await skullHubRef.current!.startNextRound())
          }
          onRestartGame={async () => handleHubResult(await skullHubRef.current!.restartGame())}
          onLeaveRoom={handleLeaveParty}
        />
      );
    }

    if (splendorState) {
      return (
        <SplendorTable
          state={splendorState}
          signalRConnected={signalRConnected}
          errorMessage={errorMessage}
          onTakeDifferentGems={async (gems) =>
            handleHubResult(await splendorHubRef.current!.takeDifferentGems(gems))
          }
          onTakeTwoSameGems={async (gem) =>
            handleHubResult(await splendorHubRef.current!.takeTwoSameGems(gem))
          }
          onReserveCard={async (cardId, tier) =>
            handleHubResult(await splendorHubRef.current!.reserveCard(cardId, tier))
          }
          onBuyCard={async (cardId) =>
            handleHubResult(await splendorHubRef.current!.buyCard(cardId))
          }
          onDiscardToken={async (gem) =>
            handleHubResult(await splendorHubRef.current!.discardToken(gem))
          }
          onChooseNoble={async (nobleId) =>
            handleHubResult(await splendorHubRef.current!.chooseNoble(nobleId))
          }
          onRestartGame={async () => handleHubResult(await splendorHubRef.current!.restartGame())}
          onLeaveRoom={handleLeaveParty}
        />
      );
    }

    if (avalonState) {
      return (
        <AvalonTable
          state={avalonState}
          signalRConnected={signalRConnected}
          errorMessage={errorMessage}
          onProposeTeam={async (ids) =>
            handleHubResult(await avalonHubRef.current!.proposeTeam(ids))
          }
          onSubmitTeamVote={async (approve) =>
            handleHubResult(await avalonHubRef.current!.submitTeamVote(approve))
          }
          onSubmitQuestCard={async (success) =>
            handleHubResult(await avalonHubRef.current!.submitQuestCard(success))
          }
          onAssassinate={async (targetId) =>
            handleHubResult(await avalonHubRef.current!.assassinate(targetId))
          }
          onUseLadyOfTheLake={async (targetId) =>
            handleHubResult(await avalonHubRef.current!.useLadyOfTheLake(targetId))
          }
          onRestartGame={async () => handleHubResult(await avalonHubRef.current!.restartGame())}
          onLeaveRoom={handleLeaveParty}
        />
      );
    }

    if (nanaState) {
      return (
        <NanaTable
          state={nanaState}
          signalRConnected={signalRConnected}
          errorMessage={errorMessage}
          onRevealCenter={async (slotIdx) =>
            handleHubResult(await nanaHubRef.current!.revealCenter(slotIdx))
          }
          onRevealPlayerExtreme={async (targetId, highest) =>
            handleHubResult(await nanaHubRef.current!.revealPlayerExtreme(targetId, highest))
          }
          onRestartGame={async () => handleHubResult(await nanaHubRef.current!.restartGame())}
          onLeaveRoom={handleLeaveParty}
        />
      );
    }

    if (ninjaState) {
      return (
        <NinjaTable
          state={ninjaState}
          signalRConnected={signalRConnected}
          errorMessage={errorMessage}
          onSubmitDraftPick={async (cardId) =>
            handleHubResult(await ninjaHubRef.current!.submitDraftPick(cardId))
          }
          onPlayNightCard={async (cardId, t1, t2) =>
            handleHubResult(await ninjaHubRef.current!.playNightCard(cardId, t1, t2))
          }
          onPassNightStep={async () => handleHubResult(await ninjaHubRef.current!.passNightStep())}
          onResolveShinobiDecision={async (kill) =>
            handleHubResult(await ninjaHubRef.current!.resolveShinobiDecision(kill))
          }
          onStartNextRound={async () =>
            handleHubResult(await ninjaHubRef.current!.startNextRound())
          }
          onRestartGame={async () => handleHubResult(await ninjaHubRef.current!.restartGame())}
          onLeaveRoom={handleLeaveParty}
        />
      );
    }

    if (unoState) {
      return (
        <UnoTable
          state={unoState}
          signalRConnected={signalRConnected}
          errorMessage={errorMessage}
          onPlayCard={async (cardId, color) =>
            handleHubResult(await unoHubRef.current!.playCard(cardId, color))
          }
          onDrawCard={async () => handleHubResult(await unoHubRef.current!.drawCard())}
          onPassTurn={async () => handleHubResult(await unoHubRef.current!.passTurn())}
          onCallUno={async () => handleHubResult(await unoHubRef.current!.callUno())}
          onCatchUno={async (targetId) =>
            handleHubResult(await unoHubRef.current!.catchUno(targetId))
          }
          onRestartGame={async () => handleHubResult(await unoHubRef.current!.restartGame())}
          onLeaveRoom={handleLeaveParty}
        />
      );
    }

    if (bangState) {
      return (
        <BangTable
          state={bangState}
          signalRConnected={signalRConnected}
          errorMessage={errorMessage}
          onChooseCharacter={async (characterId) =>
            handleHubResult(await bangHubRef.current!.chooseCharacter(characterId))
          }
          onPlayCard={async (cardId, targetId, eqId) =>
            handleHubResult(await bangHubRef.current!.playCard(cardId, targetId, eqId))
          }
          onRespondUseBarrel={async () =>
            handleHubResult(await bangHubRef.current!.respondUseBarrel())
          }
          onRespondPlayCard={async (cardId) =>
            handleHubResult(await bangHubRef.current!.respondPlayCard(cardId))
          }
          onRespondTakeHit={async () =>
            handleHubResult(await bangHubRef.current!.respondTakeHit())
          }
          onPickGeneralStoreCard={async (cardId) =>
            handleHubResult(await bangHubRef.current!.pickGeneralStoreCard(cardId))
          }
          onEndTurn={async () => handleHubResult(await bangHubRef.current!.endTurn())}
          onDiscardCard={async (cardId) =>
            handleHubResult(await bangHubRef.current!.discardCard(cardId))
          }
          onSidKetchumHeal={async (c1, c2) =>
            handleHubResult(await bangHubRef.current!.sidKetchumHeal(c1, c2))
          }
          onRestartGame={async () => handleHubResult(await bangHubRef.current!.restartGame())}
          onLeaveRoom={handleLeaveParty}
        />
      );
    }

    if (ekState) {
      return (
        <GameTable
          state={ekState}
          signalRConnected={signalRConnected}
          errorMessage={errorMessage}
          onPlayCards={async (cardIds) =>
            handleHubResult(await ekHubRef.current!.playCards(cardIds))
          }
          onDrawCard={async () => handleHubResult(await ekHubRef.current!.drawCard())}
          onPlayNope={async (nopeCardId) =>
            handleHubResult(await ekHubRef.current!.playNope(nopeCardId))
          }
          onPassNope={async () => handleHubResult(await ekHubRef.current!.passNope())}
          onSelectTarget={async (targetId) =>
            handleHubResult(await ekHubRef.current!.selectTarget(targetId))
          }
          onGiveFavorCard={async (cardId) =>
            handleHubResult(await ekHubRef.current!.giveFavorCard(cardId))
          }
          onResolveThreeOfAKind={async (targetId, cardType) =>
            handleHubResult(await ekHubRef.current!.resolveThreeOfAKind(targetId, cardType))
          }
          onPickDiscardCard={async (cardId) =>
            handleHubResult(await ekHubRef.current!.pickDiscardCard(cardId))
          }
          onReinsertBomb={async (idx) =>
            handleHubResult(await ekHubRef.current!.reinsertExplodingKitten(idx))
          }
          onRestartGame={async () => handleHubResult(await ekHubRef.current!.restartGame())}
          onLeaveRoom={handleLeaveParty}
        />
      );
    }

    return null;
  })();

  if (partyState && partySession) {
    return (
      <>
        {partyState.activeGame ? (
          <>
            <Suspense fallback={<LoadingFallback />}>
              {activeGameView ?? <LoadingFallback />}
            </Suspense>
            {partyState.isHost && (
              <button
                type="button"
                className="pt-return-lobby-fab"
                onClick={() => void partyHubRef.current!.returnToLobby().then(handleHubResult)}
              >
                🏠 Về sảnh đổi game
              </button>
            )}
          </>
        ) : (
          <PartyLobbyScreen
            party={partyState}
            connected={partyConnected}
            errorMessage={errorMessage}
            onSelectGame={async (g) => handleHubResult(await partyHubRef.current!.selectGame(g))}
            onToggleExpansion={async (id) =>
              handleHubResult(await partyHubRef.current!.toggleExpansion(id))
            }
            onSetWerewolfRoles={async (roles) =>
              handleHubResult(await partyHubRef.current!.setWerewolfRoles(roles))
            }
            onAddBot={async () => handleHubResult(await partyHubRef.current!.addBot())}
            onRemoveBot={async (botId) =>
              handleHubResult(await partyHubRef.current!.removeBot(botId))
            }
            onKickMember={async (memberId) =>
              handleHubResult(await partyHubRef.current!.kickMember(memberId))
            }
            onStartGame={async () =>
              handleHubResult(await partyHubRef.current!.startSelectedGame())
            }
            onLeaveParty={handleLeaveParty}
          />
        )}

        {/* Persistent Chat & Voice Mic anchored to the Party Room — never drops between lobby & games! */}
        <Suspense fallback={null}>
          <RoomChatWidget
            roomKey={`party:${partySession.roomCode}`}
            playerId={partySession.playerId}
            displayName={partySession.displayName}
          />
        </Suspense>
      </>
    );
  }

  return (
    <LobbyScreen
      busy={busy}
      errorMessage={errorMessage}
      onCreateParty={handleCreateParty}
      onJoinParty={handleJoinParty}
    />
  );
}

export default App;

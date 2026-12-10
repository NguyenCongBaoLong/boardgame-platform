import { lazy, Suspense, useCallback, useEffect, useRef, useState } from 'react';
import { LobbyScreen } from './components/LobbyScreen';
import { AvalonHubClient } from './services/avalonHubClient';
import { SplendorHubClient } from './services/splendorHubClient';
import { SkullHubClient } from './services/skullHubClient';
import { SideEffectsHubClient } from './services/sideEffectsHubClient';
import { BangHubClient } from './services/bangHubClient';
import { GameHubClient } from './services/gameHubClient';
import { NanaHubClient } from './services/nanaHubClient';
import { NinjaHubClient } from './services/ninjaHubClient';
import { UnoHubClient } from './services/unoHubClient';
import {
  clearRoomSession,
  createRoom,
  joinRoom,
  loadRoomSession,
  saveRoomSession,
  type GameKind,
  type StoredGameSession,
} from './services/roomApi';
import type { AvalonPlayerViewState } from './types/avalon';
import type { SplendorPlayerViewState } from './types/splendor';
import type { SkullPlayerViewState } from './types/skull';
import type { SideEffectsPlayerViewState } from './types/sideEffects';
import type { BangPlayerViewState } from './types/bang';
import type { HubActionResult, PlayerViewState } from './types/game';
import type { NanaPlayerViewState } from './types/nana';
import type { NinjaPlayerViewState } from './types/ninja';
import type { UnoPlayerViewState } from './types/uno';
import './App.css';

// Code-split each game's UI & CSS so players only download the game they actually enter!
const WaitingRoom = lazy(() =>
  import('./components/WaitingRoom').then((m) => ({ default: m.WaitingRoom }))
);
const GameTable = lazy(() =>
  import('./components/GameTable').then((m) => ({ default: m.GameTable }))
);
const BangWaitingRoom = lazy(() =>
  import('./components/BangWaitingRoom').then((m) => ({ default: m.BangWaitingRoom }))
);
const BangTable = lazy(() =>
  import('./components/BangTable').then((m) => ({ default: m.BangTable }))
);
const UnoWaitingRoom = lazy(() =>
  import('./components/UnoWaitingRoom').then((m) => ({ default: m.UnoWaitingRoom }))
);
const UnoTable = lazy(() =>
  import('./components/UnoTable').then((m) => ({ default: m.UnoTable }))
);
const NinjaWaitingRoom = lazy(() =>
  import('./components/NinjaWaitingRoom').then((m) => ({ default: m.NinjaWaitingRoom }))
);
const NinjaTable = lazy(() =>
  import('./components/NinjaTable').then((m) => ({ default: m.NinjaTable }))
);
const NanaWaitingRoom = lazy(() =>
  import('./components/NanaWaitingRoom').then((m) => ({ default: m.NanaWaitingRoom }))
);
const NanaTable = lazy(() =>
  import('./components/NanaTable').then((m) => ({ default: m.NanaTable }))
);
const AvalonWaitingRoom = lazy(() =>
  import('./components/AvalonWaitingRoom').then((m) => ({ default: m.AvalonWaitingRoom }))
);
const AvalonTable = lazy(() =>
  import('./components/AvalonTable').then((m) => ({ default: m.AvalonTable }))
);
const SplendorWaitingRoom = lazy(() =>
  import('./components/SplendorWaitingRoom').then((m) => ({ default: m.SplendorWaitingRoom }))
);
const SplendorTable = lazy(() =>
  import('./components/SplendorTable').then((m) => ({ default: m.SplendorTable }))
);
const SkullWaitingRoom = lazy(() =>
  import('./components/SkullWaitingRoom').then((m) => ({ default: m.SkullWaitingRoom }))
);
const SkullTable = lazy(() =>
  import('./components/SkullTable').then((m) => ({ default: m.SkullTable }))
);
const SideEffectsWaitingRoom = lazy(() =>
  import('./components/SideEffectsWaitingRoom').then((m) => ({ default: m.SideEffectsWaitingRoom }))
);
const SideEffectsTable = lazy(() =>
  import('./components/SideEffectsTable').then((m) => ({ default: m.SideEffectsTable }))
);
const RoomChatWidget = lazy(() =>
  import('./components/RoomChatWidget').then((m) => ({ default: m.RoomChatWidget }))
);

function LoadingFallback() {
  return <div className="lazy-loading-screen">🎲 Đang tải bàn chơi...</div>;
}

export function App() {
  const ekHubRef = useRef<GameHubClient | null>(null);
  const bangHubRef = useRef<BangHubClient | null>(null);
  const unoHubRef = useRef<UnoHubClient | null>(null);
  const ninjaHubRef = useRef<NinjaHubClient | null>(null);
  const nanaHubRef = useRef<NanaHubClient | null>(null);
  const avalonHubRef = useRef<AvalonHubClient | null>(null);
  const splendorHubRef = useRef<SplendorHubClient | null>(null);
  const skullHubRef = useRef<SkullHubClient | null>(null);
  const sideEffectsHubRef = useRef<SideEffectsHubClient | null>(null);

  const [ekState, setEkState] = useState<PlayerViewState | null>(null);
  const [bangState, setBangState] = useState<BangPlayerViewState | null>(null);
  const [unoState, setUnoState] = useState<UnoPlayerViewState | null>(null);
  const [ninjaState, setNinjaState] = useState<NinjaPlayerViewState | null>(null);
  const [nanaState, setNanaState] = useState<NanaPlayerViewState | null>(null);
  const [avalonState, setAvalonState] = useState<AvalonPlayerViewState | null>(null);
  const [splendorState, setSplendorState] = useState<SplendorPlayerViewState | null>(null);
  const [skullState, setSkullState] = useState<SkullPlayerViewState | null>(null);
  const [sideEffectsState, setSideEffectsState] = useState<SideEffectsPlayerViewState | null>(null);
  const [activeSession, setActiveSession] = useState<StoredGameSession | null>(null);
  const [signalRConnected, setSignalRConnected] = useState(false);
  const [busy, setBusy] = useState(false);
  const [errorMessage, setErrorMessage] = useState<string | null>(null);

  if (!ekHubRef.current) ekHubRef.current = new GameHubClient();
  if (!bangHubRef.current) bangHubRef.current = new BangHubClient();
  if (!unoHubRef.current) unoHubRef.current = new UnoHubClient();
  if (!ninjaHubRef.current) ninjaHubRef.current = new NinjaHubClient();
  if (!nanaHubRef.current) nanaHubRef.current = new NanaHubClient();
  if (!avalonHubRef.current) avalonHubRef.current = new AvalonHubClient();
  if (!splendorHubRef.current) splendorHubRef.current = new SplendorHubClient();
  if (!skullHubRef.current) skullHubRef.current = new SkullHubClient();
  if (!sideEffectsHubRef.current) sideEffectsHubRef.current = new SideEffectsHubClient();

  const connectWithSession = useCallback(async (session: StoredGameSession) => {
    setBusy(true);
    setErrorMessage(null);
    try {
      await ekHubRef.current!.disconnect();
      await bangHubRef.current!.disconnect();
      await unoHubRef.current!.disconnect();
      await ninjaHubRef.current!.disconnect();
      await nanaHubRef.current!.disconnect();
      await avalonHubRef.current!.disconnect();
      await splendorHubRef.current!.disconnect();
      await skullHubRef.current!.disconnect();
      await sideEffectsHubRef.current!.disconnect();
      setEkState(null);
      setBangState(null);
      setUnoState(null);
      setNinjaState(null);
      setNanaState(null);
      setAvalonState(null);
      setSplendorState(null);
      setSkullState(null);
      setSideEffectsState(null);
      setActiveSession(session);

      if (session.gameType === 'bang') {
        const result = await bangHubRef.current!.connect(
          session,
          (nextState) => {
            setBangState(nextState);
            setErrorMessage(null);
          },
          (connected) => setSignalRConnected(connected)
        );
        if (!result.ok) {
          clearRoomSession();
          setBangState(null);
          setActiveSession(null);
          setErrorMessage(result.error ?? 'Không thể kết nối vào phòng BANG!.');
          await bangHubRef.current!.disconnect();
        }
      } else if (session.gameType === 'uno') {
        const result = await unoHubRef.current!.connect(
          session,
          (nextState) => {
            setUnoState(nextState);
            setErrorMessage(null);
          },
          (connected) => setSignalRConnected(connected)
        );
        if (!result.ok) {
          clearRoomSession();
          setUnoState(null);
          setActiveSession(null);
          setErrorMessage(result.error ?? 'Không thể kết nối vào phòng UNO!.');
          await unoHubRef.current!.disconnect();
        }
      } else if (session.gameType === 'ninja') {
        const result = await ninjaHubRef.current!.connect(
          session,
          (nextState) => {
            setNinjaState(nextState);
            setErrorMessage(null);
          },
          (connected) => setSignalRConnected(connected)
        );
        if (!result.ok) {
          clearRoomSession();
          setNinjaState(null);
          setActiveSession(null);
          setErrorMessage(result.error ?? 'Không thể kết nối vào phòng Ninja.');
          await ninjaHubRef.current!.disconnect();
        }
      } else if (session.gameType === 'nana') {
        const result = await nanaHubRef.current!.connect(
          session,
          (nextState) => {
            setNanaState(nextState);
            setErrorMessage(null);
          },
          (connected) => setSignalRConnected(connected)
        );
        if (!result.ok) {
          clearRoomSession();
          setNanaState(null);
          setActiveSession(null);
          setErrorMessage(result.error ?? 'Không thể kết nối vào phòng Nana.');
          await nanaHubRef.current!.disconnect();
        }
      } else if (session.gameType === 'avalon') {
        const result = await avalonHubRef.current!.connect(
          session,
          (nextState) => {
            setAvalonState(nextState);
            setErrorMessage(null);
          },
          (connected) => setSignalRConnected(connected)
        );
        if (!result.ok) {
          clearRoomSession();
          setAvalonState(null);
          setActiveSession(null);
          setErrorMessage(result.error ?? 'Không thể kết nối vào phòng Avalon.');
          await avalonHubRef.current!.disconnect();
        }
      } else if (session.gameType === 'splendor') {
        const result = await splendorHubRef.current!.connect(
          session,
          (nextState) => {
            setSplendorState(nextState);
            setErrorMessage(null);
          },
          (connected) => setSignalRConnected(connected)
        );
        if (!result.ok) {
          clearRoomSession();
          setSplendorState(null);
          setActiveSession(null);
          setErrorMessage(result.error ?? 'Không thể kết nối vào phòng Splendor.');
          await splendorHubRef.current!.disconnect();
        }
      } else if (session.gameType === 'skull') {
        const result = await skullHubRef.current!.connect(
          session,
          (nextState) => {
            setSkullState(nextState);
            setErrorMessage(null);
          },
          (connected) => setSignalRConnected(connected)
        );
        if (!result.ok) {
          clearRoomSession();
          setSkullState(null);
          setActiveSession(null);
          setErrorMessage(result.error ?? 'Không thể kết nối vào phòng Skull.');
          await skullHubRef.current!.disconnect();
        }
      } else if (session.gameType === 'side-effects') {
        const result = await sideEffectsHubRef.current!.connect(
          session,
          (nextState) => {
            setSideEffectsState(nextState);
            setErrorMessage(null);
          },
          (connected) => setSignalRConnected(connected)
        );
        if (!result.ok) {
          clearRoomSession();
          setSideEffectsState(null);
          setActiveSession(null);
          setErrorMessage(result.error ?? 'Không thể kết nối vào phòng Side Effects.');
          await sideEffectsHubRef.current!.disconnect();
        }
      } else {
        const result = await ekHubRef.current!.connect(
          session,
          (nextState) => {
            setEkState(nextState);
            setErrorMessage(null);
          },
          (connected) => setSignalRConnected(connected)
        );
        if (!result.ok) {
          clearRoomSession();
          setEkState(null);
          setActiveSession(null);
          setErrorMessage(result.error ?? 'Không thể kết nối vào phòng.');
          await ekHubRef.current!.disconnect();
        }
      }
    } catch (error) {
      setErrorMessage(
        `${error instanceof Error ? error.message : 'Lỗi kết nối SignalR.'} — Bạn có thể tải lại trang (F5) để tự kết nối lại, hoặc nhập lại tên cũ + mã phòng.`
      );
      // Do NOT clearRoomSession() on transient network error so F5 can auto-reconnect!
      setEkState(null);
      setBangState(null);
      setUnoState(null);
      setNinjaState(null);
      setNanaState(null);
      setAvalonState(null);
      setSplendorState(null);
      setSkullState(null);
      setSideEffectsState(null);
      setActiveSession(null);
    } finally {
      setBusy(false);
    }
  }, []);

  useEffect(() => {
    const saved = loadRoomSession();
    if (saved) {
      void connectWithSession(saved);
    }
    return () => {
      void ekHubRef.current?.disconnect();
      void bangHubRef.current?.disconnect();
      void unoHubRef.current?.disconnect();
      void ninjaHubRef.current?.disconnect();
      void nanaHubRef.current?.disconnect();
      void avalonHubRef.current?.disconnect();
      void splendorHubRef.current?.disconnect();
      void skullHubRef.current?.disconnect();
      void sideEffectsHubRef.current?.disconnect();
    };
  }, [connectWithSession]);

  const handleCreateRoom = async (displayName: string, gameType: GameKind) => {
    setBusy(true);
    setErrorMessage(null);
    try {
      const session = await createRoom(displayName, gameType);
      saveRoomSession(session);
      await connectWithSession(session);
    } catch (error) {
      setErrorMessage(error instanceof Error ? error.message : 'Không thể tạo phòng.');
      setBusy(false);
    }
  };

  const handleJoinRoom = async (roomCode: string, displayName: string, gameType: GameKind) => {
    setBusy(true);
    setErrorMessage(null);
    try {
      const session = await joinRoom(roomCode, displayName, gameType);
      saveRoomSession(session);
      await connectWithSession(session);
    } catch (error) {
      setErrorMessage(error instanceof Error ? error.message : 'Không thể vào phòng.');
      setBusy(false);
    }
  };

  const handleLeaveRoom = async () => {
    clearRoomSession();
    await ekHubRef.current?.disconnect();
    await bangHubRef.current?.disconnect();
    await unoHubRef.current?.disconnect();
    await ninjaHubRef.current?.disconnect();
    await nanaHubRef.current?.disconnect();
    await avalonHubRef.current?.disconnect();
    await splendorHubRef.current?.disconnect();
    await skullHubRef.current?.disconnect();
    await sideEffectsHubRef.current?.disconnect();
    setEkState(null);
    setBangState(null);
    setUnoState(null);
    setNinjaState(null);
    setNanaState(null);
    setAvalonState(null);
    setSplendorState(null);
    setSkullState(null);
    setSideEffectsState(null);
    setActiveSession(null);
    setSignalRConnected(false);
    setErrorMessage(null);
  };

  const handleHubResult = (res: HubActionResult) => {
    if (!res.ok) {
      setErrorMessage(res.error ?? 'Thao tác không hợp lệ.');
    } else {
      setErrorMessage(null);
    }
  };

  const chatOverlay = activeSession ? (
    <Suspense fallback={null}>
      <RoomChatWidget
        roomKey={`${activeSession.gameType}:${activeSession.roomCode}`}
        playerId={activeSession.playerId}
        displayName={activeSession.displayName}
      />
    </Suspense>
  ) : null;

  if (sideEffectsState) {
    return (
      <>
        <Suspense fallback={<LoadingFallback />}>
          {sideEffectsState.phase === 'WaitingForPlayers' ? (
            <SideEffectsWaitingRoom
              state={sideEffectsState}
              signalRConnected={signalRConnected}
              errorMessage={errorMessage}
              onStartGame={async () =>
                handleHubResult(await sideEffectsHubRef.current!.startGame())
              }
              onAddBot={async () => handleHubResult(await sideEffectsHubRef.current!.addBot())}
              onRemoveBot={async (botId) =>
                handleHubResult(await sideEffectsHubRef.current!.removeBot(botId))
              }
              onLeaveRoom={handleLeaveRoom}
            />
          ) : (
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
                handleHubResult(
                  await sideEffectsHubRef.current!.acceptTrade(tradeId, returnCardId)
                )
              }
              onDeclineTrade={async (tradeId) =>
                handleHubResult(await sideEffectsHubRef.current!.declineTrade(tradeId))
              }
              onRestartGame={async () =>
                handleHubResult(await sideEffectsHubRef.current!.restartGame())
              }
              onLeaveRoom={handleLeaveRoom}
            />
          )}
        </Suspense>
        {chatOverlay}
      </>
    );
  }

  if (skullState) {
    return (
      <>
        <Suspense fallback={<LoadingFallback />}>
          {skullState.phase === 'WaitingForPlayers' ? (
            <SkullWaitingRoom
              state={skullState}
              signalRConnected={signalRConnected}
              errorMessage={errorMessage}
              onStartGame={async () => handleHubResult(await skullHubRef.current!.startGame())}
              onAddBot={async () => handleHubResult(await skullHubRef.current!.addBot())}
              onRemoveBot={async (botId) =>
                handleHubResult(await skullHubRef.current!.removeBot(botId))
              }
              onLeaveRoom={handleLeaveRoom}
            />
          ) : (
            <SkullTable
              state={skullState}
              signalRConnected={signalRConnected}
              errorMessage={errorMessage}
              onPlaceDisc={async (disc) =>
                handleHubResult(await skullHubRef.current!.placeDisc(disc))
              }
              onPlaceBid={async (bid) =>
                handleHubResult(await skullHubRef.current!.placeBid(bid))
              }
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
              onLeaveRoom={handleLeaveRoom}
            />
          )}
        </Suspense>
        {chatOverlay}
      </>
    );
  }

  if (splendorState) {
    return (
      <>
        <Suspense fallback={<LoadingFallback />}>
          {splendorState.phase === 'WaitingForPlayers' ? (
            <SplendorWaitingRoom
              state={splendorState}
              signalRConnected={signalRConnected}
              errorMessage={errorMessage}
              onStartGame={async () => handleHubResult(await splendorHubRef.current!.startGame())}
              onAddBot={async () => handleHubResult(await splendorHubRef.current!.addBot())}
              onRemoveBot={async (botId) =>
                handleHubResult(await splendorHubRef.current!.removeBot(botId))
              }
              onLeaveRoom={handleLeaveRoom}
            />
          ) : (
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
              onRestartGame={async () =>
                handleHubResult(await splendorHubRef.current!.restartGame())
              }
              onLeaveRoom={handleLeaveRoom}
            />
          )}
        </Suspense>
        {chatOverlay}
      </>
    );
  }

  if (avalonState) {
    return (
      <>
        <Suspense fallback={<LoadingFallback />}>
          {avalonState.phase === 'WaitingForPlayers' ? (
            <AvalonWaitingRoom
              state={avalonState}
              signalRConnected={signalRConnected}
              errorMessage={errorMessage}
              onStartGame={async () => handleHubResult(await avalonHubRef.current!.startGame())}
              onAddBot={async () => handleHubResult(await avalonHubRef.current!.addBot())}
              onRemoveBot={async (botId) =>
                handleHubResult(await avalonHubRef.current!.removeBot(botId))
              }
              onLeaveRoom={handleLeaveRoom}
            />
          ) : (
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
              onRestartGame={async () => handleHubResult(await avalonHubRef.current!.restartGame())}
              onLeaveRoom={handleLeaveRoom}
            />
          )}
        </Suspense>
        {chatOverlay}
      </>
    );
  }

  if (nanaState) {
    return (
      <>
        <Suspense fallback={<LoadingFallback />}>
          {nanaState.phase === 'WaitingForPlayers' ? (
            <NanaWaitingRoom
              state={nanaState}
              signalRConnected={signalRConnected}
              errorMessage={errorMessage}
              onStartGame={async () => handleHubResult(await nanaHubRef.current!.startGame())}
              onAddBot={async () => handleHubResult(await nanaHubRef.current!.addBot())}
              onRemoveBot={async (botId) =>
                handleHubResult(await nanaHubRef.current!.removeBot(botId))
              }
              onLeaveRoom={handleLeaveRoom}
            />
          ) : (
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
              onLeaveRoom={handleLeaveRoom}
            />
          )}
        </Suspense>
        {chatOverlay}
      </>
    );
  }

  if (ninjaState) {
    return (
      <>
        <Suspense fallback={<LoadingFallback />}>
          {ninjaState.phase === 'WaitingForPlayers' ? (
            <NinjaWaitingRoom
              state={ninjaState}
              signalRConnected={signalRConnected}
              errorMessage={errorMessage}
              onStartGame={async () => handleHubResult(await ninjaHubRef.current!.startGame())}
              onAddBot={async () => handleHubResult(await ninjaHubRef.current!.addBot())}
              onRemoveBot={async (botId) =>
                handleHubResult(await ninjaHubRef.current!.removeBot(botId))
              }
              onLeaveRoom={handleLeaveRoom}
            />
          ) : (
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
              onPassNightStep={async () =>
                handleHubResult(await ninjaHubRef.current!.passNightStep())
              }
              onResolveShinobiDecision={async (kill) =>
                handleHubResult(await ninjaHubRef.current!.resolveShinobiDecision(kill))
              }
              onStartNextRound={async () =>
                handleHubResult(await ninjaHubRef.current!.startNextRound())
              }
              onRestartGame={async () => handleHubResult(await ninjaHubRef.current!.restartGame())}
              onLeaveRoom={handleLeaveRoom}
            />
          )}
        </Suspense>
        {chatOverlay}
      </>
    );
  }

  if (unoState) {
    return (
      <>
        <Suspense fallback={<LoadingFallback />}>
          {unoState.phase === 'WaitingForPlayers' ? (
            <UnoWaitingRoom
              state={unoState}
              signalRConnected={signalRConnected}
              errorMessage={errorMessage}
              onStartGame={async () => handleHubResult(await unoHubRef.current!.startGame())}
              onAddBot={async () => handleHubResult(await unoHubRef.current!.addBot())}
              onRemoveBot={async (botId) =>
                handleHubResult(await unoHubRef.current!.removeBot(botId))
              }
              onLeaveRoom={handleLeaveRoom}
            />
          ) : (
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
              onLeaveRoom={handleLeaveRoom}
            />
          )}
        </Suspense>
        {chatOverlay}
      </>
    );
  }

  if (bangState) {
    return (
      <>
        <Suspense fallback={<LoadingFallback />}>
          {bangState.phase === 'WaitingForPlayers' ? (
            <BangWaitingRoom
              state={bangState}
              signalRConnected={signalRConnected}
              errorMessage={errorMessage}
              onStartGame={async () => handleHubResult(await bangHubRef.current!.startGame())}
              onAddBot={async () => handleHubResult(await bangHubRef.current!.addBot())}
              onRemoveBot={async (botId) =>
                handleHubResult(await bangHubRef.current!.removeBot(botId))
              }
              onLeaveRoom={handleLeaveRoom}
            />
          ) : (
            <BangTable
              state={bangState}
              signalRConnected={signalRConnected}
              errorMessage={errorMessage}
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
              onRestartGame={async () => handleHubResult(await bangHubRef.current!.restartGame())}
              onLeaveRoom={handleLeaveRoom}
            />
          )}
        </Suspense>
        {chatOverlay}
      </>
    );
  }

  if (ekState) {
    return (
      <>
        <Suspense fallback={<LoadingFallback />}>
          {ekState.phase === 'WaitingForPlayers' ? (
            <WaitingRoom
              state={ekState}
              signalRConnected={signalRConnected}
              errorMessage={errorMessage}
              onStartGame={async () => handleHubResult(await ekHubRef.current!.startGame())}
              onAddBot={async () => handleHubResult(await ekHubRef.current!.addBot())}
              onRemoveBot={async (botId) =>
                handleHubResult(await ekHubRef.current!.removeBot(botId))
              }
              onLeaveRoom={handleLeaveRoom}
            />
          ) : (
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
              onLeaveRoom={handleLeaveRoom}
            />
          )}
        </Suspense>
        {chatOverlay}
      </>
    );
  }

  return (
    <LobbyScreen
      busy={busy}
      errorMessage={errorMessage}
      onCreateRoom={handleCreateRoom}
      onJoinRoom={handleJoinRoom}
    />
  );
}

export default App;

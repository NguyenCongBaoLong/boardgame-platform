import { useCallback, useEffect, useRef, useState } from 'react';
import { BangTable } from './components/BangTable';
import { BangWaitingRoom } from './components/BangWaitingRoom';
import { GameTable } from './components/GameTable';
import { LobbyScreen } from './components/LobbyScreen';
import { WaitingRoom } from './components/WaitingRoom';
import { BangHubClient } from './services/bangHubClient';
import { GameHubClient } from './services/gameHubClient';
import {
  clearRoomSession,
  createRoom,
  joinRoom,
  loadRoomSession,
  saveRoomSession,
  type GameKind,
  type StoredGameSession,
} from './services/roomApi';
import type { BangPlayerViewState } from './types/bang';
import type { HubActionResult, PlayerViewState } from './types/game';
import './App.css';
import './bang.css';

export function App() {
  const ekHubRef = useRef<GameHubClient | null>(null);
  const bangHubRef = useRef<BangHubClient | null>(null);

  const [ekState, setEkState] = useState<PlayerViewState | null>(null);
  const [bangState, setBangState] = useState<BangPlayerViewState | null>(null);
  const [signalRConnected, setSignalRConnected] = useState(false);
  const [busy, setBusy] = useState(false);
  const [errorMessage, setErrorMessage] = useState<string | null>(null);

  if (!ekHubRef.current) ekHubRef.current = new GameHubClient();
  if (!bangHubRef.current) bangHubRef.current = new BangHubClient();

  const connectWithSession = useCallback(async (session: StoredGameSession) => {
    setBusy(true);
    setErrorMessage(null);
    try {
      await ekHubRef.current!.disconnect();
      await bangHubRef.current!.disconnect();
      setEkState(null);
      setBangState(null);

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
          setErrorMessage(result.error ?? 'Không thể kết nối vào phòng BANG!.');
          await bangHubRef.current!.disconnect();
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
          setErrorMessage(result.error ?? 'Không thể kết nối vào phòng.');
          await ekHubRef.current!.disconnect();
        }
      }
    } catch (error) {
      setErrorMessage(error instanceof Error ? error.message : 'Lỗi kết nối SignalR.');
      clearRoomSession();
      setEkState(null);
      setBangState(null);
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
    setEkState(null);
    setBangState(null);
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

  // BANG! Views
  if (bangState) {
    if (bangState.phase === 'WaitingForPlayers') {
      return (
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
      );
    }

    return (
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
        onRespondTakeHit={async () => handleHubResult(await bangHubRef.current!.respondTakeHit())}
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
    );
  }

  // Exploding Kittens Views
  if (ekState) {
    if (ekState.phase === 'WaitingForPlayers') {
      return (
        <WaitingRoom
          state={ekState}
          signalRConnected={signalRConnected}
          errorMessage={errorMessage}
          onStartGame={async () => handleHubResult(await ekHubRef.current!.startGame())}
          onAddBot={async () => handleHubResult(await ekHubRef.current!.addBot())}
          onRemoveBot={async (botId) => handleHubResult(await ekHubRef.current!.removeBot(botId))}
          onLeaveRoom={handleLeaveRoom}
        />
      );
    }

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
        onLeaveRoom={handleLeaveRoom}
      />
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

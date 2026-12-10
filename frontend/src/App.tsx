import { useCallback, useEffect, useRef, useState } from 'react';
import { GameTable } from './components/GameTable';
import { LobbyScreen } from './components/LobbyScreen';
import { WaitingRoom } from './components/WaitingRoom';
import { GameHubClient } from './services/gameHubClient';
import {
  clearRoomSession,
  createRoom,
  joinRoom,
  loadRoomSession,
  saveRoomSession,
} from './services/roomApi';
import type { HubActionResult, PlayerViewState, RoomAuthSession } from './types/game';
import './App.css';

export function App() {
  const hubRef = useRef<GameHubClient | null>(null);
  const [gameState, setGameState] = useState<PlayerViewState | null>(null);
  const [signalRConnected, setSignalRConnected] = useState(false);
  const [busy, setBusy] = useState(false);
  const [errorMessage, setErrorMessage] = useState<string | null>(null);

  if (!hubRef.current) {
    hubRef.current = new GameHubClient();
  }

  const connectWithSession = useCallback(async (session: RoomAuthSession) => {
    setBusy(true);
    setErrorMessage(null);
    try {
      const result = await hubRef.current!.connect(
        session,
        (nextState) => {
          setGameState(nextState);
          setErrorMessage(null);
        },
        (connected) => setSignalRConnected(connected)
      );

      if (!result.ok) {
        clearRoomSession();
        setGameState(null);
        setErrorMessage(result.error ?? 'Không thể kết nối vào phòng.');
        await hubRef.current!.disconnect();
      }
    } catch (error) {
      const msg = error instanceof Error ? error.message : 'Lỗi kết nối SignalR.';
      setErrorMessage(msg);
      clearRoomSession();
      setGameState(null);
    } finally {
      setBusy(false);
    }
  }, []);

  // Auto-reconnect on tab refresh if session exists in sessionStorage
  useEffect(() => {
    const saved = loadRoomSession();
    if (saved) {
      void connectWithSession(saved);
    }
    return () => {
      void hubRef.current?.disconnect();
    };
  }, [connectWithSession]);

  const handleCreateRoom = async (displayName: string) => {
    setBusy(true);
    setErrorMessage(null);
    try {
      const session = await createRoom(displayName);
      saveRoomSession(session);
      await connectWithSession(session);
    } catch (error) {
      setErrorMessage(error instanceof Error ? error.message : 'Không thể tạo phòng.');
      setBusy(false);
    }
  };

  const handleJoinRoom = async (roomCode: string, displayName: string) => {
    setBusy(true);
    setErrorMessage(null);
    try {
      const session = await joinRoom(roomCode, displayName);
      saveRoomSession(session);
      await connectWithSession(session);
    } catch (error) {
      setErrorMessage(error instanceof Error ? error.message : 'Không thể vào phòng.');
      setBusy(false);
    }
  };

  const handleLeaveRoom = async () => {
    clearRoomSession();
    await hubRef.current?.disconnect();
    setGameState(null);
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

  if (!gameState) {
    return (
      <LobbyScreen
        busy={busy}
        errorMessage={errorMessage}
        onCreateRoom={handleCreateRoom}
        onJoinRoom={handleJoinRoom}
      />
    );
  }

  if (gameState.phase === 'WaitingForPlayers') {
    return (
      <WaitingRoom
        state={gameState}
        signalRConnected={signalRConnected}
        errorMessage={errorMessage}
        onStartGame={async () => handleHubResult(await hubRef.current!.startGame())}
        onLeaveRoom={handleLeaveRoom}
      />
    );
  }

  return (
    <GameTable
      state={gameState}
      signalRConnected={signalRConnected}
      errorMessage={errorMessage}
      onPlayCards={async (cardIds) => handleHubResult(await hubRef.current!.playCards(cardIds))}
      onDrawCard={async () => handleHubResult(await hubRef.current!.drawCard())}
      onPlayNope={async (nopeCardId) => handleHubResult(await hubRef.current!.playNope(nopeCardId))}
      onPassNope={async () => handleHubResult(await hubRef.current!.passNope())}
      onSelectTarget={async (targetId) =>
        handleHubResult(await hubRef.current!.selectTarget(targetId))
      }
      onGiveFavorCard={async (cardId) =>
        handleHubResult(await hubRef.current!.giveFavorCard(cardId))
      }
      onResolveThreeOfAKind={async (targetId, cardType) =>
        handleHubResult(await hubRef.current!.resolveThreeOfAKind(targetId, cardType))
      }
      onPickDiscardCard={async (cardId) =>
        handleHubResult(await hubRef.current!.pickDiscardCard(cardId))
      }
      onReinsertBomb={async (idx) =>
        handleHubResult(await hubRef.current!.reinsertExplodingKitten(idx))
      }
      onRestartGame={async () => handleHubResult(await hubRef.current!.restartGame())}
      onLeaveRoom={handleLeaveRoom}
    />
  );
}

export default App;

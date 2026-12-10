# Board Game Platform - Architecture & MVP Spec

## 1. Tech Stack
- Backend: ASP.NET Core Web API + SignalR (C#), deploy on Render (Free Web Service).
- Frontend: React + TypeScript + Vite, deploy on Cloudflare Pages.
- Database: PostgreSQL on Supabase (Connection Pooler).

## 2. Core Principles
- Server is the Single Source of Truth for all game states.
- Clients only send player intents (commands) and receive projected states (hidden hands/deck order are stripped).
- Every state change increments `stateVersion` and persists a compact JSON snapshot to PostgreSQL for crash/restart recovery.

## 3. First Game: Exploding Kittens (Mèo Nổ)
- Phases: WAITING_FOR_PLAYERS, TURN_ACTION_WINDOW, REACTION_WINDOW_NOPE, PENDING_CHOICE_TARGET, PENDING_CHOICE_DEFUSE, PLAYER_ELIMINATED, GAME_OVER.
- Core MVP Cards: Exploding Kitten, Defuse, Nope, Skip, Attack, Shuffle, See The Future, Favor, Cat Cards (2-of-a-kind steal).
# Agent Working Rules
- Always read `docs/architecture.md` before creating or modifying modules.
- Keep game rules inside pure C# domain classes (`backend/src/GameEngine`) with unit tests, decoupled from SignalR hubs.
- Never hardcode database passwords, API keys, or secrets; read from environment variables.
- After finishing each task, run unit tests and summarize changed files.
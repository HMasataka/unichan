# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [0.5.0] - 2026-03-12

### Added
- `UnichanSettings` (`ScriptableSingleton`) for persistent per-project configuration (port, auto-start, log level)
- Project Settings UI (`Project Settings > Unichan`) for server configuration, status display, and auth token copy
- SSE transport fallback (`GET /sse`, `POST /message`) for MCP 2024-11-05 clients
- `LogLevel` enum (Off / Error / Info / Verbose) with live log level control via `RequestLogger.CurrentLogLevel`
- `ServerLifecycleManager.IsRunning`, `CurrentPort`, `GetAuthToken()`, `SetLogLevel()` public API
- Migration from `EditorPrefs` to `ScriptableSingleton` for settings persistence
- `WasRunningPrefKey` migrated from `EditorPrefs` to `SessionState` (auto-cleared on editor exit)

## [0.4.0] - 2026-03-12

### Added
- `SlidingWindowRateLimiter` with configurable window size and request limit
- `RequestLogger` for request/response logging to file and Unity console
- `EditorStateGuard` to detect busy editor states (play mode, compiling, etc.)
- `get_hierarchy` performance optimization with configurable depth and node limits

### Changed
- `tools/call` rate-limited by sliding window; returns `-32005` when exceeded

## [0.3.0] - 2026-03-12

### Added
- `create_gameobject` — create a new GameObject by name and optional parent path
- `delete_gameobject` — delete a GameObject by hierarchy path
- `rename_gameobject` — rename a GameObject in the hierarchy
- `reparent_gameobject` — move a GameObject to a new parent
- `duplicate_gameobject` — duplicate a GameObject with all its children
- `add_component` — add a component to a GameObject by type name
- `remove_component` — remove a component from a GameObject by type name
- `set_serialized_field` — set a serialized field value on a component
- `get_serialized_field` — get a serialized field value from a component
- Full Undo integration for all mutating operations

## [0.2.0] - 2026-03-12

### Added
- `MainThreadDispatcher` for safe Unity API calls from background threads
- Bearer token authentication (`Authorization: Bearer <token>`) with `.unichan-auth` file
- `get_hierarchy` — returns the scene object hierarchy as a JSON tree
- `get_gameobject_info` — returns detailed info (components, transform) for a GameObject
- Domain reload recovery: server auto-restarts after script compilation

## [0.1.0] - 2026-03-11

### Added
- Embedded MCP server using `System.Net.HttpListener` (Streamable HTTP transport)
- JSON-RPC 2.0 router with `initialize`, `ping`, and `tools/list` handlers
- Auto-start on Unity Editor launch (configurable)
- Default port 8090

[0.5.0]: https://github.com/HMasataka/unichan/compare/v0.4.0...v0.5.0
[0.4.0]: https://github.com/HMasataka/unichan/compare/v0.3.0...v0.4.0
[0.3.0]: https://github.com/HMasataka/unichan/compare/v0.2.0...v0.3.0
[0.2.0]: https://github.com/HMasataka/unichan/compare/v0.1.0...v0.2.0
[0.1.0]: https://github.com/HMasataka/unichan/releases/tag/v0.1.0

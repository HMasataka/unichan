# ロードマップ: Unity Editor AI Agent Bridge (unichan)

## アーキテクチャ方針

Unity Editor 内に純 C# で MCP Server を実装する。外部プロセス不要、UPM パッケージのみで完結。

```
Claude Code <--Streamable HTTP (JSON-RPC 2.0)--> Unity Editor (embedded MCP Server in C#)
                POST /mcp, localhost:PORT
```

**4層アーキテクチャ**:

1. **Transport Layer**: `HttpListener` ベースの Streamable HTTP エンドポイント
2. **Protocol Layer**: JSON-RPC 2.0 ルーティング + MCP プロトコル処理
3. **Dispatch Layer**: `ConcurrentQueue` + `EditorApplication.update` + `TaskCompletionSource`
4. **Tool Execution Layer**: Unity API 呼び出し（全てメインスレッドで実行）

**SDK 戦略**: MCP C# SDK (ModelContextProtocol NuGet) を第一選択。Unity 互換性が判明しない場合は JSON-RPC 2.0 を自前実装（~1000行）。Phase 0 の PoC で判定。

**トランスポート**: Streamable HTTP を採用（MCP spec 2025-03-26+ 推奨）。Claude Code で動作しない場合は SSE にフォールバック。

**UPM パッケージ構成**:

```
unichan/
├── package.json
├── Editor/
│   ├── Unichan.Editor.asmdef
│   ├── Server/        (HttpTransportServer, MainThreadDispatcher, ServerLifecycleManager)
│   ├── Protocol/      (JsonRpcRouter, McpProtocolHandler, ToolRegistry)
│   ├── Tools/         (IMcpTool, GameObjectTools, ComponentTools, SerializedFieldTools, SceneTools)
│   ├── Security/      (AuthTokenManager, RateLimiter)
│   ├── Config/        (UnichanSettings)
│   └── UI/            (UnichanSettingsProvider)
├── Tests/Editor/
└── Plugins/           (SDK DLL群 ※SDK利用時のみ)
```

## v0.1 — PoC: MCP 接続確立 (1-2日)

**ゴール**: Claude Code から unichan に接続し、ping が返る。SDK 互換性を判定し以降の方針を確定。
**完動品としての価値**: MCP 接続の実証。SDK 利用可否判定により残り全工程の見積もりが確定する。

- [x] Task 0.1: UPM パッケージの骨格作成 — `package.json`, `Unichan.Editor.asmdef`, ディレクトリ構造を作成。Unity 2022.3 LTS でインポート・コンパイル可能な状態にする
- [x] Task 0.2: MCP C# SDK の Unity 互換性検証 — ModelContextProtocol.Core 1.1.0 と全依存 DLL を Plugins/ に配置し Unity 2022.3 でコンパイル可否を確認。HostBuilder パターンの統合可否を検証。結果に応じてフォールバック方針を決定（依存: Task 0.1）
- [x] Task 0.3: 最小 HTTP サーバー + ping Tool — `HttpListener` ベースの Streamable HTTP エンドポイント (`POST /mcp`) で `initialize`, `initialized`, `ping`, `tools/list` に応答。`[InitializeOnLoad]` で自動起動。デフォルトポート 8090。Task 0.2 の結果に応じて SDK ベースまたは自前実装。後続タスクの API インターフェース (`IMcpTool`, `ToolRegistry`) は SDK/自前実装いずれでも同一とする（依存: Task 0.1, Task 0.2）

> **判定基準**: `claude mcp add --transport http unichan http://localhost:8090/mcp` で接続し、ping が応答すること。Streamable HTTP が動作しない場合は SSE フォールバック (Task 4.2) を前倒しする。

## v0.2 — 基盤レイヤー + 読み取り系 Tool (1週間)

**ゴール**: Claude Code から Unity シーンの情報を取得できる。メインスレッドディスパッチ、認証、ドメインリロード対策の基盤が動作。
**完動品としての価値**: AI エージェントがシーンを「読む」ことができる。シーン理解に基づく会話が可能。

- [x] Task 1.1: MainThreadDispatcher の実装 — `ConcurrentQueue` + `EditorApplication.update` + `TaskCompletionSource` パターン。16ms フレーム時間制限、10秒タイムアウト、キュー長監視（100超過で警告）。ユニットテストを含む（依存: Task 0.3）
- [x] Task 1.2: 認証トークンとセキュリティ基盤 — `RandomNumberGenerator` でトークン生成、`EditorPrefs` + `.unichan-auth` ファイルに保存。`Authorization: Bearer {token}` ヘッダー検証。Origin 検証による DNS rebinding 対策。認証方式は `Authorization: Bearer` (RFC 6750) に統一する（依存: Task 0.3）
- [x] Task 1.3: ToolRegistry とエディタ状態ガード — `IMcpTool` インターフェース、Tool 登録・管理、`tools/list` 動的生成。`EditorStateGuard` でコンパイル中 / PlayMode 遷移中 / アセット更新中の操作拒否（`retryable: true`）。Prefab Isolation モード検出（依存: Task 0.3）
- [x] Task 1.4: get_hierarchy / get_gameobject_info Tool — `SceneManager.GetActiveScene().GetRootGameObjects()` から再帰ツリー構築。`depth`/`offset`/`limit` パラメータでページネーション。`get_gameobject_info` は全コンポーネント + SerializedField 一覧を返却（F-02「一覧取得」要件もこのツールで充足する）。ユニットテストを含む（依存: Task 1.1, Task 1.3）
- [x] Task 1.5: ドメインリロード対策 — 3層リカバリ: Layer 1 `beforeAssemblyReload` で graceful shutdown + 全アクティブ TCS のキャンセル + `EditorPrefs` 永続化、Layer 2 `[InitializeOnLoad]` + `delayCall` でプログレッシブリトライ (1s→2s→4s)、Layer 3 クライアント側再接続。ポート TIME_WAIT 時の別ポートフォールバック。認証トークン維持（依存: Task 1.1, Task 1.2）

> **判定基準**: Claude Code から「現在のシーンの構成を教えて」と指示し、ヒエラルキー情報が返ること。

## v0.3 — 書き込み系 Tool + Undo 統合 (1-2週間)

**ゴール**: Claude Code から Unity シーンの GameObject/コンポーネント/SerializedField を操作できる。全操作が Undo 対応。
**完動品としての価値**: AI エージェントがシーンを「読み書き」できる。シーン構築・コンポーネント設定・フィールド値設定が可能。

- [x] Task 2.1: GameObjectTools (F-01) — `create/delete/rename/reparent/duplicate_gameobject` の5操作。全操作で `Undo` API 使用、`Undo.SetCurrentGroupName("[unichan] ...")` でグループ化。`duplicate_gameobject` は `Object.Instantiate` + `Undo.RegisterCreatedObjectUndo` で実装。存在しないパスへのエラーハンドリング。ユニットテストを含む（依存: Task 1.1, Task 1.3）
- [x] Task 2.2: ComponentTools (F-02) — `add_component`, `remove_component` の2操作。型解決3段階: (1) `Type.GetType()` (2) `TypeCache.GetTypesDerivedFrom<Component>()` (3) レーベンシュタイン距離サジェスト。Undo 対応。**RequireComponent 制約チェック**: 削除対象が他コンポーネントに RequireComponent で参照されている場合はエラーを返す。**重複アタッチポリシー**: `DisallowMultipleComponent` 属性を持つ型は既存を返しスキップ、それ以外は重複追加を許可（Unity の標準挙動に準拠）。ユニットテストを含む（依存: Task 1.1, Task 1.3）
- [x] Task 2.3: SerializedFieldTools (F-03) — `set/get_serialized_field` の2操作。`SerializedObject` → `FindProperty` → 型別値設定 → `ApplyModifiedProperties`。対応9型: int, float, string, bool, enum, Vector2, Vector3, Vector4, Color。Undo 対応。**OnValidate() が呼ばれることを確認**（カスタム PropertyDrawer との整合性）。ユニットテストを含む（依存: Task 1.1, Task 1.3）

> **判定基準**: Claude Code に「Player に Rigidbody を追加して mass を 5 に設定して」と指示し実行される。Undo 1回で取り消せる。
> **注意**: v0.3 完了時点ではレート制限が未実装。テスト/開発環境以外での利用は非推奨。

## v0.4 — 品質強化 + パフォーマンス最適化 (1-2週間)

**ゴール**: 大規模シーン (10,000 GO) でのパフォーマンス要件達成。レート制限、操作ログ、エラーハンドリング強化。
**完動品としての価値**: プロダクション品質の MCP Server。大規模プロジェクトでも安定して使用可能。

- [ ] Task 3.1: パフォーマンス最適化 — `get_hierarchy` で 10,000 GO / 5秒以内を検証・達成。`StringBuilder` 直接構築、depth 制限、ページネーション最適化。テスト用シーンの自動生成スクリプトを含む。Stopwatch で計測しログ出力（依存: Task 1.4）
- [ ] Task 3.2: レート制限と操作ログ — `SlidingWindowRateLimiter` で 100ops/s 制限。超過時は JSON-RPC エラー (-32005)。全リクエスト/レスポンスをタイムスタンプ付きで `Debug.Log` + ファイルログに記録（依存: Task 0.3）
- [ ] Task 3.3: エラーハンドリング強化 — 全 Tool のエラーパスをレビュー。`retryable` フラグの適切な設定。Prefab Isolation モード中の警告。巨大 SerializedProperty ツリーのページネーション検証（依存: Task 2.1, Task 2.2, Task 2.3）

> **スコープ外の明示**: 「ファイルシステム操作のプロジェクト内限定（サンドボックス）」は、現スコープの Tool がファイルシステム書き込みを行わないため将来バージョンで実装する。

## v0.5 — 配布準備 + 設定 UI (1週間)

**ゴール**: UPM パッケージとして配布可能。Settings UI でサーバー管理可能。SSE フォールバック利用可能。
**完動品としての価値**: ユーザーが UPM でインストールし、設定 UI で管理し、Claude Code と接続して Unity シーンを AI 操作できる完成品。

- [ ] Task 4.1: UnichanSettings と Project Settings UI — `ScriptableSingleton<UnichanSettings>` でポート番号・自動起動・ログレベルを管理。`SettingsProvider` で Project Settings > Unichan に UI 表示。サーバー起動/停止、接続状態表示、認証トークンコピーボタン。`AuthTokenManager` (Task 1.2) と `ServerLifecycleManager` (Task 1.5) を利用する（依存: Task 1.5）
- [ ] Task 4.2: SSE トランスポートのフォールバック — `/sse` (GET) + `/message` (POST) の2エンドポイントを追加。`claude mcp add --transport sse` での接続に対応。Streamable HTTP と SSE の同時利用可能（依存: Task 0.3）
- [ ] Task 4.3: UPM パッケージ配布準備 — `CHANGELOG.md`, `LICENSE`, `README.md` 整備。Git URL インストール手順、`claude mcp add` 設定手順（認証トークン指定含む）、利用可能 Tool 一覧をドキュメント化（依存: 全タスク完了後）

## タスク依存関係

```
v0.1 PoC
  Task 0.1 (UPM骨格)
    └─> Task 0.2 (SDK互換性検証)
        └─> Task 0.3 (最小HTTPサーバー + ping)

v0.2 基盤 + 読み取り
  Task 0.3 ──┬─> Task 1.1 (MainThreadDispatcher)
             ├─> Task 1.2 (認証トークン)
             └─> Task 1.3 (ToolRegistry + EditorStateGuard)
  Task 1.1 ──┬─> Task 1.4 (get_hierarchy / get_gameobject_info)
  Task 1.3 ──┘
  Task 1.1 ──┬─> Task 1.5 (ドメインリロード対策)
  Task 1.2 ──┘

v0.3 書き込み系 Tool
  Task 1.1 ──┬─> Task 2.1 (GameObjectTools)
  Task 1.3 ──┤
             ├─> Task 2.2 (ComponentTools)
             └─> Task 2.3 (SerializedFieldTools)

v0.4 品質強化
  Task 1.4 ─────> Task 3.1 (パフォーマンス最適化)
  Task 0.3 ─────> Task 3.2 (レート制限 + 操作ログ)
  Task 2.1-2.3 ─> Task 3.3 (エラーハンドリング強化)

v0.5 配布準備
  Task 1.5 ─────> Task 4.1 (Settings UI)
  Task 0.3 ─────> Task 4.2 (SSE フォールバック)
  全タスク ──────> Task 4.3 (UPM 配布準備)
```

## Open Questions

- [ ] MCP C# SDK の Unity 2022.3 互換性 → Task 0.2 で判定（工数最大 +3.5日変動）
- [ ] Streamable HTTP の Claude Code 対応状況 → Task 0.3 で判定（不可なら SSE 前倒し）
- [ ] HttpListener の macOS/Linux 権限 → Task 0.3 で確認（localhost なら通常問題なし）
- [ ] UPM 配布方式 → Git URL を初期採用、scoped registry は将来検討
- [ ] UnityEngine.Object 参照型の SerializedField → v0.3 スコープ外、将来バージョンで対応
- [ ] 複数シーン (Multi-Scene Editing) → 現スコープは `GetActiveScene()` のみ、将来対応
- [ ] JSON-RPC batch request → 現スコープでは非対応、必要に応じて将来追加

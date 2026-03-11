# 仕様: Unity Editor AI Agent Bridge (純C# MCP Server)

## 技術コンテキスト

Unity Editor 内に MCP (Model Context Protocol) サーバーを純 C# で実装し、Claude Code などの AI エージェントから Unity のヒエラルキー操作・SerializedField 設定・コンポーネントアタッチ等をプログラマティックに制御可能にする。

### アーキテクチャ

```
Claude Code <--stdio/SSE--> Unity Editor (embedded MCP Server in C#)
```

外部プロセス（Go / Node.js / Python）を一切使わず、Unity Editor 内で MCP サーバーを完結させる。MCP C# SDK（[ModelContextProtocol NuGet](https://github.com/modelcontextprotocol/csharp-sdk), .NET Standard 2.0 対応）を活用する。

### 主要な技術的制約

- **メインスレッド制約**: Unity API はほぼ全てメインスレッドでのみ呼び出し可能。MCP リクエスト受信スレッドから `ConcurrentQueue` + `EditorApplication.update` + `TaskCompletionSource` パターンでメインスレッドにディスパッチする
- **ドメインリロード**: C# スクリプト変更時に AppDomain がリロードされ、全 static 変数がリセット・接続が切断される。`[InitializeOnLoad]` + `AssemblyReloadEvents` + `EditorPrefs` での3層リカバリが必要
- **MCP C# SDK の Unity 互換性**: .NET Standard 2.0 対応だが Unity Editor 内での動作は未検証。SSE (HttpListener) または stdio トランスポートの選択が必要
- **対象 Unity バージョン**: Unity 2022.3 LTS 以降。`SerializedProperty.boxedValue` 等の新 API が利用可能

### 既存の類似実装（参考）

| プロジェクト             | スタック            | 特徴                               |
| ------------------------ | ------------------- | ---------------------------------- |
| CoplayDev/unity-mcp      | Python + HTTP       | 36+ tools, 6.9k stars, Python 依存 |
| CoderGamester/mcp-unity  | Node.js + WebSocket | 35+ tools, Unity 6 必須            |
| IvanMurzak/Unity-MCP     | C# ASP.NET Core     | 50+ tools, .NET 9 依存             |
| nuskey8/UnityAgentClient | C# ACP              | ACP プロトコル（非 MCP）           |

いずれも外部ランタイム依存または Unity バージョン制約があり、純 C# Unity 内完結の MCP Server 実装は差別化ポイントとなる。

## 機能要件

### コア: ヒエラルキー操作 (F-01)

- [x] GameObject の生成（名前・親指定）
- [x] GameObject の削除
- [x] GameObject のリネーム
- [x] GameObject の親子関係変更 (Reparent)
- [x] GameObject の複製 (Duplicate)

### コア: コンポーネント操作 (F-02)

- [x] 指定 GameObject に任意の型のコンポーネントをアタッチ（Built-in + ユーザー定義 MonoBehaviour）
- [x] コンポーネントの削除
- [x] アタッチ済みコンポーネント一覧の取得

### コア: SerializedField 設定 (F-03)

- [x] int, float, string, bool, enum 型の SerializedField を設定
- [x] Vector2, Vector3, Vector4, Color 型の SerializedField を設定
- [x] SerializedProperty 経由での値読み戻し確認
- [x] `SerializedObject.ApplyModifiedProperties()` による永続化

### コア: シーン情報取得 (F-04)

- [x] 現在のシーンの全 GameObject ツリー（名前・親子関係）を構造化データで返却
- [x] 各 GameObject のアタッチ済みコンポーネント一覧を返却
- [x] 各コンポーネントの public / SerializeField の現在値を返却
- [x] 10,000 GameObject のシーンで 5 秒以内に取得完了

### コア: MCP 通信 (F-05)

- [x] MCP C# SDK を用いた MCP サーバーの Unity Editor 内ホスティング
- [x] SSE (Server-Sent Events / HttpListener) または stdio トランスポートの実装
- [x] Claude Code から `claude mcp add` で接続可能
- [x] JSON-RPC 2.0 準拠のリクエスト・レスポンス

### Undo 統合 (F-08)

- [x] 全操作が Unity の Undo システムに記録される
- [x] `Undo.RegisterCreatedObjectUndo` / `Undo.RecordObject` / `Undo.DestroyObjectImmediate` の適切な使用
- [x] AI の複数操作を `Undo.SetCurrentGroupName()` で論理単位にグループ化
- [x] Undo 1回で AI の論理操作単位が取り消せる

### ドメインリロード対策 (F-14)

- [x] `AssemblyReloadEvents.beforeAssemblyReload` で graceful shutdown + 状態永続化
- [x] `[InitializeOnLoad]` + `EditorApplication.delayCall` で自動再起動
- [x] `EditorPrefs` によるポート番号・稼働状態の永続化
- [x] プログレッシブリトライ（1s → 2s → 4s、最大3回）によるポート再取得
- [x] 典型的なリカバリ時間: ドメインリロード完了後 ~1 秒以内

### MCP Tool 定義

- [x] `create_gameobject` — GameObject の生成
- [x] `delete_gameobject` — GameObject の削除
- [x] `rename_gameobject` — GameObject のリネーム
- [x] `reparent_gameobject` — 親子関係の変更
- [x] `duplicate_gameobject` — GameObject の複製
- [x] `add_component` — コンポーネントのアタッチ
- [x] `remove_component` — コンポーネントの削除
- [x] `set_serialized_field` — SerializedField の値設定
- [x] `get_serialized_field` — SerializedField の値取得
- [x] `get_hierarchy` — シーンヒエラルキーの取得
- [x] `get_gameobject_info` — GameObject の詳細情報取得
- [x] `ping` — 接続確認

## 非機能要件

### パフォーマンス

- [x] 単一操作のレスポンスタイム: 500ms 以内（シーン情報取得は除く）
- [x] プラグイン待機時の CPU 使用率: 1% 以下
- [x] エディタのフレームレートに影響しない（メインスレッドディスパッチの 16ms フレーム制限）
- [x] 1 秒あたり最大 100 操作のレート制限

### セキュリティ

- [x] WebSocket / HTTP サーバーは `IPAddress.Loopback` (127.0.0.1) のみバインド
- [x] サーバー起動時にランダム認証トークンを生成し、`EditorPrefs` + 設定ファイルに保存
- [x] 全操作のリクエスト・レスポンスをタイムスタンプ付きでログに記録
- [x] ファイルシステム操作はプロジェクト内に限定

### 互換性

- [x] Unity 2022.3 LTS 以降を対象
- [x] URP / HDRP / Built-in 全てのレンダリングパイプラインで動作
- [x] Windows / macOS / Linux Editor に対応
- [x] Claude Code を主対象。MCP 準拠であれば Cursor, Windsurf 等も利用可能

### 信頼性

- [x] サーバー異常終了時にエディタが影響を受けない
- [x] 操作失敗時にシーンが中間状態で放置されない（Undo との統合）
- [x] `EditorApplication.isCompiling` / `EditorApplication.isPlayingOrWillChangePlaymode` チェックで不安定な状態での操作を 503 相当で拒否

### 配布

- [x] UPM (Unity Package Manager) パッケージとして配布
- [x] 外部ランタイム依存なし（Node.js / Python / Go 不要）
- [x] `package.json` + Assembly Definition (.asmdef) による適切なパッケージ構成

## エッジケース・リスク

### メインスレッド制約

- [x] MCP リクエスト受信スレッドから Unity API を直接呼ばない設計の徹底
- [x] `ConcurrentQueue` + `EditorApplication.update` + `TaskCompletionSource` パターンの実装

### ドメインリロード

- [x] C# スクリプト変更時の接続切断 → `[InitializeOnLoad]` での自動再起動
- [x] static 変数リセット → `EditorPrefs` / `SessionState` での状態復元
- [x] TCP ポートの TIME_WAIT → `Thread.Join()` でのポート解放保証 + ポート自動選択フォールバック

### エディタ状態

- [x] コンパイル中の操作要求 → 503 相当のエラーで拒否
- [x] Play モード遷移中の操作要求 → 拒否
- [x] Prefab Isolation モード中のヒエラルキー差異 → `PrefabStageUtility.GetCurrentPrefabStage()` での検出

### コンポーネント操作

- [x] 存在しない型の指定 → 利用可能な型リストのサジェストを含むエラーを返却
- [x] 同一コンポーネントの重複アタッチ → 冪等性ポリシーの定義（エラー or スキップ）
- [x] `RequireComponent` 依存関係の考慮

### SerializedField

- [ ] UnityEngine.Object 参照型（アセット参照）は Phase 1 スコープ外として明示
- [x] カスタム PropertyDrawer / OnValidate との整合性
- [x] 巨大な SerializedProperty ツリー → ページネーションまたは遅延読み込み

### MCP C# SDK

- [x] Unity Editor 内での動作検証（.NET Standard 2.0 互換性）
- [x] stdio トランスポートの Unity Editor プロセス起動方式との整合性確認
- [x] SSE (HttpListener) の Unity メインスレッド制約との整合性確認
- [x] SDK が Unity 互換でない場合のフォールバック: JSON-RPC 2.0 を自前実装

## Open Questions

- [x] MCP C# SDK (`ModelContextProtocol` NuGet) は Unity 2022.3 の .NET Standard 2.1 環境で動作するか？ → PoC で検証必要
- [x] トランスポート方式は SSE (HttpListener) vs stdio のどちらが Unity Editor と相性が良いか？ → PoC で検証必要
- [x] `claude mcp add` で Unity Editor 内蔵の MCP Server を登録する具体的な手順は？ → SSE の場合は URL 指定、stdio の場合は Unity Editor の起動コマンド指定が必要
- [x] websocket-sharp を使わずに純 .NET の `HttpListener` のみで MCP SSE トランスポートを実装可能か？
- [x] 同一コンポーネントの重複アタッチ要求時のポリシー: エラーを返すか、既存のものを返すか、重複追加するか？
- [x] UPM パッケージの scoped registry は使うか、Git URL 直接参照か？

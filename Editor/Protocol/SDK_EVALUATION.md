# MCP C# SDK Unity 互換性検証レポート

**作成日:** 2026-03-11
**対象 SDK:** ModelContextProtocol.Core 1.1.0
**対象 Unity バージョン:** Unity 2022.3 LTS
**判定結果:** **自前実装方針を採用**

---

## 1. 概要

ModelContextProtocol.Core 1.1.0 (MCP C# SDK) の Unity 2022.3 互換性を Web 調査ベースで検証した結果、依存パッケージ群が .NET 10 世代の API を前提としており、Unity 2022.3 の Mono ベースランタイム (.NET Standard 2.1 互換) との互換性が極めて低いと判定する。

自前実装 (JSON-RPC 2.0 手動処理 + Newtonsoft.Json) を採用し、Unity Editor ライフサイクルに最適化した実装を行う。

---

## 2. ModelContextProtocol.Core 1.1.0 依存パッケージ一覧と互換性判定

以下は .NET Standard 2.0 ターゲットにおける依存パッケージの一覧と Unity 2022.3 互換性判定である。

| # | パッケージ | 要求バージョン | Unity 2022.3 互換性 | 非互換理由 |
|---|-----------|---------------|---------------------|-----------|
| 1 | `System.Text.Json` | >= 10.0.3 | **非互換** | .NET 10 世代。Unity 2022.3 の Mono ランタイムとバイナリ非互換。DLL 競合が多数報告されている |
| 2 | `System.Threading.Channels` | >= 10.0.3 | **非互換** | .NET 10 世代。Mono ランタイムで利用不可能な API を含む |
| 3 | `Microsoft.Extensions.AI.Abstractions` | >= 10.3.0 | **非互換** | .NET 10 世代。Unity 向け公式パッケージなし |
| 4 | `Microsoft.Extensions.Logging.Abstractions` | >= 10.0.3 | **非互換** | .NET 10 世代。古いバージョン (2.x/3.x) は互換あるが、SDK が要求する 10.0.3+ は非互換 |
| 5 | `System.IO.Pipelines` | >= 10.0.3 | **非互換** | .NET 10 世代。高性能 I/O プリミティブで .NET 10 固有 API を含む |
| 6 | `System.Net.ServerSentEvents` | >= 10.0.3 | **非互換** | .NET 10 世代。SSE サポートは .NET 10 で初めて公式対応 |
| 7 | `Microsoft.Bcl.Memory` | >= 10.0.3 | **非互換** | .NET 10 世代 (間接依存)。`Span<T>` / `Memory<T>` 拡張の .NET 10 版 |
| 8 | `Microsoft.Extensions.Hosting` | >= 10.0.3 | **非互換** | HostBuilder パターンの基盤。Unity Editor ライフサイクルと根本的に非互換 (後述) |

**判定サマリー:** 8 個の依存パッケージ全てが Unity 2022.3 と非互換。

---

## 3. 非互換の詳細説明

### 3.1 ランタイムバージョン不一致

Unity 2022.3 は **Mono ベースの .NET Standard 2.1 / .NET Framework 4.8 互換ランタイム**を使用する。.NET 10 世代のパッケージは新しい BCL (Base Class Library) API を前提としており、Unity の Mono ランタイムでは利用不可能なメソッド・型を含む。

具体的な影響:
- `System.Text.Json` の型がバイナリ非互換となり、`TypeLoadException` / `MissingMethodException` が実行時に発生する
- `System.Text.Json` は Unity 内部でも一部利用されており、バージョン不一致による DLL 競合リスクが高い
- NuGet から DLL を手動で持ち込んだ場合でも、Mono ランタイムとのバイナリ互換性を保証できない

### 3.2 HostBuilder パターンと Unity Editor ライフサイクルの非互換性

MCP C# SDK は `Microsoft.Extensions.Hosting` の **HostBuilder パターン**を基盤としている。このパターンは ASP.NET Core のアプリケーションライフサイクルモデル (`IHostedService`, `StartAsync()`, `StopAsync()`) に依存しており、Unity Editor のライフサイクルとは根本的に異なる。

| 観点 | HostBuilder パターン (MCP C# SDK) | Unity Editor ライフサイクル |
|------|-----------------------------------|-----------------------------|
| 起動 | `Host.CreateDefaultBuilder().Build().Run()` | `[InitializeOnLoad]` static コンストラクタ |
| 停止 | `IHostApplicationLifetime.StopApplication()` | `AssemblyReloadEvents.beforeAssemblyReload` / `EditorApplication.quitting` |
| DI コンテナ | `IServiceCollection` (Microsoft DI) | なし (Unity は独自の DI を持たない) |
| スレッドモデル | ASP.NET Core のスレッドプール | Unity メインスレッド + `EditorApplication.update` |
| ドメインリロード | 概念なし | スクリプト再コンパイル時にドメインが再生成される |

HostBuilder を Unity Editor 内で動作させるためには、Unity のライフサイクルを HostBuilder のライフサイクルに橋渡しする大量のグルーコードが必要であり、実質的に SDK のすべてのレイヤーを書き直すことになる。この工数は自前実装よりも大きい。

### 3.3 依存の深さによる管理コスト

8+ 個の NuGet パッケージとその推移的依存を全て Unity に持ち込む必要があり、Unity Assets フォルダでの DLL 管理コストが極めて高い。NuGet For Unity 等のツールを使用しても、上記の API 非互換問題は解決されない。

---

## 4. 代替案比較

| 選択肢 | 概要 | メリット | デメリット | 判定 |
|--------|------|----------|------------|------|
| **A: MCP C# SDK を使用** | `ModelContextProtocol.Core 1.1.0` を NuGet 経由で導入 | 公式 SDK。プロトコル準拠が保証される。型定義が利用可能 | 8+ 個の .NET 10 依存。Unity 2022.3 との API 非互換が濃厚。HostBuilder と Unity ライフサイクルの根本的非互換。DLL 競合リスク | **不採用** |
| **B: JSON-RPC 2.0 自前実装 + Newtonsoft.Json** | JSON-RPC 2.0 を手動実装。Unity 公式 JSON ライブラリを使用 | 依存が最小 (Unity 公式パッケージ 1 つ)。Unity ライフサイクルに最適化可能。実装規模 ~800 行で管理可能 | プロトコル準拠を自前で保証する必要あり | **採用** |
| **C: 低レベル SDK (ModelContextProtocol.Core のみ)** | SDK の型定義のみを利用し、トランスポート層は自前実装 | SDK の型定義 (`JsonRpcMessage` 等) を再利用可能 | 依存パッケージ問題は選択肢 A と同じ。型定義のためだけに非互換 DLL を導入するコストが高い | **不採用** |

---

## 5. 採用方針: JSON-RPC 2.0 自前実装

### 5.1 判定結果

**自前実装方針を採用する。**

MCP C# SDK (ModelContextProtocol.Core 1.1.0) は Unity 2022.3 との互換性が極めて低いため、不採用とする。

### 5.2 JSON ライブラリ選定: Newtonsoft.Json を採用

| ライブラリ | Unity 互換性 | パッケージ管理 | 動的 JSON 操作 | 判定 |
|-----------|-------------|---------------|---------------|------|
| **Newtonsoft.Json** (`com.unity.nuget.newtonsoft-json` 3.0.2) | Unity 公式パッケージ。完全互換。互換性問題の報告なし | UPM 依存で自動解決 | `JObject` / `JArray` による動的操作が可能。JSON-RPC 2.0 の可変構造に対応 | **採用** |
| `System.Text.Json` | Mono ランタイムで DLL 競合の報告あり | NuGet DLL を手動管理。バージョン管理が困難 | 動的操作に不適 (強い型付けを前提とする設計) | **不採用** |
| `JsonUtility` (Unity 組み込み) | 完全互換。追加依存なし | 不要 | 動的 JSON 操作不可。JSON-RPC 2.0 の可変構造 (`id: string\|number\|null`, `params: object\|array`) に対応できない | **不採用** |

**Newtonsoft.Json 採用理由:**

1. **Unity 公式パッケージ**: `com.unity.nuget.newtonsoft-json` 3.0.2 は Unity Technologies が提供する公式 UPM パッケージであり、`package.json` の `dependencies` に記載するだけで自動解決される
2. **Newtonsoft.Json 13.0.1 相当**: `JObject` / `JArray` / `JToken` による動的 JSON 操作が可能であり、JSON-RPC 2.0 メッセージの可変構造 (`params` フィールドが object または array、`id` が string / number / null のいずれか) に対応できる
3. **Unity コミュニティでの実績**: Unity プロジェクトで広く使われており、Mono ランタイムとの互換性問題の報告がない
4. **依存の最小化**: SDK の NuGet パッケージ群を持ち込まずに済み、DLL 管理コストを最小化できる

### 5.3 自前実装で必要なコンポーネント (v0.1 スコープ)

| コンポーネント | ファイル | 規模 | 役割 |
|--------------|--------|------|------|
| JSON-RPC 2.0 ルーター | `Editor/Protocol/JsonRpcRouter.cs` | ~150 行 | メッセージパース、`method` に基づくディスパッチ、エラーコード生成 |
| MCP プロトコルハンドラー | `Editor/Protocol/McpProtocolHandler.cs` | ~200 行 | `initialize` / `initialized` / `ping` / `tools/list` のハンドリング |
| Tool レジストリ | `Editor/Protocol/ToolRegistry.cs` | ~100 行 | `IMcpTool` の登録・管理 (v0.1 では空) |
| HTTP トランスポートサーバー | `Editor/Server/HttpTransportServer.cs` | ~250 行 | `HttpListener` 管理、HTTP レベルのバリデーション |
| サーバーライフサイクル管理 | `Editor/Server/ServerLifecycleManager.cs` | ~100 行 | `[InitializeOnLoad]` 自動起動、メニュー項目 |

合計: 約 800 行 (テスト除く)

---

## 6. 参考資料

- [ModelContextProtocol.Core NuGet](https://www.nuget.org/packages/ModelContextProtocol.Core/) - 依存パッケージ確認元
- [MCP Specification 2025-03-26 Transports](https://modelcontextprotocol.io/specification/2025-03-26/basic/transports) - Streamable HTTP 仕様
- [Unity Newtonsoft.Json Package](https://docs.unity3d.com/Packages/com.unity.nuget.newtonsoft-json@3.0/manual/index.html) - 公式パッケージドキュメント
- [Unity UPM Package Manifest](https://docs.unity3d.com/2022.3/Documentation/Manual/upm-manifestPkg.html) - package.json 仕様

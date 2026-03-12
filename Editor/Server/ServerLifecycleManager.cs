using System;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using Unichan.Editor.Config;
using Unichan.Editor.Protocol;
using Unichan.Editor.Security;
using Unichan.Editor.Tools;
using UnityEditor;
using UnityEngine;

namespace Unichan.Editor.Server
{
    /// <summary>
    /// Manages the MCP server lifecycle: auto-start via [InitializeOnLoad],
    /// EditorPrefs control, menu items, domain reload recovery, and progressive retry.
    /// </summary>
    [InitializeOnLoad]
    internal static class ServerLifecycleManager
    {
        private static HttpTransportServer _server;
        private static MainThreadDispatcher _dispatcher;
        private static RequestLogger _logger;
        private static AuthTokenManager _authManager;
        private static CancellationTokenSource _retryCts;
        private static int _currentPort;

        private const string AutoStartPrefKey = "unichan_auto_start";
        private const string WasRunningPrefKey = "unichan_was_running";
        private const string PortPrefKey = "unichan_port";

        private const int MaxRetryAttempts = 4;
        private const int MaxPortOffset = 10;

        private static readonly int[] RetryDelaysMs = { 0, 1000, 2000, 4000 };

        internal static bool IsRunning => _server != null && _server.IsRunning;

        internal static int CurrentPort => _currentPort;

        internal static string GetAuthToken() => _authManager?.GetToken();

        internal static void SetLogLevel(Config.LogLevel level)
        {
            if (_logger != null)
                _logger.CurrentLogLevel = level;
        }

        static ServerLifecycleManager()
        {
            MigrateFromEditorPrefs();

            AssemblyReloadEvents.beforeAssemblyReload += OnBeforeAssemblyReload;
            AssemblyReloadEvents.afterAssemblyReload += OnAfterAssemblyReload;

            if (UnichanSettings.instance.AutoStart)
            {
                EditorApplication.delayCall += () => StartServerWithRetry(UnichanSettings.instance.Port);
            }
        }

        [MenuItem("Window/Unichan/Start Server")]
        private static void StartServerMenuItem()
        {
            if (_server != null && _server.IsRunning)
            {
                Debug.LogWarning("[unichan] Server is already running");
                return;
            }

            StartServerWithRetry(UnichanSettings.instance.Port);
        }

        [MenuItem("Window/Unichan/Stop Server")]
        private static void StopServer()
        {
            if (_server == null)
            {
                Debug.LogWarning("[unichan] Server is not running");
                return;
            }

            ShutdownServer();
        }

        private static void OnBeforeAssemblyReload()
        {
            // Cancel any in-progress retry cycle
            CancelRetry();

            if (_server != null && _server.IsRunning)
            {
                SessionState.SetBool(WasRunningPrefKey, true);
                SessionState.SetInt(PortPrefKey, _currentPort);
            }

            // Graceful shutdown sequence
            if (_logger != null)
            {
                _logger.Dispose();
                _logger = null;
            }

            if (_dispatcher != null)
            {
                _dispatcher.CancelAllPending();
                _dispatcher.Dispose();
                _dispatcher = null;
            }

            if (_server != null)
            {
                _server.Stop();
                _server.Dispose();
                _server = null;
            }

            _authManager = null;
        }

        private static void OnAfterAssemblyReload()
        {
            if (!SessionState.GetBool(WasRunningPrefKey, false))
                return;

            SessionState.SetBool(WasRunningPrefKey, false);
            var port = SessionState.GetInt(PortPrefKey, UnichanSettings.instance.Port);

            EditorApplication.delayCall += () => StartServerWithRetry(port);
        }

        internal static async void StartServerWithRetry(int basePort)
        {
            CancelRetry();
            _retryCts = new CancellationTokenSource();
            var ct = _retryCts.Token;

            for (int attempt = 0; attempt < MaxRetryAttempts; attempt++)
            {
                if (ct.IsCancellationRequested)
                    return;

                var delay = RetryDelaysMs[attempt];
                if (delay > 0)
                {
                    try
                    {
                        await Task.Delay(delay, ct).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException)
                    {
                        return;
                    }
                }

                // Try port range: basePort + 0 .. basePort + (MaxPortOffset - 1)
                for (int portOffset = 0; portOffset < MaxPortOffset; portOffset++)
                {
                    if (ct.IsCancellationRequested)
                        return;

                    var port = basePort + portOffset;

                    if (TryStartServer(port))
                    {
                        return;
                    }
                }

                if (attempt < MaxRetryAttempts - 1)
                {
                    Debug.LogWarning($"[unichan] Server start attempt {attempt + 1} failed, retrying...");
                }
            }

            Debug.LogError("[unichan] Failed to start server after all retry attempts");
        }

        private static bool TryStartServer(int port)
        {
            try
            {
                StartServer(port);
                return true;
            }
            catch (HttpListenerException ex)
            {
                Debug.LogWarning($"[unichan] Port {port} unavailable: {ex.Message}");
                // Clean up partially initialized state
                CleanupFailedStart();
                return false;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[unichan] Failed to start server on port {port}: {ex}");
                CleanupFailedStart();
                return false;
            }
        }

        private static void StartServer(int port)
        {
            // 1. AuthTokenManager
            _authManager = new AuthTokenManager();
            _authManager.Initialize();

            // 2. MainThreadDispatcher
            _dispatcher = new MainThreadDispatcher();
            _dispatcher.Start();

            // 3. EditorStateGuard
            var stateGuard = new EditorStateGuard();

            // 4. ToolRegistry + Tool registration
            var toolRegistry = new ToolRegistry();
            toolRegistry.RegisterExecutable(new GetHierarchyTool());
            toolRegistry.RegisterExecutable(new GetGameObjectInfoTool());
            // v0.3: GameObjectTools
            toolRegistry.RegisterExecutable(new CreateGameObjectTool());
            toolRegistry.RegisterExecutable(new DeleteGameObjectTool());
            toolRegistry.RegisterExecutable(new RenameGameObjectTool());
            toolRegistry.RegisterExecutable(new ReparentGameObjectTool());
            toolRegistry.RegisterExecutable(new DuplicateGameObjectTool());
            // v0.3: ComponentTools
            toolRegistry.RegisterExecutable(new AddComponentTool());
            toolRegistry.RegisterExecutable(new RemoveComponentTool());
            // v0.3: SerializedFieldTools
            toolRegistry.RegisterExecutable(new SetSerializedFieldTool());
            toolRegistry.RegisterExecutable(new GetSerializedFieldTool());

            // 5. SlidingWindowRateLimiter + RequestLogger
            var rateLimiter = new SlidingWindowRateLimiter();
            _logger = new RequestLogger();

            // 6. JsonRpcRouter
            var router = new JsonRpcRouter();

            // 7. McpProtocolHandler (full constructor with dispatcher + stateGuard + rateLimiter + logger)
            var protocolHandler = new McpProtocolHandler(toolRegistry, _dispatcher, stateGuard, rateLimiter, _logger);
            protocolHandler.RegisterHandlers(router);

            // 8. HttpTransportServer (with auth)
            _server = new HttpTransportServer(port, router, _authManager);
            _server.Start();

            if (!_server.IsRunning)
            {
                throw new HttpListenerException(0, $"Server failed to start on port {port}");
            }

            _currentPort = port;

            // Write auth file for Claude Code to discover
            _authManager.WriteAuthFile(port);
        }

        private static void CleanupFailedStart()
        {
            if (_logger != null)
            {
                try { _logger.Dispose(); } catch { /* ignore */ }
                _logger = null;
            }

            if (_dispatcher != null)
            {
                _dispatcher.Dispose();
                _dispatcher = null;
            }

            if (_server != null)
            {
                try { _server.Dispose(); } catch { /* ignore */ }
                _server = null;
            }

            _authManager = null;
        }

        private static void CancelRetry()
        {
            if (_retryCts != null)
            {
                try
                {
                    _retryCts.Cancel();
                    _retryCts.Dispose();
                }
                catch (ObjectDisposedException)
                {
                    // Already disposed
                }
                _retryCts = null;
            }
        }

        internal static void ShutdownServer()
        {
            CancelRetry();

            if (_logger != null)
            {
                _logger.Dispose();
                _logger = null;
            }

            if (_dispatcher != null)
            {
                _dispatcher.CancelAllPending();
                _dispatcher.Dispose();
                _dispatcher = null;
            }

            if (_server != null)
            {
                _server.Dispose();
                _server = null;
            }

            _authManager = null;
            _currentPort = 0;
        }

        private static void MigrateFromEditorPrefs()
        {
            if (EditorPrefs.GetBool("unichan_settings_migrated", false))
                return;

            var settings = UnichanSettings.instance;

            if (EditorPrefs.HasKey(AutoStartPrefKey))
            {
                settings.AutoStart = EditorPrefs.GetBool(AutoStartPrefKey, true);
                EditorPrefs.DeleteKey(AutoStartPrefKey);
            }

            if (EditorPrefs.HasKey(PortPrefKey))
            {
                settings.Port = EditorPrefs.GetInt(PortPrefKey, HttpTransportServer.DefaultPort);
                EditorPrefs.DeleteKey(PortPrefKey);
            }

            EditorPrefs.SetBool("unichan_settings_migrated", true);
        }
    }
}

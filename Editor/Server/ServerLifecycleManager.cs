using System;
using Unichan.Editor.Protocol;
using UnityEditor;
using UnityEngine;

namespace Unichan.Editor.Server
{
    /// <summary>
    /// Manages the MCP server lifecycle: auto-start via [InitializeOnLoad],
    /// EditorPrefs control, and menu items for manual start/stop.
    /// </summary>
    [InitializeOnLoad]
    internal static class ServerLifecycleManager
    {
        private static HttpTransportServer _server;

        private const string AutoStartPrefKey = "unichan_auto_start";

        static ServerLifecycleManager()
        {
            if (EditorPrefs.GetBool(AutoStartPrefKey, true))
            {
                EditorApplication.delayCall += StartServer;
            }

            // Minimal domain reload protection for v0.1.
            // Full recovery (AssemblyReloadEvents) is planned for v0.2 Task 1.5.
            AppDomain.CurrentDomain.DomainUnload += OnDomainUnload;
        }

        [MenuItem("Window/Unichan/Start Server")]
        private static void StartServer()
        {
            if (_server != null && _server.IsRunning)
            {
                Debug.LogWarning("[unichan] Server is already running");
                return;
            }

            var toolRegistry = new ToolRegistry();
            var router = new JsonRpcRouter();
            var protocolHandler = new McpProtocolHandler(toolRegistry);
            protocolHandler.RegisterHandlers(router);

            _server = new HttpTransportServer(HttpTransportServer.DefaultPort, router);
            _server.Start();
        }

        [MenuItem("Window/Unichan/Stop Server")]
        private static void StopServer()
        {
            if (_server == null)
            {
                Debug.LogWarning("[unichan] Server is not running");
                return;
            }

            _server.Dispose();
            _server = null;
        }

        private static void OnDomainUnload(object sender, EventArgs args)
        {
            if (_server != null)
            {
                _server.Dispose();
                _server = null;
            }
        }
    }
}

using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Unichan.Editor.Protocol
{
    /// <summary>
    /// Handles MCP protocol-level methods: initialize, initialized, ping, tools/list.
    /// MCP spec 2025-03-26 compliant.
    /// </summary>
    internal sealed class McpProtocolHandler
    {
        private const string ProtocolVersion = "2025-03-26";
        private const string ServerName = "unichan";
        private const string ServerVersion = "0.1.0";

        private readonly ToolRegistry _toolRegistry;

        public McpProtocolHandler(ToolRegistry toolRegistry)
        {
            _toolRegistry = toolRegistry;
        }

        /// <summary>
        /// Registers all MCP protocol methods with the router.
        /// </summary>
        public void RegisterHandlers(JsonRpcRouter router)
        {
            router.RegisterHandler("initialize", HandleInitialize);
            router.RegisterNotificationHandler("notifications/initialized", HandleInitialized);
            router.RegisterHandler("ping", HandlePing);
            router.RegisterHandler("tools/list", HandleToolsList);
        }

        /// <summary>
        /// Handles the "initialize" request.
        /// Re-initialization is allowed (v0.1 has no session management).
        /// </summary>
        public JObject HandleInitialize(JObject request)
        {
            var id = request["id"];

            var result = new JObject
            {
                ["protocolVersion"] = ProtocolVersion,
                ["capabilities"] = new JObject
                {
                    ["tools"] = new JObject
                    {
                        ["listChanged"] = false
                    }
                },
                ["serverInfo"] = new JObject
                {
                    ["name"] = ServerName,
                    ["version"] = ServerVersion
                }
            };

            return JsonRpcRouter.CreateSuccessResponse(id, result);
        }

        /// <summary>
        /// Handles the "notifications/initialized" notification.
        /// Logs the event. State tracking deferred to v0.2.
        /// </summary>
        public void HandleInitialized(JObject notification)
        {
            Debug.Log("[unichan] Client initialized");
        }

        /// <summary>
        /// Handles the "ping" request. Returns an empty result object.
        /// Ping is allowed before initialization per MCP spec.
        /// </summary>
        public JObject HandlePing(JObject request)
        {
            var id = request["id"];
            return JsonRpcRouter.CreateSuccessResponse(id, new JObject());
        }

        /// <summary>
        /// Handles the "tools/list" request. Returns registered tools.
        /// v0.1: returns empty array (no tools registered).
        /// </summary>
        public JObject HandleToolsList(JObject request)
        {
            var id = request["id"];

            var result = new JObject
            {
                ["tools"] = _toolRegistry.GetToolsList()
            };

            return JsonRpcRouter.CreateSuccessResponse(id, result);
        }
    }
}

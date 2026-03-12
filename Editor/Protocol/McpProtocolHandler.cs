using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Unichan.Editor.Server;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Unichan.Editor.Protocol
{
    /// <summary>
    /// Handles MCP protocol-level methods: initialize, initialized, ping, tools/list, tools/call.
    /// MCP spec 2025-03-26 compliant.
    /// </summary>
    internal sealed class McpProtocolHandler
    {
        private const string ProtocolVersion = "2025-03-26";
        private const string ServerName = "unichan";
        private const string ServerVersion = "0.5.0";

        private readonly ToolRegistry _toolRegistry;
        private readonly MainThreadDispatcher _dispatcher;
        private readonly EditorStateGuard _stateGuard;
        private readonly SlidingWindowRateLimiter _rateLimiter;
        private readonly RequestLogger _logger;

        public McpProtocolHandler(ToolRegistry toolRegistry)
            : this(toolRegistry, null, null)
        {
        }

        public McpProtocolHandler(ToolRegistry toolRegistry, MainThreadDispatcher dispatcher, EditorStateGuard stateGuard)
            : this(toolRegistry, dispatcher, stateGuard, null, null)
        {
        }

        public McpProtocolHandler(ToolRegistry toolRegistry, MainThreadDispatcher dispatcher,
            EditorStateGuard stateGuard, SlidingWindowRateLimiter rateLimiter, RequestLogger logger)
        {
            _toolRegistry = toolRegistry;
            _dispatcher = dispatcher;
            _stateGuard = stateGuard;
            _rateLimiter = rateLimiter;
            _logger = logger;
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

            if (_dispatcher != null)
            {
                router.RegisterAsyncHandler("tools/call", HandleToolsCallAsync);
            }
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

        /// <summary>
        /// Handles the "tools/call" request asynchronously.
        /// Dispatches tool execution to the main thread via MainThreadDispatcher.
        /// </summary>
        private async Task<JObject> HandleToolsCallAsync(JObject request)
        {
            var id = request["id"];
            var paramsObj = request["params"] as JObject;

            var toolName = paramsObj?["name"]?.Value<string>();
            if (string.IsNullOrEmpty(toolName))
            {
                return JsonRpcRouter.CreateErrorResponse(id, -32602, "Invalid params: missing tool name");
            }

            var tool = _toolRegistry.GetExecutableTool(toolName);
            if (tool == null)
            {
                return JsonRpcRouter.CreateErrorResponse(id, -32602, $"Invalid params: unknown tool '{toolName}'");
            }

            if (_stateGuard != null)
            {
                var reason = _stateGuard.Check();
                if (reason != null)
                {
                    var errorResponse = new JObject
                    {
                        ["jsonrpc"] = "2.0",
                        ["id"] = id?.DeepClone() ?? JValue.CreateNull(),
                        ["error"] = new JObject
                        {
                            ["code"] = -32002,
                            ["message"] = $"Editor is busy: {reason}",
                            ["data"] = new JObject
                            {
                                ["retryable"] = true,
                                ["reason"] = reason
                            }
                        }
                    };
                    return errorResponse;
                }
            }

            // Rate limit check (tools/call only)
            if (_rateLimiter != null && !_rateLimiter.TryAcquire())
            {
                var retryAfterMs = _rateLimiter.EstimatedRetryAfterMs();
                _logger?.LogRateLimited(toolName, retryAfterMs);
                return new JObject
                {
                    ["jsonrpc"] = "2.0",
                    ["id"] = id?.DeepClone() ?? JValue.CreateNull(),
                    ["error"] = new JObject
                    {
                        ["code"] = -32005,
                        ["message"] = "Rate limit exceeded",
                        ["data"] = new JObject
                        {
                            ["retryable"] = true,
                            ["retryAfterMs"] = retryAfterMs
                        }
                    }
                };
            }

            var arguments = paramsObj?["arguments"] as JObject ?? new JObject();

            // Log the incoming request
            _logger?.LogRequest(toolName, arguments);

            var sw = Stopwatch.StartNew();

            ToolResult toolResult;
            using (var cts = new CancellationTokenSource())
            {
                try
                {
                    toolResult = await _dispatcher.EnqueueAsync(
                        () => tool.ExecuteAsync(arguments, cts.Token),
                        cts.Token
                    ).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    return CreateRetryableErrorResponse(id, -32001, "Request timed out");
                }
                catch (InvalidOperationException ex) when (ex.Message.Contains("overloaded"))
                {
                    return CreateRetryableErrorResponse(id, -32001, "Server overloaded");
                }
            }

            sw.Stop();

            // Log the response
            _logger?.LogResponse(toolName, sw.ElapsedMilliseconds);

            var resultObj = new JObject
            {
                ["content"] = toolResult.Content ?? new JArray()
            };

            if (toolResult.IsError)
            {
                resultObj["isError"] = true;
                if (toolResult.Retryable == true)
                {
                    resultObj["retryable"] = true;
                }
            }

            return JsonRpcRouter.CreateSuccessResponse(id, resultObj);
        }

        private static JObject CreateRetryableErrorResponse(JToken id, int code, string message)
        {
            return new JObject
            {
                ["jsonrpc"] = "2.0",
                ["id"] = id?.DeepClone() ?? JValue.CreateNull(),
                ["error"] = new JObject
                {
                    ["code"] = code,
                    ["message"] = message,
                    ["data"] = new JObject
                    {
                        ["retryable"] = true
                    }
                }
            };
        }
    }
}

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Unichan.Editor.Protocol
{
    /// <summary>
    /// Routes JSON-RPC 2.0 messages to registered method handlers.
    /// Handles parsing, validation, and error code generation.
    /// </summary>
    internal sealed class JsonRpcRouter
    {
        private readonly Dictionary<string, Func<JObject, JObject>> _requestHandlers =
            new Dictionary<string, Func<JObject, JObject>>();

        private readonly Dictionary<string, Action<JObject>> _notificationHandlers =
            new Dictionary<string, Action<JObject>>();

        private readonly Dictionary<string, Func<JObject, Task<JObject>>> _asyncRequestHandlers =
            new Dictionary<string, Func<JObject, Task<JObject>>>();

        public void RegisterHandler(string method, Func<JObject, JObject> handler)
        {
            _requestHandlers[method] = handler;
        }

        public void RegisterNotificationHandler(string method, Action<JObject> handler)
        {
            _notificationHandlers[method] = handler;
        }

        public void RegisterAsyncHandler(string method, Func<JObject, Task<JObject>> handler)
        {
            _asyncRequestHandlers[method] = handler;
        }

        /// <summary>
        /// Routes a raw JSON string to the appropriate handler.
        /// Returns (responseJson, isNotification).
        /// responseJson is null only when isNotification is true.
        /// </summary>
        public (string responseJson, bool isNotification) Route(string requestJson)
        {
            JToken parsed;
            try
            {
                parsed = JToken.Parse(requestJson);
            }
            catch (JsonReaderException)
            {
                return (SerializeResponse(CreateErrorResponse(null, -32700, "Parse error")), false);
            }

            // Batch requests (JSON array) are not supported in v0.1.
            // This is an intentional spec deviation from MCP spec 2025-03-26.
            if (parsed.Type == JTokenType.Array)
            {
                return (SerializeResponse(CreateErrorResponse(null, -32600,
                    "Invalid Request: batch requests are not supported in this version")), false);
            }

            if (parsed.Type != JTokenType.Object)
            {
                return (SerializeResponse(CreateErrorResponse(null, -32600, "Invalid Request")), false);
            }

            var request = (JObject)parsed;

            // Validate jsonrpc field
            var jsonrpcToken = request["jsonrpc"];
            if (jsonrpcToken == null || jsonrpcToken.Type != JTokenType.String ||
                jsonrpcToken.Value<string>() != "2.0")
            {
                var id = GetIdToken(request);
                return (SerializeResponse(CreateErrorResponse(id, -32600,
                    "Invalid Request: missing or invalid jsonrpc field")), false);
            }

            // Extract method
            var methodToken = request["method"];
            if (methodToken == null || methodToken.Type != JTokenType.String)
            {
                var id = GetIdToken(request);
                return (SerializeResponse(CreateErrorResponse(id, -32600,
                    "Invalid Request: missing or invalid method field")), false);
            }

            var method = methodToken.Value<string>();

            // Determine if this is a notification (no "id" field) or a request (has "id" field).
            // JSON-RPC 2.0: "id" field absent means notification. "id": null is a valid request id.
            bool isNotification = !request.ContainsKey("id");

            if (isNotification)
            {
                if (_notificationHandlers.TryGetValue(method, out var notifHandler))
                {
                    try
                    {
                        notifHandler(request);
                    }
                    catch (Exception ex)
                    {
                        Debug.LogError($"[unichan] Error handling notification '{method}': {ex}");
                    }
                    return (null, true);
                }

                // Unknown notification: silently accept per JSON-RPC 2.0 spec
                return (null, true);
            }

            // This is a request (has "id" field)
            var requestId = GetIdToken(request);

            if (_requestHandlers.TryGetValue(method, out var handler))
            {
                try
                {
                    var result = handler(request);
                    return (SerializeResponse(result), false);
                }
                catch (Exception ex)
                {
                    Debug.LogError($"[unichan] Error handling method '{method}': {ex}");
                    return (SerializeResponse(CreateErrorResponse(requestId, -32603, "Internal error")), false);
                }
            }

            return (SerializeResponse(CreateErrorResponse(requestId, -32601, "Method not found")), false);
        }

        /// <summary>
        /// Routes a raw JSON string to the appropriate handler asynchronously.
        /// Async handlers take priority over sync handlers for the same method.
        /// Sync handlers are wrapped with Task.FromResult for compatibility.
        /// Returns (responseJson, isNotification).
        /// </summary>
        public async Task<(string responseJson, bool isNotification)> RouteAsync(string requestJson)
        {
            JToken parsed;
            try
            {
                parsed = JToken.Parse(requestJson);
            }
            catch (JsonReaderException)
            {
                return (SerializeResponse(CreateErrorResponse(null, -32700, "Parse error")), false);
            }

            if (parsed.Type == JTokenType.Array)
            {
                return (SerializeResponse(CreateErrorResponse(null, -32600,
                    "Invalid Request: batch requests are not supported in this version")), false);
            }

            if (parsed.Type != JTokenType.Object)
            {
                return (SerializeResponse(CreateErrorResponse(null, -32600, "Invalid Request")), false);
            }

            var request = (JObject)parsed;

            var jsonrpcToken = request["jsonrpc"];
            if (jsonrpcToken == null || jsonrpcToken.Type != JTokenType.String ||
                jsonrpcToken.Value<string>() != "2.0")
            {
                var id = GetIdToken(request);
                return (SerializeResponse(CreateErrorResponse(id, -32600,
                    "Invalid Request: missing or invalid jsonrpc field")), false);
            }

            var methodToken = request["method"];
            if (methodToken == null || methodToken.Type != JTokenType.String)
            {
                var id = GetIdToken(request);
                return (SerializeResponse(CreateErrorResponse(id, -32600,
                    "Invalid Request: missing or invalid method field")), false);
            }

            var method = methodToken.Value<string>();

            bool isNotification = !request.ContainsKey("id");

            if (isNotification)
            {
                if (_notificationHandlers.TryGetValue(method, out var notifHandler))
                {
                    try
                    {
                        notifHandler(request);
                    }
                    catch (Exception ex)
                    {
                        Debug.LogError($"[unichan] Error handling notification '{method}': {ex}");
                    }
                    return (null, true);
                }

                return (null, true);
            }

            var requestId = GetIdToken(request);

            // Async handlers take priority over sync handlers
            if (_asyncRequestHandlers.TryGetValue(method, out var asyncHandler))
            {
                try
                {
                    var result = await asyncHandler(request).ConfigureAwait(false);
                    return (SerializeResponse(result), false);
                }
                catch (Exception ex)
                {
                    Debug.LogError($"[unichan] Error handling method '{method}': {ex}");
                    return (SerializeResponse(CreateErrorResponse(requestId, -32603, "Internal error")), false);
                }
            }

            if (_requestHandlers.TryGetValue(method, out var handler))
            {
                try
                {
                    var result = handler(request);
                    return (SerializeResponse(result), false);
                }
                catch (Exception ex)
                {
                    Debug.LogError($"[unichan] Error handling method '{method}': {ex}");
                    return (SerializeResponse(CreateErrorResponse(requestId, -32603, "Internal error")), false);
                }
            }

            return (SerializeResponse(CreateErrorResponse(requestId, -32601, "Method not found")), false);
        }

        /// <summary>
        /// Creates a JSON-RPC 2.0 success response.
        /// </summary>
        public static JObject CreateSuccessResponse(JToken id, JToken result)
        {
            var response = new JObject
            {
                ["jsonrpc"] = "2.0",
                ["id"] = id?.DeepClone() ?? JValue.CreateNull(),
                ["result"] = result ?? new JObject()
            };
            return response;
        }

        /// <summary>
        /// Creates a JSON-RPC 2.0 error response.
        /// </summary>
        public static JObject CreateErrorResponse(JToken id, int code, string message)
        {
            var response = new JObject
            {
                ["jsonrpc"] = "2.0",
                ["id"] = id?.DeepClone() ?? JValue.CreateNull(),
                ["error"] = new JObject
                {
                    ["code"] = code,
                    ["message"] = message
                }
            };
            return response;
        }

        private static JToken GetIdToken(JObject request)
        {
            return request.ContainsKey("id") ? request["id"] : null;
        }

        private static string SerializeResponse(JObject response)
        {
            return response.ToString(Formatting.None);
        }
    }
}

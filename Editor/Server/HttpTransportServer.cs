using System;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Unichan.Editor.Protocol;
using Unichan.Editor.Security;
using UnityEngine;

namespace Unichan.Editor.Server
{
    /// <summary>
    /// HttpListener-based Streamable HTTP transport for MCP.
    /// Listens on POST /mcp (Streamable HTTP) and GET /sse + POST /message (SSE fallback).
    /// </summary>
    internal sealed class HttpTransportServer : IDisposable
    {
        private readonly HttpListener _listener;
        private readonly CancellationTokenSource _cts;
        private readonly JsonRpcRouter _router;
        private readonly AuthTokenManager _authManager;
        private readonly SseTransport _sseTransport;
        private readonly int _port;
        private Task _listenTask;
        private bool _disposed;

        public const int DefaultPort = 8090;
        private const int MaxRequestBodySize = 1 * 1024 * 1024; // 1MB
        public bool IsRunning { get; private set; }

        private static readonly Regex LocalhostOriginPattern =
            new Regex(@"^http://(localhost|127\.0\.0\.1)(:\d+)?$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        public HttpTransportServer(int port, JsonRpcRouter router)
            : this(port, router, null)
        {
            Debug.LogWarning("[unichan] Server created without authentication - use for testing only");
        }

        public HttpTransportServer(int port, JsonRpcRouter router, AuthTokenManager authManager)
        {
            _port = port;
            _router = router;
            _authManager = authManager;
            _sseTransport = new SseTransport(router);
            _cts = new CancellationTokenSource();
            _listener = new HttpListener();
            _listener.Prefixes.Add($"http://127.0.0.1:{_port}/");
        }

        public void Start()
        {
            if (IsRunning)
            {
                Debug.LogWarning("[unichan] Server is already running");
                return;
            }

            try
            {
                _listener.Start();
            }
            catch (HttpListenerException ex)
            {
                Debug.LogError($"[unichan] Failed to start server on port {_port}: {ex.Message}");
                return;
            }

            IsRunning = true;
            Debug.Log($"[unichan] Server started on http://127.0.0.1:{_port}/mcp");

            _listenTask = Task.Run(() => ListenLoop(_cts.Token));
        }

        public void Stop()
        {
            if (!IsRunning || _disposed)
                return;

            IsRunning = false;
            _sseTransport?.CloseAllSessions();

            try
            {
                _cts.Cancel();
            }
            catch (ObjectDisposedException)
            {
                // Already disposed
            }

            try
            {
                _listener.Stop();
                _listener.Close();
            }
            catch (ObjectDisposedException)
            {
                // Already disposed
            }

            Debug.Log("[unichan] Server stopped");
        }

        public void Dispose()
        {
            if (_disposed)
                return;

            _disposed = true;
            Stop();
            _sseTransport?.Dispose();
            _cts.Dispose();
        }

        private async Task ListenLoop(CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                try
                {
                    var context = await _listener.GetContextAsync().ConfigureAwait(false);

                    // Fire-and-forget: handle each request independently.
                    // Exceptions are caught inside HandleRequest.
                    _ = Task.Run(() => HandleRequest(context));
                }
                catch (HttpListenerException)
                {
                    // Thrown when listener is stopped via Stop() -- normal shutdown
                    break;
                }
                catch (ObjectDisposedException)
                {
                    // Listener was closed -- normal shutdown
                    break;
                }
                catch (Exception ex)
                {
                    if (!ct.IsCancellationRequested)
                    {
                        Debug.LogError($"[unichan] Listen loop error: {ex}");
                    }
                }
            }
        }

        private async Task HandleRequest(HttpListenerContext context)
        {
            var request = context.Request;
            var response = context.Response;

            try
            {
                var path = request.Url.AbsolutePath;

                // Authentication check (common to all paths)
                if (_authManager != null)
                {
                    var authHeader = request.Headers["Authorization"];
                    if (!_authManager.ValidateToken(authHeader))
                    {
                        Debug.LogWarning($"[unichan] Authentication failed from {request.RemoteEndPoint}");
                        response.StatusCode = 401;
                        response.AddHeader("WWW-Authenticate", "Bearer");
                        response.Close();
                        return;
                    }
                }

                // Path routing
                if (string.Equals(path, "/sse", StringComparison.OrdinalIgnoreCase))
                {
                    // SSE transport: GET /sse
                    if (!string.Equals(request.HttpMethod, "GET", StringComparison.OrdinalIgnoreCase))
                    {
                        response.StatusCode = 405;
                        response.Close();
                        return;
                    }

                    await _sseTransport.HandleSseConnectionAsync(context).ConfigureAwait(false);
                    return;
                }

                if (string.Equals(path, "/message", StringComparison.OrdinalIgnoreCase))
                {
                    // SSE transport: POST /message
                    if (!string.Equals(request.HttpMethod, "POST", StringComparison.OrdinalIgnoreCase))
                    {
                        response.StatusCode = 405;
                        response.Close();
                        return;
                    }

                    await _sseTransport.HandleMessageAsync(context).ConfigureAwait(false);
                    return;
                }

                if (!string.Equals(path, "/mcp", StringComparison.OrdinalIgnoreCase))
                {
                    response.StatusCode = 404;
                    response.Close();
                    return;
                }

                // Streamable HTTP transport: POST /mcp
                if (!string.Equals(request.HttpMethod, "POST", StringComparison.OrdinalIgnoreCase))
                {
                    response.StatusCode = 405;
                    response.Close();
                    return;
                }

                // Origin validation
                var origin = request.Headers["Origin"];
                if (origin != null)
                {
                    if (!string.Equals(origin, "null", StringComparison.Ordinal) &&
                        !LocalhostOriginPattern.IsMatch(origin))
                    {
                        response.StatusCode = 403;
                        response.Close();
                        return;
                    }
                }

                // Content-Type validation
                var contentType = request.ContentType;
                if (contentType == null ||
                    !contentType.StartsWith("application/json", StringComparison.OrdinalIgnoreCase))
                {
                    response.StatusCode = 415;
                    response.Close();
                    return;
                }

                // Body size check
                if (request.ContentLength64 > MaxRequestBodySize)
                {
                    response.StatusCode = 413;
                    response.Close();
                    return;
                }

                // Read request body with streaming size limit.
                // Avoids reading unbounded data when Content-Length is absent (chunked transfer).
                string body;
                using (var stream = request.InputStream)
                {
                    var buffer = new byte[MaxRequestBodySize + 1];
                    int totalRead = 0;
                    int read;
                    while ((read = await stream.ReadAsync(buffer, totalRead,
                        Math.Min(4096, buffer.Length - totalRead)).ConfigureAwait(false)) > 0)
                    {
                        totalRead += read;
                        if (totalRead > MaxRequestBodySize)
                        {
                            response.StatusCode = 413;
                            response.Close();
                            return;
                        }
                    }
                    body = Encoding.UTF8.GetString(buffer, 0, totalRead);
                }

                // Route through JSON-RPC router
                var (responseJson, isNotification) = await _router.RouteAsync(body).ConfigureAwait(false);

                if (isNotification)
                {
                    // Notifications get 202 Accepted with no body
                    response.StatusCode = 202;
                    response.ContentLength64 = 0;
                    response.Close();
                    return;
                }

                // JSON-RPC response (including error responses)
                var responseBytes = Encoding.UTF8.GetBytes(responseJson);
                response.StatusCode = 200;
                response.ContentType = "application/json";
                response.AddHeader("X-Content-Type-Options", "nosniff");
                response.AddHeader("Cache-Control", "no-store");
                response.ContentLength64 = responseBytes.Length;
                await response.OutputStream.WriteAsync(responseBytes, 0, responseBytes.Length)
                    .ConfigureAwait(false);
                response.Close();
            }
            catch (OperationCanceledException)
            {
                try
                {
                    response.StatusCode = 503;
                    response.AddHeader("Retry-After", "5");
                    response.Close();
                }
                catch
                {
                    // Response may already be closed or in a bad state
                }
            }
            catch (TaskCanceledException)
            {
                try
                {
                    response.StatusCode = 503;
                    response.AddHeader("Retry-After", "5");
                    response.Close();
                }
                catch
                {
                    // Response may already be closed or in a bad state
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[unichan] Request handling error: {ex}");

                try
                {
                    response.StatusCode = 500;
                    response.Close();
                }
                catch
                {
                    // Response may already be closed or in a bad state
                }
            }
        }
    }
}

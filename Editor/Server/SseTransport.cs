using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Unichan.Editor.Protocol;
using UnityEngine;

namespace Unichan.Editor.Server
{
    /// <summary>
    /// Represents a single SSE client session.
    /// Holds the response stream and provides methods to send SSE events.
    /// </summary>
    internal sealed class SseSession
    {
        public string SessionId { get; }
        public DateTime LastActivity { get; private set; }

        private readonly HttpListenerResponse _response;
        private readonly StreamWriter _writer;
        private readonly object _writeLock = new object();
        private bool _closed;

        public SseSession(string sessionId, HttpListenerResponse response)
        {
            SessionId = sessionId;
            _response = response;
            LastActivity = DateTime.UtcNow;

            // Configure SSE response headers
            _response.StatusCode = 200;
            _response.ContentType = "text/event-stream";
            _response.AddHeader("Cache-Control", "no-cache");
            _response.AddHeader("Connection", "keep-alive");
            _response.AddHeader("X-Content-Type-Options", "nosniff");

            _writer = new StreamWriter(_response.OutputStream, new UTF8Encoding(false))
            {
                AutoFlush = true
            };
        }

        /// <summary>
        /// Sends an SSE event with the specified type and data.
        /// Multi-line data is split into separate "data:" lines per SSE spec.
        /// </summary>
        public void SendEvent(string eventType, string data)
        {
            lock (_writeLock)
            {
                if (_closed) return;

                try
                {
                    _writer.Write(FormatSseEvent(eventType, data));
                    LastActivity = DateTime.UtcNow;
                }
                catch (Exception)
                {
                    // Client likely disconnected
                    _closed = true;
                }
            }
        }

        private static string FormatSseEvent(string eventType, string data)
        {
            var sb = new StringBuilder();
            sb.Append("event: ").Append(eventType).Append('\n');
            foreach (var line in data.Split('\n'))
            {
                sb.Append("data: ").Append(line).Append('\n');
            }
            sb.Append('\n');
            return sb.ToString();
        }

        /// <summary>
        /// Sends a keep-alive ping comment.
        /// Format: ": ping\n\n"
        /// </summary>
        public bool SendPing()
        {
            lock (_writeLock)
            {
                if (_closed) return false;

                try
                {
                    _writer.Write(": ping\n\n");
                    LastActivity = DateTime.UtcNow;
                    return true;
                }
                catch (Exception)
                {
                    _closed = true;
                    return false;
                }
            }
        }

        public bool IsClosed => _closed;

        public void Close()
        {
            lock (_writeLock)
            {
                if (_closed) return;
                _closed = true;

                try { _writer.Close(); } catch { /* ignore */ }
                try { _response.Close(); } catch { /* ignore */ }
            }
        }
    }

    /// <summary>
    /// SSE transport for MCP 2024-11-05 (HTTP+SSE) fallback.
    /// Manages SSE sessions and routes /sse and /message endpoints.
    /// </summary>
    internal sealed class SseTransport : IDisposable
    {
        private readonly JsonRpcRouter _router;
        private readonly ConcurrentDictionary<string, SseSession> _sessions =
            new ConcurrentDictionary<string, SseSession>();
        private readonly CancellationTokenSource _cts = new CancellationTokenSource();
        private bool _disposed;

        private const int MaxSessions = 5;
        private const int SessionTimeoutMinutes = 5;
        private const int PingIntervalSeconds = 30;
        private const int MaxRequestBodySize = 1 * 1024 * 1024; // 1MB

        public SseTransport(JsonRpcRouter router)
        {
            _router = router;
            _ = Task.Run(() => PingLoop(_cts.Token));
        }

        /// <summary>
        /// Handles GET /sse requests. Creates a new SSE session, sends the endpoint event,
        /// and keeps the connection alive with periodic pings.
        /// </summary>
        public async Task HandleSseConnectionAsync(HttpListenerContext context)
        {
            // Cleanup expired sessions before accepting new ones
            CleanupExpiredSessions();

            var sessionId = Guid.NewGuid().ToString("N");
            var session = new SseSession(sessionId, context.Response);

            if (!_sessions.TryAdd(sessionId, session))
            {
                // Extremely unlikely GUID collision
                session.Close();
                context.Response.StatusCode = 503;
                try { context.Response.Close(); } catch { /* already handled by SseSession */ }
                return;
            }

            // Post-add count check: if we exceeded MaxSessions, remove ourselves and reject
            if (_sessions.Count > MaxSessions)
            {
                RemoveSession(sessionId);
                context.Response.StatusCode = 503;
                context.Response.AddHeader("Retry-After", "5");
                try { context.Response.Close(); } catch { /* already handled by SseSession */ }
                return;
            }

            // Send endpoint event
            session.SendEvent("endpoint", $"/message?sessionId={sessionId}");

            Debug.Log($"[unichan] SSE session started: {sessionId}");

            // Keep connection alive until client disconnects, timeout, or server shutdown
            try
            {
                while (!_cts.IsCancellationRequested && !session.IsClosed)
                {
                    await Task.Delay(1000, _cts.Token).ConfigureAwait(false);

                    // Check session timeout
                    if ((DateTime.UtcNow - session.LastActivity).TotalMinutes > SessionTimeoutMinutes)
                    {
                        Debug.Log($"[unichan] SSE session timed out: {sessionId}");
                        break;
                    }
                }
            }
            catch (OperationCanceledException)
            {
                // Server shutting down
            }
            catch (Exception)
            {
                // Client disconnected or other error
            }
            finally
            {
                RemoveSession(sessionId);
                Debug.Log($"[unichan] SSE session ended: {sessionId}");
            }
        }

        /// <summary>
        /// Handles POST /message?sessionId=xxx requests. Routes the JSON-RPC message
        /// through the router and sends the response back via the SSE stream.
        /// </summary>
        public async Task HandleMessageAsync(HttpListenerContext context)
        {
            var request = context.Request;
            var response = context.Response;

            try
            {
                // Validate sessionId parameter
                var sessionId = request.QueryString["sessionId"];
                if (string.IsNullOrEmpty(sessionId))
                {
                    response.StatusCode = 400;
                    response.Close();
                    return;
                }

                if (!_sessions.TryGetValue(sessionId, out var session))
                {
                    response.StatusCode = 404;
                    response.Close();
                    return;
                }

                if (session.IsClosed)
                {
                    RemoveSession(sessionId);
                    response.StatusCode = 404;
                    response.Close();
                    return;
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

                // Read request body with streaming size limit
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

                // Return 202 Accepted (SSE transport: response goes via SSE stream, not HTTP response)
                response.StatusCode = 202;
                response.ContentLength64 = 0;
                response.Close();

                // Send JSON-RPC response via SSE stream (skip for notifications)
                if (!isNotification && responseJson != null)
                {
                    session.SendEvent("message", responseJson);

                    if (session.IsClosed)
                    {
                        RemoveSession(sessionId);
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[unichan] SSE message handling error: {ex}");
                try
                {
                    response.StatusCode = 500;
                    response.Close();
                }
                catch
                {
                    // Response may already be closed
                }
            }
        }

        /// <summary>
        /// Closes all active SSE sessions.
        /// </summary>
        public void CloseAllSessions()
        {
            foreach (var kvp in _sessions)
            {
                kvp.Value.Close();
            }
            _sessions.Clear();
        }

        /// <summary>
        /// Removes and closes sessions that have exceeded the timeout.
        /// </summary>
        private void CleanupExpiredSessions()
        {
            var now = DateTime.UtcNow;
            foreach (var kvp in _sessions)
            {
                if ((now - kvp.Value.LastActivity).TotalMinutes > SessionTimeoutMinutes ||
                    kvp.Value.IsClosed)
                {
                    RemoveSession(kvp.Key);
                }
            }
        }

        private void RemoveSession(string sessionId)
        {
            if (_sessions.TryRemove(sessionId, out var session))
            {
                session.Close();
            }
        }

        /// <summary>
        /// Periodic ping loop to keep SSE connections alive.
        /// </summary>
        private async Task PingLoop(CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                try
                {
                    await Task.Delay(PingIntervalSeconds * 1000, ct).ConfigureAwait(false);

                    foreach (var kvp in _sessions)
                    {
                        if (!kvp.Value.SendPing())
                        {
                            RemoveSession(kvp.Key);
                        }
                    }
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    Debug.LogError($"[unichan] SSE ping loop error: {ex}");
                }
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            try { _cts.Cancel(); } catch { /* ignore */ }
            CloseAllSessions();
            try { _cts.Dispose(); } catch { /* ignore */ }
        }
    }
}

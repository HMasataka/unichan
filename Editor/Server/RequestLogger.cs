using System;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Unichan.Editor.Config;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Unichan.Editor.Server
{
    /// <summary>
    /// Logs MCP tool call requests, responses, and rate-limit events.
    /// Emits Debug.Log output and writes JSON Lines to a rotating file.
    /// Writes are buffered on a background thread for non-blocking execution.
    /// Call Dispose() to flush and close the file.
    /// </summary>
    internal sealed class RequestLogger : IDisposable
    {
        private const long MaxFileSizeBytes = 10 * 1024 * 1024; // 10 MB

        private readonly string _logFilePath;
        private readonly BlockingCollection<string> _queue;
        private readonly Thread _writerThread;
        private volatile bool _disposed;

        internal Config.LogLevel CurrentLogLevel { get; set; } = Config.LogLevel.Info;

        /// <summary>
        /// Creates a RequestLogger that writes to the default log file path:
        /// {Application.dataPath}/../Logs/unichan.log
        /// </summary>
        public RequestLogger()
            : this(GetDefaultLogPath())
        {
        }

        /// <summary>
        /// Creates a RequestLogger that writes to the specified file path.
        /// Useful for testing.
        /// </summary>
        internal RequestLogger(string logFilePath)
        {
            _logFilePath = logFilePath;
            _queue = new BlockingCollection<string>(boundedCapacity: 1000);

            _writerThread = new Thread(WriteLoop)
            {
                IsBackground = true,
                Name = "unichan-logger"
            };
            _writerThread.Start();
        }

        /// <summary>
        /// Logs an incoming tools/call request.
        /// Only argument keys are recorded; values are not logged.
        /// Emits: [unichan:log] tools/call {toolName} args=[key1,key2]
        /// </summary>
        public void LogRequest(string toolName, JObject args)
        {
            if (CurrentLogLevel < Config.LogLevel.Info)
                return;

            var keys = args != null ? string.Join(",", args.Properties().Select(p => p.Name)) : "";

            if (CurrentLogLevel >= Config.LogLevel.Verbose)
            {
                var message = $"[unichan:log] tools/call {toolName} args=[{keys}]";
                Debug.Log(message);
            }

            var entry = BuildJsonEntry("request", toolName, new JObject
            {
                ["argKeys"] = keys
            });
            EnqueueEntry(entry);
        }

        /// <summary>
        /// Logs a successful tools/call response.
        /// Emits: [unichan:log] tools/call {toolName} ok {elapsedMs}ms
        /// </summary>
        public void LogResponse(string toolName, long elapsedMs)
        {
            if (CurrentLogLevel < Config.LogLevel.Info)
                return;

            if (CurrentLogLevel >= Config.LogLevel.Verbose)
            {
                var message = $"[unichan:log] tools/call {toolName} ok {elapsedMs}ms";
                Debug.Log(message);
            }

            var entry = BuildJsonEntry("response", toolName, new JObject
            {
                ["elapsedMs"] = elapsedMs,
                ["status"] = "ok"
            });
            EnqueueEntry(entry);
        }

        /// <summary>
        /// Logs a rate-limited tools/call event.
        /// Emits: [unichan:log] tools/call {toolName} rate_limited retryAfterMs={retryAfterMs}
        /// </summary>
        public void LogRateLimited(string toolName, long retryAfterMs)
        {
            if (CurrentLogLevel == Config.LogLevel.Off)
                return;

            if (CurrentLogLevel >= Config.LogLevel.Error)
            {
                var message = $"[unichan:log] tools/call {toolName} rate_limited retryAfterMs={retryAfterMs}";
                Debug.LogWarning(message);
            }

            var entry = BuildJsonEntry("rate_limited", toolName, new JObject
            {
                ["retryAfterMs"] = retryAfterMs
            });
            EnqueueEntry(entry);
        }

        /// <summary>
        /// Flushes any buffered log entries and releases file resources.
        /// </summary>
        public void Dispose()
        {
            if (_disposed)
                return;

            _disposed = true;
            _queue.CompleteAdding();
            _writerThread.Join(millisecondsTimeout: 5000);
        }

        // -----------------------------------------------------------------------
        // Private helpers
        // -----------------------------------------------------------------------

        private static string GetDefaultLogPath()
        {
            var dataPath = Application.dataPath;
            var logsDir = Path.Combine(dataPath, "..", "Logs");
            return Path.Combine(logsDir, "unichan.log");
        }

        private static string BuildJsonEntry(string eventType, string toolName, JObject extra)
        {
            var obj = new JObject
            {
                ["timestamp"] = DateTimeOffset.UtcNow.ToString("o"),
                ["event"] = eventType,
                ["tool"] = toolName
            };

            if (extra != null)
            {
                foreach (var prop in extra.Properties())
                {
                    obj[prop.Name] = prop.Value;
                }
            }

            return obj.ToString(Formatting.None);
        }

        private void EnqueueEntry(string jsonLine)
        {
            if (_disposed)
                return;

            try
            {
                _queue.TryAdd(jsonLine, millisecondsTimeout: 0);
            }
            catch (InvalidOperationException)
            {
                // Queue has been completed (Dispose called); silently drop.
            }
        }

        private void WriteLoop()
        {
            EnsureDirectoryExists();

            foreach (var line in _queue.GetConsumingEnumerable())
            {
                try
                {
                    WriteLineToFile(line);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[unichan] RequestLogger writer error: {ex.Message}");
                }
            }
        }

        private void EnsureDirectoryExists()
        {
            var dir = Path.GetDirectoryName(_logFilePath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }
        }

        private void WriteLineToFile(string line)
        {
            try
            {
                RotateIfNeeded();

                using (var stream = new FileStream(_logFilePath, FileMode.Append, FileAccess.Write, FileShare.Read))
                using (var writer = new StreamWriter(stream, Encoding.UTF8))
                {
                    writer.WriteLine(line);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[unichan] RequestLogger file write error: {ex.Message}");
            }
        }

        private void RotateIfNeeded()
        {
            if (!File.Exists(_logFilePath))
                return;

            var info = new FileInfo(_logFilePath);
            if (info.Length < MaxFileSizeBytes)
                return;

            // Rotate: move current log to .1, overwriting any previous .1
            var rotatedPath = _logFilePath + ".1";
            if (File.Exists(rotatedPath))
            {
                File.Delete(rotatedPath);
            }

            File.Move(_logFilePath, rotatedPath);
        }
    }
}

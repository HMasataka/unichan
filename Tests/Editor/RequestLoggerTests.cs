using System.IO;
using System.Text;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using Unichan.Editor.Server;

namespace Unichan.Editor.Tests
{
    /// <summary>
    /// Tests for RequestLogger.
    /// Uses a temp file path to avoid dependency on Application.dataPath.
    /// </summary>
    [TestFixture]
    internal sealed class RequestLoggerTests
    {
        private string _logFilePath;
        private RequestLogger _logger;

        [SetUp]
        public void SetUp()
        {
            _logFilePath = Path.Combine(Path.GetTempPath(), $"unichan_test_{System.Guid.NewGuid():N}.log");
        }

        [TearDown]
        public void TearDown()
        {
            _logger?.Dispose();
            _logger = null;

            if (File.Exists(_logFilePath))
                File.Delete(_logFilePath);

            var rotated = _logFilePath + ".1";
            if (File.Exists(rotated))
                File.Delete(rotated);
        }

        // -----------------------------------------------------------------------
        // LogRequest
        // -----------------------------------------------------------------------

        [Test]
        public void LogRequest_WritesJsonLineWithEventRequest()
        {
            _logger = new RequestLogger(_logFilePath);
            var args = new JObject { ["key1"] = "value1", ["key2"] = "value2" };

            _logger.LogRequest("my_tool", args);
            _logger.Dispose();
            _logger = null;

            var lines = ReadNonEmptyLines(_logFilePath);
            Assert.GreaterOrEqual(lines.Length, 1);
            var entry = JObject.Parse(lines[0]);
            Assert.AreEqual("request", (string)entry["event"]);
        }

        [Test]
        public void LogRequest_WritesToolName()
        {
            _logger = new RequestLogger(_logFilePath);
            var args = new JObject { ["key1"] = "value1" };

            _logger.LogRequest("get_hierarchy", args);
            _logger.Dispose();
            _logger = null;

            var lines = ReadNonEmptyLines(_logFilePath);
            var entry = JObject.Parse(lines[0]);
            Assert.AreEqual("get_hierarchy", (string)entry["tool"]);
        }

        [Test]
        public void LogRequest_WritesArgKeysNotValues()
        {
            _logger = new RequestLogger(_logFilePath);
            var args = new JObject { ["secretKey"] = "secretValue", ["otherKey"] = 42 };

            _logger.LogRequest("some_tool", args);
            _logger.Dispose();
            _logger = null;

            var rawContent = File.ReadAllText(_logFilePath);
            // Values must not appear in the log
            Assert.IsFalse(rawContent.Contains("secretValue"), "Log must not contain argument values");
            Assert.IsFalse(rawContent.Contains("42"), "Log must not contain argument values");
            // Keys must appear
            Assert.IsTrue(rawContent.Contains("secretKey"), "Log must contain argument keys");
            Assert.IsTrue(rawContent.Contains("otherKey"), "Log must contain argument keys");
        }

        [Test]
        public void LogRequest_WithNullArgs_WritesEmptyArgKeys()
        {
            _logger = new RequestLogger(_logFilePath);

            _logger.LogRequest("my_tool", null);
            _logger.Dispose();
            _logger = null;

            var lines = ReadNonEmptyLines(_logFilePath);
            var entry = JObject.Parse(lines[0]);
            Assert.AreEqual("request", (string)entry["event"]);
            Assert.AreEqual("", (string)entry["argKeys"]);
        }

        // -----------------------------------------------------------------------
        // LogResponse
        // -----------------------------------------------------------------------

        [Test]
        public void LogResponse_WritesJsonLineWithEventResponse()
        {
            _logger = new RequestLogger(_logFilePath);

            _logger.LogResponse("my_tool", 123L);
            _logger.Dispose();
            _logger = null;

            var lines = ReadNonEmptyLines(_logFilePath);
            Assert.GreaterOrEqual(lines.Length, 1);
            var entry = JObject.Parse(lines[0]);
            Assert.AreEqual("response", (string)entry["event"]);
        }

        [Test]
        public void LogResponse_WritesElapsedMs()
        {
            _logger = new RequestLogger(_logFilePath);

            _logger.LogResponse("my_tool", 456L);
            _logger.Dispose();
            _logger = null;

            var lines = ReadNonEmptyLines(_logFilePath);
            var entry = JObject.Parse(lines[0]);
            Assert.AreEqual(456L, (long)entry["elapsedMs"]);
        }

        [Test]
        public void LogResponse_WritesStatusOk()
        {
            _logger = new RequestLogger(_logFilePath);

            _logger.LogResponse("my_tool", 10L);
            _logger.Dispose();
            _logger = null;

            var lines = ReadNonEmptyLines(_logFilePath);
            var entry = JObject.Parse(lines[0]);
            Assert.AreEqual("ok", (string)entry["status"]);
        }

        // -----------------------------------------------------------------------
        // LogRateLimited
        // -----------------------------------------------------------------------

        [Test]
        public void LogRateLimited_WritesJsonLineWithEventRateLimited()
        {
            _logger = new RequestLogger(_logFilePath);

            _logger.LogRateLimited("my_tool", 500L);
            _logger.Dispose();
            _logger = null;

            var lines = ReadNonEmptyLines(_logFilePath);
            Assert.GreaterOrEqual(lines.Length, 1);
            var entry = JObject.Parse(lines[0]);
            Assert.AreEqual("rate_limited", (string)entry["event"]);
        }

        [Test]
        public void LogRateLimited_WritesRetryAfterMs()
        {
            _logger = new RequestLogger(_logFilePath);

            _logger.LogRateLimited("my_tool", 750L);
            _logger.Dispose();
            _logger = null;

            var lines = ReadNonEmptyLines(_logFilePath);
            var entry = JObject.Parse(lines[0]);
            Assert.AreEqual(750L, (long)entry["retryAfterMs"]);
        }

        // -----------------------------------------------------------------------
        // Multiple entries
        // -----------------------------------------------------------------------

        [Test]
        public void MultipleLogCalls_WriteMultipleJsonLines()
        {
            _logger = new RequestLogger(_logFilePath);
            var args = new JObject { ["a"] = 1 };

            _logger.LogRequest("tool_a", args);
            _logger.LogResponse("tool_a", 10L);
            _logger.LogRateLimited("tool_b", 100L);
            _logger.Dispose();
            _logger = null;

            var lines = ReadNonEmptyLines(_logFilePath);
            Assert.AreEqual(3, lines.Length);
        }

        [Test]
        public void MultipleLogCalls_EachLineIsValidJson()
        {
            _logger = new RequestLogger(_logFilePath);
            var args = new JObject { ["x"] = "y" };

            _logger.LogRequest("tool", args);
            _logger.LogResponse("tool", 20L);
            _logger.Dispose();
            _logger = null;

            var lines = ReadNonEmptyLines(_logFilePath);
            foreach (var line in lines)
            {
                Assert.DoesNotThrow(() => JObject.Parse(line),
                    $"Expected valid JSON: {line}");
            }
        }

        // -----------------------------------------------------------------------
        // Dispose flushes buffer
        // -----------------------------------------------------------------------

        [Test]
        public void Dispose_FlushesBufferedEntries()
        {
            _logger = new RequestLogger(_logFilePath);
            var args = new JObject { ["k"] = "v" };

            _logger.LogRequest("tool", args);
            _logger.LogResponse("tool", 5L);

            // Dispose must flush all pending entries before returning
            _logger.Dispose();
            _logger = null;

            var lines = ReadNonEmptyLines(_logFilePath);
            Assert.AreEqual(2, lines.Length, "All buffered entries must be flushed on Dispose");
        }

        [Test]
        public void Dispose_CalledTwice_DoesNotThrow()
        {
            _logger = new RequestLogger(_logFilePath);

            _logger.Dispose();

            Assert.DoesNotThrow(() => _logger.Dispose());
            _logger = null;
        }

        // -----------------------------------------------------------------------
        // File rotation at 10MB
        // -----------------------------------------------------------------------

        [Test]
        public void WriteToFile_WhenFileSizeExceeds10MB_RotatesToDotOne()
        {
            // Pre-create a log file that is just over 10MB
            var dir = Path.GetDirectoryName(_logFilePath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            // Fill file with 10MB + 1 byte of dummy content
            const long tenMbPlusOne = 10 * 1024 * 1024 + 1;
            using (var fs = new FileStream(_logFilePath, FileMode.Create, FileAccess.Write))
            {
                var buffer = new byte[65536];
                long written = 0;
                while (written < tenMbPlusOne)
                {
                    var toWrite = (int)System.Math.Min(buffer.Length, tenMbPlusOne - written);
                    fs.Write(buffer, 0, toWrite);
                    written += toWrite;
                }
            }

            _logger = new RequestLogger(_logFilePath);
            _logger.LogResponse("tool", 1L);
            _logger.Dispose();
            _logger = null;

            var rotatedPath = _logFilePath + ".1";
            Assert.IsTrue(File.Exists(rotatedPath), "Rotated file .1 must exist after 10MB threshold is exceeded");
        }

        [Test]
        public void WriteToFile_WhenRotated_NewLogFileContainsNewEntries()
        {
            // Pre-create a log file that is just over 10MB
            const long tenMbPlusOne = 10 * 1024 * 1024 + 1;
            using (var fs = new FileStream(_logFilePath, FileMode.Create, FileAccess.Write))
            {
                var buffer = new byte[65536];
                long written = 0;
                while (written < tenMbPlusOne)
                {
                    var toWrite = (int)System.Math.Min(buffer.Length, tenMbPlusOne - written);
                    fs.Write(buffer, 0, toWrite);
                    written += toWrite;
                }
            }

            _logger = new RequestLogger(_logFilePath);
            _logger.LogResponse("tool", 99L);
            _logger.Dispose();
            _logger = null;

            // New log file (after rotation) should contain the response entry
            var lines = ReadNonEmptyLines(_logFilePath);
            Assert.GreaterOrEqual(lines.Length, 1);
            var entry = JObject.Parse(lines[0]);
            Assert.AreEqual("response", (string)entry["event"]);
        }

        // -----------------------------------------------------------------------
        // Helpers
        // -----------------------------------------------------------------------

        private static string[] ReadNonEmptyLines(string path)
        {
            if (!File.Exists(path))
                return new string[0];

            var content = File.ReadAllText(path, Encoding.UTF8);
            var lines = content.Split(new[] { '\n', '\r' }, System.StringSplitOptions.RemoveEmptyEntries);
            return lines;
        }
    }
}

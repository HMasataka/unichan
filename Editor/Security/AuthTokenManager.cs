using System;
using System.IO;
using System.Security.Cryptography;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

namespace Unichan.Editor.Security
{
    /// <summary>
    /// Manages Bearer token generation, persistence, and validation for unichan MCP server.
    /// Token is stored in EditorPrefs and written to .unichan-auth at project root.
    /// </summary>
    internal sealed class AuthTokenManager
    {
        private const string EditorPrefsKey = "unichan_auth_token";
        private const string AuthFileName = ".unichan-auth";

        private string _token;

        /// <summary>
        /// Restores token from EditorPrefs if available; otherwise generates a new one.
        /// </summary>
        public void Initialize()
        {
            var stored = EditorPrefs.GetString(EditorPrefsKey, null);
            if (!string.IsNullOrEmpty(stored))
            {
                _token = stored;
            }
            else
            {
                _token = GenerateToken();
                EditorPrefs.SetString(EditorPrefsKey, _token);
            }
        }

        /// <summary>
        /// Regenerates the token, updates EditorPrefs, and rewrites .unichan-auth.
        /// </summary>
        public void RegenerateToken(int port)
        {
            _token = GenerateToken();
            EditorPrefs.SetString(EditorPrefsKey, _token);
            WriteAuthFile(port);
        }

        /// <summary>
        /// Validates an Authorization header value in "Bearer {token}" format.
        /// Returns true if the header is valid and the token matches.
        /// </summary>
        public bool ValidateToken(string authorizationHeader)
        {
            if (string.IsNullOrEmpty(authorizationHeader))
                return false;

            const string prefix = "Bearer ";
            if (!authorizationHeader.StartsWith(prefix, StringComparison.Ordinal))
                return false;

            var candidate = authorizationHeader.Substring(prefix.Length);
            return FixedTimeEquals(candidate, _token);
        }

        /// <summary>
        /// Returns the current token.
        /// </summary>
        public string GetToken()
        {
            return _token;
        }

        /// <summary>
        /// Writes .unichan-auth JSON file to project root (parent of Application.dataPath).
        /// On Unix-like systems, sets file permissions to 600.
        /// </summary>
        public void WriteAuthFile(int port)
        {
            var projectRoot = Path.GetDirectoryName(Application.dataPath);
            var authFilePath = Path.Combine(projectRoot, AuthFileName);

            var authObj = new JObject
            {
                ["token"] = _token,
                ["port"] = port
            };
            File.WriteAllText(authFilePath, authObj.ToString(Newtonsoft.Json.Formatting.None));

            // Set permissions to 600 on Unix-like platforms
            if (Application.platform == RuntimePlatform.OSXEditor ||
                Application.platform == RuntimePlatform.LinuxEditor)
            {
                try
                {
                    using (var process = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                    {
                        FileName = "chmod",
                        Arguments = $"600 \"{authFilePath}\"",
                        UseShellExecute = false,
                        CreateNoWindow = true
                    }))
                    {
                        if (process != null && !process.WaitForExit(3000))
                        {
                            Debug.LogWarning("[unichan] chmod timed out for .unichan-auth");
                        }
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[unichan] Failed to set .unichan-auth permissions: {ex.Message}");
                }
            }
        }

        /// <summary>
        /// Constant-time string comparison to prevent timing attacks.
        /// </summary>
        private static bool FixedTimeEquals(string a, string b)
        {
            if (a == null || b == null)
                return false;

            if (a.Length != b.Length)
                return false;

            int diff = 0;
            for (int i = 0; i < a.Length; i++)
            {
                diff |= a[i] ^ b[i];
            }
            return diff == 0;
        }

        private static string GenerateToken()
        {
            var bytes = new byte[32];
            using (var rng = RandomNumberGenerator.Create())
            {
                rng.GetBytes(bytes);
            }
            // Base64url encoding without padding (43 characters for 32 bytes)
            return Convert.ToBase64String(bytes)
                .TrimEnd('=')
                .Replace('+', '-')
                .Replace('/', '_');
        }
    }
}

using System.Collections.Generic;
using Unichan.Editor.Config;
using Unichan.Editor.Server;
using UnityEditor;
using UnityEngine;

namespace Unichan.Editor.UI
{
    /// <summary>
    /// Project Settings provider for Unichan MCP server configuration.
    /// Accessible via Edit > Project Settings > Unichan.
    /// </summary>
    internal sealed class UnichanSettingsProvider : SettingsProvider
    {
        private UnichanSettingsProvider()
            : base("Project/Unichan", SettingsScope.Project)
        {
            keywords = new HashSet<string>(new[] { "unichan", "mcp", "server", "ai" });
        }

        [SettingsProvider]
        public static SettingsProvider CreateUnichanSettingsProvider()
        {
            return new UnichanSettingsProvider();
        }

        public override void OnGUI(string searchContext)
        {
            var settings = UnichanSettings.instance;

            // ---- Server Settings section ----
            EditorGUILayout.LabelField("Server Settings", EditorStyles.boldLabel);
            EditorGUI.indentLevel++;

            // Port
            EditorGUI.BeginChangeCheck();
            var newPort = EditorGUILayout.IntField("Port", settings.Port);
            if (EditorGUI.EndChangeCheck())
            {
                settings.Port = newPort;
            }

            // Auto Start
            EditorGUI.BeginChangeCheck();
            var newAutoStart = EditorGUILayout.Toggle("Auto Start", settings.AutoStart);
            if (EditorGUI.EndChangeCheck())
            {
                settings.AutoStart = newAutoStart;
            }

            // Log Level
            EditorGUI.BeginChangeCheck();
            var newLogLevel = (LogLevel)EditorGUILayout.EnumPopup("Log Level", settings.LogLevel);
            if (EditorGUI.EndChangeCheck())
            {
                settings.LogLevel = newLogLevel;
                ServerLifecycleManager.SetLogLevel(newLogLevel);
            }

            EditorGUI.indentLevel--;
            EditorGUILayout.Space();

            // ---- Status section ----
            EditorGUILayout.LabelField("Status", EditorStyles.boldLabel);
            EditorGUI.indentLevel++;

            var isRunning = ServerLifecycleManager.IsRunning;
            var currentPort = ServerLifecycleManager.CurrentPort;

            if (isRunning)
            {
                EditorGUILayout.HelpBox($"Running on port {currentPort}", MessageType.Info);

                // Warn if configured port differs from actual listening port
                if (currentPort != settings.Port)
                {
                    EditorGUILayout.HelpBox(
                        $"Warning: configured port ({settings.Port}) differs from actual listening port ({currentPort}).",
                        MessageType.Warning);
                }
            }
            else
            {
                EditorGUILayout.HelpBox("Stopped", MessageType.Warning);
            }

            EditorGUILayout.BeginHorizontal();
            GUILayout.Space(EditorGUI.indentLevel * 15);

            // Start button - enabled only when server is stopped
            GUI.enabled = !isRunning;
            if (GUILayout.Button("Start Server"))
            {
                ServerLifecycleManager.StartServerWithRetry(settings.Port);
            }

            // Stop button - enabled only when server is running
            GUI.enabled = isRunning;
            if (GUILayout.Button("Stop Server"))
            {
                ServerLifecycleManager.ShutdownServer();
            }

            GUI.enabled = true;
            EditorGUILayout.EndHorizontal();

            EditorGUI.indentLevel--;
            EditorGUILayout.Space();

            // ---- Authentication section ----
            EditorGUILayout.LabelField("Authentication", EditorStyles.boldLabel);
            EditorGUI.indentLevel++;

            var token = ServerLifecycleManager.GetAuthToken();
            var hasToken = !string.IsNullOrEmpty(token);

            GUI.enabled = hasToken;

            if (GUILayout.Button("Copy Auth Token"))
            {
                GUIUtility.systemCopyBuffer = token;
                Debug.Log("[unichan] Auth token copied to clipboard.");
            }

            if (GUILayout.Button("Copy claude mcp add command"))
            {
                var port = isRunning ? currentPort : settings.Port;
                var command =
                    $"claude mcp add --transport http unichan http://127.0.0.1:{port}/mcp" +
                    $" --header \"Authorization: Bearer {token}\"";
                GUIUtility.systemCopyBuffer = command;
                Debug.Log("[unichan] claude mcp add command copied to clipboard.");
            }

            GUI.enabled = true;

            if (!hasToken)
            {
                EditorGUILayout.HelpBox(
                    "Auth token is unavailable. Start the server first.",
                    MessageType.Info);
            }

            EditorGUI.indentLevel--;
        }
    }
}

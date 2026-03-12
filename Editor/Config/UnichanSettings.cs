using UnityEditor;
using UnityEngine;

namespace Unichan.Editor.Config
{
    /// <summary>
    /// Log verbosity levels for MCP request/response logging.
    /// </summary>
    internal enum LogLevel
    {
        Off = 0,
        Error = 1,
        Info = 2,
        Verbose = 3
    }

    /// <summary>
    /// Persisted per-user settings for the Unichan MCP server.
    /// Stored in UserSettings/UnichanSettings.asset via ScriptableSingleton.
    /// </summary>
    [FilePath("UserSettings/UnichanSettings.asset", FilePathAttribute.Location.ProjectFolder)]
    internal sealed class UnichanSettings : ScriptableSingleton<UnichanSettings>
    {
        [SerializeField] private int port = 8090;
        [SerializeField] private bool autoStart = true;
        [SerializeField] private LogLevel logLevel = LogLevel.Info;

        internal int Port
        {
            get => port;
            set
            {
                port = Mathf.Clamp(value, 1024, 65535);
                Save(true);
            }
        }

        internal bool AutoStart
        {
            get => autoStart;
            set
            {
                autoStart = value;
                Save(true);
            }
        }

        internal LogLevel LogLevel
        {
            get => logLevel;
            set
            {
                logLevel = value;
                Save(true);
            }
        }
    }
}

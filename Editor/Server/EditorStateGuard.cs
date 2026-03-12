using UnityEditor;

namespace Unichan.Editor.Server
{
    /// <summary>
    /// Checks whether the Unity Editor is in a stable state for tool execution.
    /// Returns a reason string if the editor is busy, or null if stable.
    /// </summary>
    internal sealed class EditorStateGuard
    {
        /// <summary>
        /// Returns null if the editor is stable, or a reason string if busy.
        /// </summary>
        public string Check()
        {
            if (EditorApplication.isCompiling)
            {
                return "Editor is compiling";
            }

            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return "Editor is in play mode or transitioning";
            }

            if (EditorApplication.isUpdating)
            {
                return "Editor is updating assets";
            }

            return null;
        }
    }
}

using UnityEditor.SceneManagement;

namespace Unichan.Editor.Tools
{
    /// <summary>
    /// Detects whether the editor is currently in Prefab Isolation (Prefab Stage) mode.
    /// Used by write tools to attach a warning to responses when operating inside a prefab.
    /// </summary>
    internal static class PrefabStageDetector
    {
        private const string PrefabStageWarning =
            "Operating in Prefab Isolation mode. Changes affect the prefab asset.";

        /// <summary>
        /// Returns a warning message if the editor is currently in Prefab Stage mode,
        /// otherwise returns null.
        /// </summary>
        public static string GetWarningIfPrefabStage()
        {
            var prefabStage = PrefabStageUtility.GetCurrentPrefabStage();
            return prefabStage != null ? PrefabStageWarning : null;
        }
    }
}

using UnityEngine;
using UnityEngine.SceneManagement;

namespace Unichan.Editor.Tests
{
    /// <summary>
    /// Helper class for generating benchmark scenes with various GameObject structures.
    /// Used by performance tests to create reproducible large-scale scenes.
    /// </summary>
    internal static class BenchmarkSceneGenerator
    {
        /// <summary>
        /// Generates a flat hierarchy with the specified number of root GameObjects.
        /// All GameObjects are direct children of the scene (no nesting).
        /// </summary>
        /// <param name="rootCount">Number of root GameObjects to create.</param>
        public static void GenerateFlat(int rootCount)
        {
            for (int i = 0; i < rootCount; i++)
            {
                new GameObject($"Root_{i}");
            }
        }

        /// <summary>
        /// Generates a two-level hierarchy: rootCount roots each with childCount children.
        /// Total GO count = rootCount + (rootCount * childCount).
        /// </summary>
        /// <param name="rootCount">Number of root GameObjects to create.</param>
        /// <param name="childCount">Number of children per root GameObject.</param>
        public static void GenerateNested(int rootCount, int childCount)
        {
            for (int i = 0; i < rootCount; i++)
            {
                var root = new GameObject($"Root_{i}");
                for (int j = 0; j < childCount; j++)
                {
                    var child = new GameObject($"Root_{i}_Child_{j}");
                    child.transform.SetParent(root.transform);
                }
            }
        }

        /// <summary>
        /// Generates a three-level hierarchy: rootCount roots, each with childCount children,
        /// each child having grandchildCount grandchildren.
        /// Total GO count = rootCount + (rootCount * childCount) + (rootCount * childCount * grandchildCount).
        /// Example: GenerateDeep(10, 10, 100) = 10 + 100 + 10000 = 10,110 GOs.
        /// </summary>
        /// <param name="rootCount">Number of root GameObjects to create.</param>
        /// <param name="childCount">Number of children per root GameObject.</param>
        /// <param name="grandchildCount">Number of grandchildren per child GameObject.</param>
        public static void GenerateDeep(int rootCount, int childCount, int grandchildCount)
        {
            for (int i = 0; i < rootCount; i++)
            {
                var root = new GameObject($"Root_{i}");
                for (int j = 0; j < childCount; j++)
                {
                    var child = new GameObject($"Root_{i}_Child_{j}");
                    child.transform.SetParent(root.transform);
                    for (int k = 0; k < grandchildCount; k++)
                    {
                        var grandchild = new GameObject($"Root_{i}_Child_{j}_Grand_{k}");
                        grandchild.transform.SetParent(child.transform);
                    }
                }
            }
        }

        /// <summary>
        /// Returns the total number of GameObjects currently in the active scene.
        /// Counts root GOs and all descendants.
        /// </summary>
        public static int CountAllGameObjects()
        {
            var scene = SceneManager.GetActiveScene();
            var roots = scene.GetRootGameObjects();
            int total = 0;
            foreach (var root in roots)
            {
                total += CountGameObjectsInHierarchy(root);
            }
            return total;
        }

        private static int CountGameObjectsInHierarchy(GameObject go)
        {
            int count = 1;
            for (int i = 0; i < go.transform.childCount; i++)
            {
                count += CountGameObjectsInHierarchy(go.transform.GetChild(i).gameObject);
            }
            return count;
        }
    }
}

using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Unichan.Editor.Protocol;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Unichan.Editor.Tools
{
    /// <summary>
    /// MCP tool: get_hierarchy
    /// Returns the scene hierarchy as a nested JSON tree with pagination and depth limiting.
    /// </summary>
    internal sealed class GetHierarchyTool : IExecutableMcpTool
    {
        private const int DefaultDepth = 50;
        private const int MaxDepth = 100;
        private const int DefaultOffset = 0;
        private const int DefaultLimit = 1000;
        private const int MaxLimit = 5000;
        private const int MaxTotalNodes = 50000;

        public string Name => "get_hierarchy";

        public string Description => "Returns the scene hierarchy as a nested JSON tree. " +
            "Supports depth limiting and pagination of root GameObjects.";

        public JObject InputSchema => new JObject
        {
            ["type"] = "object",
            ["properties"] = new JObject
            {
                ["depth"] = new JObject
                {
                    ["type"] = "integer",
                    ["description"] = "Maximum depth of child traversal (default: 50, max: 100)",
                    ["default"] = DefaultDepth
                },
                ["offset"] = new JObject
                {
                    ["type"] = "integer",
                    ["description"] = "Number of root GameObjects to skip (default: 0)",
                    ["default"] = DefaultOffset
                },
                ["limit"] = new JObject
                {
                    ["type"] = "integer",
                    ["description"] = "Maximum number of root GameObjects to return (default: 1000, max: 5000)",
                    ["default"] = DefaultLimit
                },
                ["includeTag"] = new JObject
                {
                    ["type"] = "boolean",
                    ["description"] = "Include the tag field for each GameObject (default: false)",
                    ["default"] = false
                }
            }
        };

        public Task<ToolResult> ExecuteAsync(JObject arguments, CancellationToken cancellationToken)
        {
            var sw = Stopwatch.StartNew();

            var depth = Math.Min(arguments?["depth"]?.Value<int>() ?? DefaultDepth, MaxDepth);
            var offset = arguments?["offset"]?.Value<int>() ?? DefaultOffset;
            var limit = Math.Min(arguments?["limit"]?.Value<int>() ?? DefaultLimit, MaxLimit);
            var includeTag = arguments?["includeTag"]?.Value<bool>() ?? false;

            if (depth < 0) depth = 0;
            if (offset < 0) offset = 0;
            if (limit < 0) limit = 0;

            // Detect Prefab Stage
            var prefabStage = PrefabStageUtility.GetCurrentPrefabStage();
            string context;
            string sceneName;
            GameObject[] rootObjects;

            if (prefabStage != null)
            {
                context = "prefab_stage";
                sceneName = prefabStage.assetPath ?? "PrefabStage";
                rootObjects = prefabStage.scene.GetRootGameObjects();
            }
            else
            {
                context = "main_scene";
                var scene = SceneManager.GetActiveScene();
                sceneName = scene.name;
                rootObjects = scene.GetRootGameObjects();
            }

            var totalRootCount = rootObjects.Length;
            var paginatedRoots = rootObjects.Skip(offset).Take(limit).ToArray();

            int nodeCount = 0;
            bool truncated = false;

            var gameObjectsArray = new JArray();
            foreach (var go in paginatedRoots)
            {
                if (truncated) break;
                gameObjectsArray.Add(BuildGameObjectNode(go, depth, 0, includeTag, ref nodeCount, ref truncated));
            }

            var resultData = new JObject
            {
                ["scene"] = sceneName,
                ["context"] = context,
                ["totalRootCount"] = totalRootCount,
                ["gameObjects"] = gameObjectsArray
            };

            if (truncated)
            {
                resultData["truncated"] = true;
                resultData["truncatedAt"] = nodeCount;
            }

            sw.Stop();
            UnityEngine.Debug.Log($"[unichan:perf] get_hierarchy: {sw.ElapsedMilliseconds}ms, nodes={nodeCount}");

            var content = new JArray
            {
                new JObject
                {
                    ["type"] = "text",
                    ["text"] = resultData.ToString(Newtonsoft.Json.Formatting.None)
                }
            };

            return Task.FromResult(new ToolResult(content));
        }

        private static JObject BuildGameObjectNode(
            GameObject go, int maxDepth, int currentDepth,
            bool includeTag, ref int nodeCount, ref bool truncated)
        {
            nodeCount++;
            if (nodeCount > MaxTotalNodes)
            {
                truncated = true;
            }

            var node = new JObject
            {
                ["name"] = go.name,
                ["instanceId"] = go.GetInstanceID(),
                ["activeSelf"] = go.activeSelf,
                ["layer"] = go.layer,
                ["childCount"] = go.transform.childCount
            };

            if (includeTag)
            {
                node["tag"] = go.tag;
            }

            if (currentDepth < maxDepth && go.transform.childCount > 0 && !truncated)
            {
                var children = new JArray();
                for (int i = 0; i < go.transform.childCount; i++)
                {
                    if (truncated)
                    {
                        node["childrenTruncated"] = true;
                        break;
                    }
                    var child = go.transform.GetChild(i).gameObject;
                    children.Add(BuildGameObjectNode(child, maxDepth, currentDepth + 1, includeTag, ref nodeCount, ref truncated));
                }
                node["children"] = children;
            }
            else
            {
                node["children"] = new JArray();
                if (truncated && go.transform.childCount > 0)
                {
                    node["childrenTruncated"] = true;
                }
            }

            return node;
        }
    }
}

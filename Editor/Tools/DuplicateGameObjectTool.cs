using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Unichan.Editor.Protocol;
using UnityEditor;
using UnityEngine;

namespace Unichan.Editor.Tools
{
    /// <summary>
    /// MCP tool: duplicate_gameobject
    /// Duplicates a GameObject under the same parent and registers the operation with Undo.
    /// Note: Prefab links are not preserved (v0.3 scope).
    /// </summary>
    internal sealed class DuplicateGameObjectTool : IExecutableMcpTool
    {
        public string Name => "duplicate_gameobject";

        public string Description => "Duplicates a GameObject under the same parent. " +
            "Returns the new instanceId, name, and source instanceId. " +
            "The operation is Undo-able. Prefab links are not preserved.";

        public JObject InputSchema => new JObject
        {
            ["type"] = "object",
            ["properties"] = new JObject
            {
                ["instanceId"] = new JObject
                {
                    ["type"] = "integer",
                    ["description"] = "The instance ID of the GameObject to duplicate"
                }
            },
            ["required"] = new JArray { "instanceId" }
        };

        public Task<ToolResult> ExecuteAsync(JObject arguments, CancellationToken cancellationToken)
        {
            var (go, error) = GameObjectResolver.Resolve(arguments);
            if (error != null)
            {
                return Task.FromResult(error);
            }

            var sourceInstanceId = go.GetInstanceID();
            var sourceName = go.name;

            var clone = Object.Instantiate(go, go.transform.parent);
            Undo.RegisterCreatedObjectUndo(clone, $"[unichan] Duplicate GameObject: {sourceName}");
            Undo.SetCurrentGroupName($"[unichan] Duplicate GameObject: {sourceName}");

            var resultData = new JObject
            {
                ["instanceId"] = clone.GetInstanceID(),
                ["name"] = clone.name,
                ["sourceInstanceId"] = sourceInstanceId
            };

            var prefabWarning = PrefabStageDetector.GetWarningIfPrefabStage();
            if (prefabWarning != null)
            {
                resultData["warning"] = prefabWarning;
            }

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
    }
}

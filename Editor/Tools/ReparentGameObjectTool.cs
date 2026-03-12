using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Unichan.Editor.Protocol;
using UnityEditor;
using UnityEngine;

namespace Unichan.Editor.Tools
{
    /// <summary>
    /// MCP tool: reparent_gameobject
    /// Changes the parent of a GameObject. Supports moving to root (null parent)
    /// and preserving world position.
    /// </summary>
    internal sealed class ReparentGameObjectTool : IExecutableMcpTool
    {
        public string Name => "reparent_gameobject";

        public string Description => "Changes the parent of a GameObject. " +
            "Omit parentInstanceId to move the GameObject to the scene root. " +
            "Supports world position preservation. The operation is Undo-able.";

        public JObject InputSchema => new JObject
        {
            ["type"] = "object",
            ["properties"] = new JObject
            {
                ["instanceId"] = new JObject
                {
                    ["type"] = "integer",
                    ["description"] = "The instance ID of the GameObject to reparent"
                },
                ["parentInstanceId"] = new JObject
                {
                    ["type"] = "integer",
                    ["description"] = "The instance ID of the new parent GameObject. Omit or set to null to move to scene root."
                },
                ["worldPositionStays"] = new JObject
                {
                    ["type"] = "boolean",
                    ["description"] = "If true, the world position, rotation, and scale are preserved (default: true)",
                    ["default"] = true
                }
            },
            ["required"] = new JArray { "instanceId" }
        };

        public Task<ToolResult> ExecuteAsync(JObject arguments, CancellationToken cancellationToken)
        {
            // Resolve the target GameObject
            var (go, goError) = GameObjectResolver.Resolve(arguments, "instanceId");
            if (goError != null)
            {
                return Task.FromResult(goError);
            }

            // Resolve the optional parent GameObject
            GameObject newParent = null;
            var parentInstanceIdToken = arguments?["parentInstanceId"];
            if (parentInstanceIdToken != null && parentInstanceIdToken.Type != JTokenType.Null)
            {
                var (parentGo, parentError) = GameObjectResolver.Resolve(arguments, "parentInstanceId");
                if (parentError != null)
                {
                    return Task.FromResult(parentError);
                }
                newParent = parentGo;
            }

            // Circular reference check: if newParent is a descendant of go, reparenting would create a cycle
            if (newParent != null && newParent.transform.IsChildOf(go.transform))
            {
                return Task.FromResult(CreateErrorResult(
                    "Cannot reparent: target is a descendant of the GameObject"));
            }

            // Determine worldPositionStays (default: true)
            var worldPositionStays = arguments?["worldPositionStays"]?.Value<bool>() ?? true;

            var name = go.name;
            var undoGroupName = $"[unichan] Reparent: {name}";

            // Undo.SetTransformParent records the current parent for Undo restoration.
            // It does not perform the actual reparent, so SetParent is called separately.
            // worldPositionStays is only passed to SetParent (Undo API does not accept it).
            Undo.SetTransformParent(go.transform, newParent != null ? newParent.transform : null, undoGroupName);
            go.transform.SetParent(newParent != null ? newParent.transform : null, worldPositionStays);

            // Set the Undo group name
            Undo.SetCurrentGroupName(undoGroupName);

            // Build result
            JToken newParentInstanceIdValue = newParent != null
                ? (JToken)newParent.GetInstanceID()
                : JValue.CreateNull();

            var resultData = new JObject
            {
                ["instanceId"] = go.GetInstanceID(),
                ["name"] = name,
                ["newParentInstanceId"] = newParentInstanceIdValue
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

        private static ToolResult CreateErrorResult(string message)
        {
            var content = new JArray
            {
                new JObject
                {
                    ["type"] = "text",
                    ["text"] = message
                }
            };
            return new ToolResult(content, isError: true);
        }
    }
}

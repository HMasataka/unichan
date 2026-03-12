using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Unichan.Editor.Protocol;
using UnityEditor;
using UnityEngine;

namespace Unichan.Editor.Tools
{
    /// <summary>
    /// MCP tool: create_gameobject
    /// Creates a new GameObject in the current scene with optional name and parent.
    /// The creation is registered with Undo so it can be undone via Ctrl+Z.
    /// </summary>
    internal sealed class CreateGameObjectTool : IExecutableMcpTool
    {
        public string Name => "create_gameobject";

        public string Description => "Creates a new GameObject in the current scene. " +
            "Optionally specify a name (default: \"New GameObject\") and a parentInstanceId to attach it as a child. " +
            "The operation is Undo-able.";

        public JObject InputSchema => new JObject
        {
            ["type"] = "object",
            ["properties"] = new JObject
            {
                ["name"] = new JObject
                {
                    ["type"] = "string",
                    ["description"] = "Name for the new GameObject (default: \"New GameObject\")"
                },
                ["parentInstanceId"] = new JObject
                {
                    ["type"] = "integer",
                    ["description"] = "Instance ID of the parent GameObject. If omitted, the object is created at the root."
                }
            }
        };

        public Task<ToolResult> ExecuteAsync(JObject arguments, CancellationToken cancellationToken)
        {
            var nameToken = arguments?["name"];
            var goName = nameToken != null ? nameToken.Value<string>() : "New GameObject";
            if (string.IsNullOrEmpty(goName))
            {
                goName = "New GameObject";
            }

            // Validate parent before creating the GameObject to avoid Undo stack pollution
            GameObject parent = null;
            var parentInstanceIdToken = arguments?["parentInstanceId"];
            if (parentInstanceIdToken != null && parentInstanceIdToken.Type != JTokenType.Null)
            {
                var parentArgs = new JObject { ["parentInstanceId"] = parentInstanceIdToken };
                var (parentGo, parentError) = GameObjectResolver.Resolve(parentArgs, "parentInstanceId");
                if (parentError != null)
                {
                    return Task.FromResult(parentError);
                }
                parent = parentGo;
            }

            var go = new GameObject(goName);
            Undo.RegisterCreatedObjectUndo(go, $"[unichan] Create GameObject: {goName}");

            if (parent != null)
            {
                Undo.SetTransformParent(go.transform, parent.transform, $"[unichan] Create GameObject: {goName}");
                go.transform.SetParent(parent.transform, worldPositionStays: false);
            }

            Undo.SetCurrentGroupName($"[unichan] Create GameObject: {goName}");

            var resultData = new JObject
            {
                ["instanceId"] = go.GetInstanceID(),
                ["name"] = go.name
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

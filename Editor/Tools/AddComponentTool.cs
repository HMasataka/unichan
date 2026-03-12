using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Unichan.Editor.Protocol;
using UnityEditor;
using UnityEngine;

namespace Unichan.Editor.Tools
{
    /// <summary>
    /// MCP tool: add_component
    /// Adds a component of the specified type to a GameObject identified by instanceId.
    /// Supports DisallowMultipleComponent detection and full Undo integration.
    /// </summary>
    internal sealed class AddComponentTool : IExecutableMcpTool
    {
        public string Name => "add_component";

        public string Description => "Adds a component of the specified type to a GameObject. " +
            "If the component type has DisallowMultipleComponent and one already exists, " +
            "returns the existing component without error. Supports Undo.";

        public JObject InputSchema => new JObject
        {
            ["type"] = "object",
            ["properties"] = new JObject
            {
                ["instanceId"] = new JObject
                {
                    ["type"] = "integer",
                    ["description"] = "The instance ID of the target GameObject"
                },
                ["componentType"] = new JObject
                {
                    ["type"] = "string",
                    ["description"] = "The component type name to add (e.g. \"Rigidbody\", \"UnityEngine.BoxCollider\")"
                }
            },
            ["required"] = new JArray { "instanceId", "componentType" }
        };

        public Task<ToolResult> ExecuteAsync(JObject arguments, CancellationToken cancellationToken)
        {
            // Step 1: Resolve GameObject
            var (go, goError) = GameObjectResolver.Resolve(arguments);
            if (goError != null)
            {
                return Task.FromResult(goError);
            }

            // Step 2: Resolve component type
            var (resolvedType, typeError) = ComponentTypeResolver.Resolve(arguments);
            if (typeError != null)
            {
                return Task.FromResult(typeError);
            }

            // Step 3: DisallowMultipleComponent check
            bool disallowMultiple = resolvedType.IsDefined(typeof(DisallowMultipleComponent), true);
            if (disallowMultiple)
            {
                var existing = go.GetComponent(resolvedType);
                if (existing != null)
                {
                    var existingResult = new JObject
                    {
                        ["componentInstanceId"] = existing.GetInstanceID(),
                        ["componentType"] = resolvedType.Name,
                        ["gameObjectInstanceId"] = go.GetInstanceID(),
                        ["alreadyExisted"] = true
                    };
                    var existingContent = new JArray
                    {
                        new JObject
                        {
                            ["type"] = "text",
                            ["text"] = existingResult.ToString(Newtonsoft.Json.Formatting.None)
                        }
                    };
                    return Task.FromResult(new ToolResult(existingContent));
                }
            }

            // Step 4: Add component via ObjectFactory (handles Undo internally)
            var component = ObjectFactory.AddComponent(go, resolvedType);

            // Step 5: Set Undo group name
            string componentTypeName = arguments?["componentType"]?.Value<string>() ?? resolvedType.Name;
            Undo.SetCurrentGroupName($"[unichan] Add Component: {componentTypeName}");

            var resultData = new JObject
            {
                ["componentInstanceId"] = component.GetInstanceID(),
                ["componentType"] = resolvedType.Name,
                ["gameObjectInstanceId"] = go.GetInstanceID(),
                ["alreadyExisted"] = false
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

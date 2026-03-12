using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Unichan.Editor.Protocol;
using UnityEditor;
using UnityEngine;

namespace Unichan.Editor.Tools
{
    /// <summary>
    /// MCP tool: get_gameobject_info
    /// Returns detailed information about a GameObject by its instanceId,
    /// including transform, components, and serialized fields.
    /// </summary>
    internal sealed class GetGameObjectInfoTool : IExecutableMcpTool
    {
        public string Name => "get_gameobject_info";

        public string Description => "Returns detailed information about a GameObject including " +
            "transform, components, and serialized fields. Requires an instanceId obtained from get_hierarchy.";

        public JObject InputSchema => new JObject
        {
            ["type"] = "object",
            ["properties"] = new JObject
            {
                ["instanceId"] = new JObject
                {
                    ["type"] = "integer",
                    ["description"] = "The instance ID of the GameObject to inspect"
                }
            },
            ["required"] = new JArray { "instanceId" }
        };

        public Task<ToolResult> ExecuteAsync(JObject arguments, CancellationToken cancellationToken)
        {
            var instanceIdToken = arguments?["instanceId"];
            if (instanceIdToken == null)
            {
                return Task.FromResult(CreateErrorResult("Missing required parameter: instanceId"));
            }

            int instanceId;
            try
            {
                instanceId = instanceIdToken.Value<int>();
            }
            catch
            {
                return Task.FromResult(CreateErrorResult("Parameter 'instanceId' must be an integer"));
            }

            var obj = EditorUtility.InstanceIDToObject(instanceId);
            if (obj == null)
            {
                return Task.FromResult(CreateErrorResult($"No object found with instanceId: {instanceId}"));
            }

            var go = obj as GameObject;
            if (go == null)
            {
                return Task.FromResult(CreateErrorResult(
                    $"Object with instanceId {instanceId} is not a GameObject (type: {obj.GetType().Name})"));
            }

            var transform = go.transform;
            var transformObj = new JObject
            {
                ["localPosition"] = new JObject
                {
                    ["x"] = transform.localPosition.x,
                    ["y"] = transform.localPosition.y,
                    ["z"] = transform.localPosition.z
                },
                ["localRotation"] = new JObject
                {
                    ["x"] = transform.localRotation.x,
                    ["y"] = transform.localRotation.y,
                    ["z"] = transform.localRotation.z,
                    ["w"] = transform.localRotation.w
                },
                ["localScale"] = new JObject
                {
                    ["x"] = transform.localScale.x,
                    ["y"] = transform.localScale.y,
                    ["z"] = transform.localScale.z
                }
            };

            var components = go.GetComponents<Component>();
            var componentsArray = new JArray();

            foreach (var component in components)
            {
                if (component == null)
                {
                    // Missing script component
                    componentsArray.Add(new JObject
                    {
                        ["type"] = "<missing>",
                        ["fields"] = new JArray()
                    });
                    continue;
                }

                var componentObj = new JObject
                {
                    ["type"] = component.GetType().Name,
                    ["instanceId"] = component.GetInstanceID(),
                    ["fields"] = SerializedPropertyConverter.GetFieldDescriptors(component)
                };

                componentsArray.Add(componentObj);
            }

            var resultData = new JObject
            {
                ["name"] = go.name,
                ["instanceId"] = go.GetInstanceID(),
                ["activeSelf"] = go.activeSelf,
                ["activeInHierarchy"] = go.activeInHierarchy,
                ["tag"] = go.tag,
                ["layer"] = go.layer,
                ["isStatic"] = go.isStatic,
                ["transform"] = transformObj,
                ["components"] = componentsArray
            };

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

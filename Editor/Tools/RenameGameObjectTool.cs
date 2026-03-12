using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Unichan.Editor.Protocol;
using UnityEditor;

namespace Unichan.Editor.Tools
{
    /// <summary>
    /// MCP tool: rename_gameobject
    /// Renames a GameObject by its instanceId and registers the change with Unity's Undo system.
    /// </summary>
    internal sealed class RenameGameObjectTool : IExecutableMcpTool
    {
        public string Name => "rename_gameobject";

        public string Description => "Renames a GameObject identified by its instanceId. " +
            "The operation is registered with Unity's Undo system so it can be reverted.";

        public JObject InputSchema => new JObject
        {
            ["type"] = "object",
            ["properties"] = new JObject
            {
                ["instanceId"] = new JObject
                {
                    ["type"] = "integer",
                    ["description"] = "The instance ID of the GameObject to rename"
                },
                ["name"] = new JObject
                {
                    ["type"] = "string",
                    ["description"] = "The new name for the GameObject"
                }
            },
            ["required"] = new JArray { "instanceId", "name" }
        };

        public Task<ToolResult> ExecuteAsync(JObject arguments, CancellationToken cancellationToken)
        {
            var (go, error) = GameObjectResolver.Resolve(arguments);
            if (error != null)
            {
                return Task.FromResult(error);
            }

            var nameToken = arguments?["name"];
            if (nameToken == null)
            {
                return Task.FromResult(CreateErrorResult("Missing required parameter: name"));
            }

            var newName = nameToken.Value<string>();
            if (string.IsNullOrEmpty(newName))
            {
                return Task.FromResult(CreateErrorResult("Parameter 'name' must not be null or empty"));
            }

            var oldName = go.name;
            var undoMessage = $"[unichan] Rename GameObject: {oldName} -> {newName}";

            Undo.RecordObject(go, undoMessage);
            go.name = newName;
            Undo.SetCurrentGroupName(undoMessage);

            var resultData = new JObject
            {
                ["instanceId"] = go.GetInstanceID(),
                ["oldName"] = oldName,
                ["newName"] = go.name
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

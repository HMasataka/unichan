using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Unichan.Editor.Protocol;
using UnityEditor;

namespace Unichan.Editor.Tools
{
    /// <summary>
    /// MCP tool: delete_gameobject
    /// Deletes a GameObject (and all its children) by instanceId.
    /// The operation is registered with Unity's Undo system so it can be reverted.
    /// </summary>
    internal sealed class DeleteGameObjectTool : IExecutableMcpTool
    {
        public string Name => "delete_gameobject";

        public string Description =>
            "Deletes a GameObject and all its children by instanceId. " +
            "The operation is undoable via Undo.PerformUndo(). " +
            "Requires an instanceId obtained from get_hierarchy or get_gameobject_info.";

        public JObject InputSchema => new JObject
        {
            ["type"] = "object",
            ["properties"] = new JObject
            {
                ["instanceId"] = new JObject
                {
                    ["type"] = "integer",
                    ["description"] = "The instance ID of the GameObject to delete"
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

            var instanceId = go.GetInstanceID();
            var name = go.name;

            Undo.DestroyObjectImmediate(go);
            Undo.SetCurrentGroupName($"[unichan] Delete GameObject: {name}");

            var resultData = new JObject
            {
                ["deleted"] = true,
                ["instanceId"] = instanceId,
                ["name"] = name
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

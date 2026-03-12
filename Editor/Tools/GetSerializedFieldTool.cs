using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Unichan.Editor.Protocol;
using UnityEditor;
using UnityEngine;

namespace Unichan.Editor.Tools
{
    /// <summary>
    /// MCP tool: get_serialized_field
    /// Returns the value of a specific serialized field on a Component
    /// identified by its instance ID.
    /// Read-only — no Undo operation required.
    /// </summary>
    internal sealed class GetSerializedFieldTool : IExecutableMcpTool
    {
        public string Name => "get_serialized_field";

        public string Description =>
            "Returns the value of a specific serialized field on a Component. " +
            "Requires a componentInstanceId obtained from get_gameobject_info and the fieldName to read.";

        public JObject InputSchema => new JObject
        {
            ["type"] = "object",
            ["properties"] = new JObject
            {
                ["componentInstanceId"] = new JObject
                {
                    ["type"] = "integer",
                    ["description"] = "The instance ID of the Component to inspect"
                },
                ["fieldName"] = new JObject
                {
                    ["type"] = "string",
                    ["description"] = "The serialized field name to read"
                }
            },
            ["required"] = new JArray { "componentInstanceId", "fieldName" }
        };

        public Task<ToolResult> ExecuteAsync(JObject arguments, CancellationToken cancellationToken)
        {
            // --- Resolve Component ---
            var (component, componentError) = ComponentResolver.Resolve(arguments);
            if (componentError != null)
            {
                return Task.FromResult(componentError);
            }

            var componentInstanceId = component.GetInstanceID();

            // --- Parse fieldName ---
            var fieldNameToken = arguments["fieldName"];
            if (fieldNameToken == null)
            {
                return Task.FromResult(CreateErrorResult("Missing required parameter: fieldName"));
            }

            string fieldName;
            try
            {
                fieldName = fieldNameToken.Value<string>();
            }
            catch
            {
                return Task.FromResult(CreateErrorResult("Parameter 'fieldName' must be a string"));
            }

            if (string.IsNullOrEmpty(fieldName))
            {
                return Task.FromResult(CreateErrorResult("Parameter 'fieldName' must not be empty"));
            }

            // --- Find Property ---
            var so = new SerializedObject(component);
            var prop = so.FindProperty(fieldName);
            if (prop == null)
            {
                var availableFields = SerializedPropertyConverter.GetFieldDescriptors(component);
                var fieldNames = new JArray();
                foreach (var field in availableFields)
                {
                    fieldNames.Add(field["name"]);
                }
                return Task.FromResult(CreateErrorResult(
                    $"Field '{fieldName}' not found on component '{component.GetType().Name}'. " +
                    $"Available fields: {fieldNames.ToString(Newtonsoft.Json.Formatting.None)}"));
            }

            // --- Convert Value ---
            var value = SerializedPropertyConverter.ToJToken(prop);

            var resultData = new JObject
            {
                ["componentInstanceId"] = componentInstanceId,
                ["fieldName"] = fieldName,
                ["type"] = prop.propertyType.ToString(),
                ["value"] = value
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

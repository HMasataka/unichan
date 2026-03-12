using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Unichan.Editor.Protocol;
using UnityEditor;
using UnityEngine;

namespace Unichan.Editor.Tools
{
    /// <summary>
    /// MCP tool: set_serialized_field
    /// Sets a serialized field on a Component by its instance ID.
    /// Uses SerializedObject/ApplyModifiedProperties for Undo support.
    /// </summary>
    internal sealed class SetSerializedFieldTool : IExecutableMcpTool
    {
        public string Name => "set_serialized_field";

        public string Description => "Sets a serialized field on a Component by its instance ID. " +
            "Supports int, float, string, bool, enum, Vector2, Vector3, Vector4, and Color field types. " +
            "The change is recorded in the Undo history.";

        public JObject InputSchema => new JObject
        {
            ["type"] = "object",
            ["properties"] = new JObject
            {
                ["componentInstanceId"] = new JObject
                {
                    ["type"] = "integer",
                    ["description"] = "The instance ID of the Component to modify"
                },
                ["fieldName"] = new JObject
                {
                    ["type"] = "string",
                    ["description"] = "The serialized field name (e.g. 'm_Mass', 'speed')"
                },
                ["value"] = new JObject
                {
                    ["description"] = "The new value to set. Type depends on the field: number for int/float, string for string, bool for bool, string/int for enum, {x,y} for Vector2, {x,y,z} for Vector3, {x,y,z,w} for Vector4, {r,g,b,a} for Color"
                }
            },
            ["required"] = new JArray { "componentInstanceId", "fieldName", "value" }
        };

        public Task<ToolResult> ExecuteAsync(JObject arguments, CancellationToken cancellationToken)
        {
            // Resolve component by instance ID
            var (component, componentError) = ComponentResolver.Resolve(arguments);
            if (componentError != null)
            {
                return Task.FromResult(componentError);
            }

            var componentInstanceId = component.GetInstanceID();

            // Validate fieldName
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

            // Validate value
            var value = arguments["value"];
            if (value == null)
            {
                return Task.FromResult(CreateErrorResult("Missing required parameter: value"));
            }

            // Set up SerializedObject
            var so = new SerializedObject(component);
            so.Update();

            // Find the property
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
                    $"Field '{fieldName}' not found on {component.GetType().Name}. " +
                    $"Available fields: {fieldNames.ToString(Newtonsoft.Json.Formatting.None)}"));
            }

            // Set the value
            var (success, error) = SerializedPropertyConverter.SetValue(prop, value);
            if (!success)
            {
                return Task.FromResult(CreateErrorResult(error));
            }

            // Apply changes (ApplyModifiedProperties internally records Undo)
            so.ApplyModifiedProperties();

            // Name the Undo group
            Undo.SetCurrentGroupName($"[unichan] Set Field: {component.GetType().Name}.{fieldName}");

            // Re-read the new value
            so.Update();
            var newProp = so.FindProperty(fieldName);
            var newValue = SerializedPropertyConverter.ToJToken(newProp);

            var resultData = new JObject
            {
                ["componentInstanceId"] = componentInstanceId,
                ["fieldName"] = fieldName,
                ["newValue"] = newValue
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

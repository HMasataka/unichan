using Newtonsoft.Json.Linq;
using Unichan.Editor.Protocol;
using UnityEditor;
using UnityEngine;

namespace Unichan.Editor.Tools
{
    /// <summary>
    /// Utility for resolving a Component from a componentInstanceId parameter in a JObject.
    /// Centralises the componentInstanceId-to-Component lookup logic shared across field tools.
    /// </summary>
    internal static class ComponentResolver
    {
        /// <summary>
        /// Resolves a Component from a JObject argument using the specified parameter name.
        /// </summary>
        /// <param name="arguments">The tool arguments JObject.</param>
        /// <param name="paramName">The parameter name that holds the componentInstanceId (default: "componentInstanceId").</param>
        /// <returns>
        /// On success: (component, null) where component is the resolved Component.<br/>
        /// On failure: (null, errorResult) where errorResult is a ToolResult with isError:true.
        /// </returns>
        public static (Component component, ToolResult error) Resolve(JObject arguments, string paramName = "componentInstanceId")
        {
            var instanceIdToken = arguments?[paramName];
            if (instanceIdToken == null)
            {
                return (null, CreateErrorResult($"Missing required parameter: {paramName}"));
            }

            int instanceId;
            try
            {
                instanceId = instanceIdToken.Value<int>();
            }
            catch
            {
                return (null, CreateErrorResult($"Parameter '{paramName}' must be an integer"));
            }

            var obj = EditorUtility.InstanceIDToObject(instanceId);
            if (obj == null)
            {
                return (null, CreateErrorResult($"No object found with componentInstanceId: {instanceId}"));
            }

            var component = obj as Component;
            if (component == null)
            {
                return (null, CreateErrorResult(
                    $"Object with componentInstanceId {instanceId} is not a Component (type: {obj.GetType().Name})"));
            }

            return (component, null);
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

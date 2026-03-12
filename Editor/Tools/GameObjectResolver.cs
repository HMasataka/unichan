using Newtonsoft.Json.Linq;
using Unichan.Editor.Protocol;
using UnityEditor;
using UnityEngine;

namespace Unichan.Editor.Tools
{
    /// <summary>
    /// Utility for resolving a GameObject from an instanceId parameter in a JObject.
    /// Centralises the instanceId-to-GameObject lookup logic shared across write tools.
    /// </summary>
    internal static class GameObjectResolver
    {
        /// <summary>
        /// Resolves a GameObject from a JObject argument using the specified parameter name.
        /// </summary>
        /// <param name="arguments">The tool arguments JObject.</param>
        /// <param name="paramName">The parameter name that holds the instanceId (default: "instanceId").</param>
        /// <returns>
        /// On success: (go, null) where go is the resolved GameObject.<br/>
        /// On failure: (null, errorResult) where errorResult is a ToolResult with isError:true.
        /// </returns>
        public static (GameObject go, ToolResult error) Resolve(JObject arguments, string paramName = "instanceId")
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
                return (null, CreateErrorResult($"No object found with instanceId: {instanceId}"));
            }

            var go = obj as GameObject;
            if (go == null)
            {
                return (null, CreateErrorResult(
                    $"Object with instanceId {instanceId} is not a GameObject (type: {obj.GetType().Name})"));
            }

            return (go, null);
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

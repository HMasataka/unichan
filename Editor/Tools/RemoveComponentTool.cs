using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Unichan.Editor.Protocol;
using UnityEditor;
using UnityEngine;

namespace Unichan.Editor.Tools
{
    /// <summary>
    /// MCP tool: remove_component
    /// Removes a component from a GameObject by instanceId and component type name.
    /// Prevents removal of Transform and enforces RequireComponent constraints.
    /// All removals are registered with Unity Undo so they can be reverted.
    /// </summary>
    internal sealed class RemoveComponentTool : IExecutableMcpTool
    {
        public string Name => "remove_component";

        public string Description =>
            "Removes a component from a GameObject. Requires instanceId (from get_hierarchy) " +
            "and componentType (e.g. \"Rigidbody\"). Transform cannot be removed. " +
            "RequireComponent constraints are enforced. The operation is Undo-able.";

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
                    ["description"] = "The component type name to remove (e.g. \"Rigidbody\", \"UnityEngine.BoxCollider\")"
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

            // Step 3: Prevent Transform removal
            if (resolvedType == typeof(Transform))
            {
                return Task.FromResult(CreateErrorResult("Cannot remove Transform component"));
            }

            // Step 4: Get the component instance
            var component = go.GetComponent(resolvedType);
            if (component == null)
            {
                return Task.FromResult(CreateErrorResult(
                    $"Component {resolvedType.Name} not found on GameObject {go.name}"));
            }

            // Step 5: RequireComponent constraint check
            var requireError = CheckRequireComponentConstraints(go, resolvedType);
            if (requireError != null)
            {
                return Task.FromResult(CreateErrorResult(requireError));
            }

            // Step 6: Remove component via Undo API
            Undo.DestroyObjectImmediate(component);

            // Step 7: Set Undo group name
            var componentTypeName = arguments["componentType"]?.Value<string>() ?? resolvedType.Name;
            Undo.SetCurrentGroupName($"[unichan] Remove Component: {componentTypeName}");

            var resultData = new JObject
            {
                ["removed"] = true,
                ["componentType"] = resolvedType.Name,
                ["gameObjectInstanceId"] = go.GetInstanceID()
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

        /// <summary>
        /// Checks whether any remaining component on the GameObject requires the type being removed.
        /// Returns an error message if a RequireComponent constraint would be violated, or null if safe.
        /// </summary>
        private static string CheckRequireComponentConstraints(GameObject go, Type typeToRemove)
        {
            var components = go.GetComponents<Component>();

            foreach (var comp in components)
            {
                if (comp == null)
                {
                    continue;
                }

                var compType = comp.GetType();

                // Skip the component being removed itself
                if (compType == typeToRemove)
                {
                    continue;
                }

                // Walk the RequireComponent attributes on this component's type hierarchy
                var requireAttribs = GetRequireComponentAttributes(compType);
                foreach (var attrib in requireAttribs)
                {
                    if (IsTypeRequired(attrib, typeToRemove))
                    {
                        return $"Cannot remove {typeToRemove.Name}: required by {compType.Name} (RequireComponent)";
                    }
                }
            }

            return null;
        }

        /// <summary>
        /// Collects all RequireComponent attributes from a type and its base classes.
        /// </summary>
        private static List<RequireComponent> GetRequireComponentAttributes(Type type)
        {
            var result = new List<RequireComponent>();
            var current = type;
            while (current != null && current != typeof(object))
            {
                var attribs = current.GetCustomAttributes(typeof(RequireComponent), inherit: false);
                foreach (var attrib in attribs)
                {
                    if (attrib is RequireComponent rc)
                    {
                        result.Add(rc);
                    }
                }
                current = current.BaseType;
            }
            return result;
        }

        /// <summary>
        /// Returns true if the RequireComponent attribute specifies the given type (m_Type0/1/2).
        /// </summary>
        private static bool IsTypeRequired(RequireComponent attrib, Type typeToRemove)
        {
            return IsAssignableTo(attrib.m_Type0, typeToRemove)
                || IsAssignableTo(attrib.m_Type1, typeToRemove)
                || IsAssignableTo(attrib.m_Type2, typeToRemove);
        }

        private static bool IsAssignableTo(Type required, Type typeToRemove)
        {
            if (required == null)
            {
                return false;
            }
            return required == typeToRemove || required.IsAssignableFrom(typeToRemove);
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

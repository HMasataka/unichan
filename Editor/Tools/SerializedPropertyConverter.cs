using System;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

namespace Unichan.Editor.Tools
{
    /// <summary>
    /// Converts SerializedProperty values to JToken representations.
    /// Used by GetGameObjectInfoTool and future tools (get_serialized_field, set_serialized_field).
    /// </summary>
    internal static class SerializedPropertyConverter
    {
        private const int DefaultMaxDepth = 3;

        /// <summary>
        /// Converts a SerializedProperty value to a JToken.
        /// Returns "<truncated>" when depth limit is exceeded.
        /// Returns "<unsupported: TypeName>" for unhandled types.
        /// </summary>
        public static JToken ToJToken(SerializedProperty property, int currentDepth = 0, int maxDepth = DefaultMaxDepth)
        {
            if (property == null)
            {
                return JValue.CreateNull();
            }

            if (currentDepth > maxDepth)
            {
                return new JValue("<truncated>");
            }

            switch (property.propertyType)
            {
                case SerializedPropertyType.Integer:
                    return new JValue(property.intValue);

                case SerializedPropertyType.Float:
                    return new JValue(property.floatValue);

                case SerializedPropertyType.Boolean:
                    return new JValue(property.boolValue);

                case SerializedPropertyType.String:
                    return new JValue(property.stringValue);

                case SerializedPropertyType.Enum:
                    return new JObject
                    {
                        ["name"] = property.enumNames.Length > property.enumValueIndex && property.enumValueIndex >= 0
                            ? property.enumNames[property.enumValueIndex]
                            : property.enumValueIndex.ToString(),
                        ["value"] = property.enumValueIndex
                    };

                case SerializedPropertyType.Vector2:
                    var v2 = property.vector2Value;
                    return new JObject
                    {
                        ["x"] = v2.x,
                        ["y"] = v2.y
                    };

                case SerializedPropertyType.Vector3:
                    var v3 = property.vector3Value;
                    return new JObject
                    {
                        ["x"] = v3.x,
                        ["y"] = v3.y,
                        ["z"] = v3.z
                    };

                case SerializedPropertyType.Vector4:
                    var v4 = property.vector4Value;
                    return new JObject
                    {
                        ["x"] = v4.x,
                        ["y"] = v4.y,
                        ["z"] = v4.z,
                        ["w"] = v4.w
                    };

                case SerializedPropertyType.Color:
                    var color = property.colorValue;
                    return new JObject
                    {
                        ["r"] = color.r,
                        ["g"] = color.g,
                        ["b"] = color.b,
                        ["a"] = color.a
                    };

                case SerializedPropertyType.Quaternion:
                    var q = property.quaternionValue;
                    return new JObject
                    {
                        ["x"] = q.x,
                        ["y"] = q.y,
                        ["z"] = q.z,
                        ["w"] = q.w
                    };

                case SerializedPropertyType.ObjectReference:
                    var obj = property.objectReferenceValue;
                    if (obj == null)
                    {
                        return JValue.CreateNull();
                    }
                    return new JObject
                    {
                        ["instanceId"] = obj.GetInstanceID(),
                        ["name"] = obj.name,
                        ["type"] = obj.GetType().Name
                    };

                case SerializedPropertyType.Rect:
                    var rect = property.rectValue;
                    return new JObject
                    {
                        ["x"] = rect.x,
                        ["y"] = rect.y,
                        ["width"] = rect.width,
                        ["height"] = rect.height
                    };

                case SerializedPropertyType.Bounds:
                    var bounds = property.boundsValue;
                    return new JObject
                    {
                        ["center"] = new JObject
                        {
                            ["x"] = bounds.center.x,
                            ["y"] = bounds.center.y,
                            ["z"] = bounds.center.z
                        },
                        ["size"] = new JObject
                        {
                            ["x"] = bounds.size.x,
                            ["y"] = bounds.size.y,
                            ["z"] = bounds.size.z
                        }
                    };

                case SerializedPropertyType.Vector2Int:
                    var v2i = property.vector2IntValue;
                    return new JObject
                    {
                        ["x"] = v2i.x,
                        ["y"] = v2i.y
                    };

                case SerializedPropertyType.Vector3Int:
                    var v3i = property.vector3IntValue;
                    return new JObject
                    {
                        ["x"] = v3i.x,
                        ["y"] = v3i.y,
                        ["z"] = v3i.z
                    };

                case SerializedPropertyType.RectInt:
                    var rectInt = property.rectIntValue;
                    return new JObject
                    {
                        ["x"] = rectInt.x,
                        ["y"] = rectInt.y,
                        ["width"] = rectInt.width,
                        ["height"] = rectInt.height
                    };

                case SerializedPropertyType.BoundsInt:
                    var boundsInt = property.boundsIntValue;
                    return new JObject
                    {
                        ["position"] = new JObject
                        {
                            ["x"] = boundsInt.position.x,
                            ["y"] = boundsInt.position.y,
                            ["z"] = boundsInt.position.z
                        },
                        ["size"] = new JObject
                        {
                            ["x"] = boundsInt.size.x,
                            ["y"] = boundsInt.size.y,
                            ["z"] = boundsInt.size.z
                        }
                    };

                case SerializedPropertyType.ArraySize:
                    return new JValue(property.intValue);

                case SerializedPropertyType.Generic:
                    if (property.isArray)
                    {
                        var arr = new JArray();
                        for (int i = 0; i < property.arraySize; i++)
                        {
                            arr.Add(ToJToken(property.GetArrayElementAtIndex(i), currentDepth + 1, maxDepth));
                        }
                        return arr;
                    }
                    // Generic struct/class: iterate visible children
                    var obj2 = new JObject();
                    var iter = property.Copy();
                    var end = iter.GetEndProperty();
                    if (iter.NextVisible(true))
                    {
                        while (!SerializedProperty.EqualContents(iter, end))
                        {
                            obj2[iter.name] = ToJToken(iter, currentDepth + 1, maxDepth);
                            if (!iter.NextVisible(false))
                            {
                                break;
                            }
                        }
                    }
                    return obj2;

                case SerializedPropertyType.LayerMask:
                    return new JValue(property.intValue);

                default:
                    return new JValue($"<unsupported: {property.propertyType}>");
            }
        }

        /// <summary>
        /// Returns a JArray of field descriptors for a Component's serialized fields.
        /// Each element: {"name": "fieldName", "type": "PropertyType", "value": ...}
        /// </summary>
        public static JArray GetFieldDescriptors(Component component, int maxDepth = DefaultMaxDepth)
        {
            var fields = new JArray();

            if (component == null)
            {
                return fields;
            }

            SerializedObject serializedObject;
            try
            {
                serializedObject = new SerializedObject(component);
            }
            catch (Exception)
            {
                return fields;
            }

            var iterator = serializedObject.GetIterator();
            if (!iterator.NextVisible(true))
            {
                return fields;
            }

            do
            {
                // Skip the m_Script field (internal Unity reference to the MonoScript)
                if (iterator.name == "m_Script" && iterator.propertyType == SerializedPropertyType.ObjectReference)
                {
                    continue;
                }

                var field = new JObject
                {
                    ["name"] = iterator.name,
                    ["type"] = iterator.propertyType.ToString(),
                    ["value"] = ToJToken(iterator, 0, maxDepth)
                };

                fields.Add(field);
            }
            while (iterator.NextVisible(false));

            return fields;
        }
    }
}

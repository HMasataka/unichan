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
                        const int maxArrayElements = 100;
                        var arr = new JArray();
                        var totalElements = property.arraySize;
                        var limit = totalElements <= maxArrayElements ? totalElements : maxArrayElements;
                        for (int i = 0; i < limit; i++)
                        {
                            arr.Add(ToJToken(property.GetArrayElementAtIndex(i), currentDepth + 1, maxDepth));
                        }
                        if (totalElements > maxArrayElements)
                        {
                            arr.Add(new JValue($"<truncated: {totalElements - maxArrayElements} more elements>"));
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

        private const string SupportedTypesMessage =
            "Supported types: int, float, string, bool, enum, Vector2, Vector3, Vector4, Color";

        /// <summary>
        /// Sets a SerializedProperty value from a JToken.
        /// Inverse of ToJToken, supporting 9 property types.
        /// </summary>
        public static (bool success, string error) SetValue(SerializedProperty property, JToken value)
        {
            if (property == null)
            {
                return (false, "Property is null");
            }

            if (value == null || value.Type == JTokenType.Null)
            {
                return (false, "Value is null");
            }

            switch (property.propertyType)
            {
                case SerializedPropertyType.Integer:
                    return SetIntValue(property, value);

                case SerializedPropertyType.Float:
                    return SetFloatValue(property, value);

                case SerializedPropertyType.String:
                    return SetStringValue(property, value);

                case SerializedPropertyType.Boolean:
                    return SetBoolValue(property, value);

                case SerializedPropertyType.Enum:
                    return SetEnumValue(property, value);

                case SerializedPropertyType.Vector2:
                    return SetVector2Value(property, value);

                case SerializedPropertyType.Vector3:
                    return SetVector3Value(property, value);

                case SerializedPropertyType.Vector4:
                    return SetVector4Value(property, value);

                case SerializedPropertyType.Color:
                    return SetColorValue(property, value);

                default:
                    return (false, $"Unsupported property type: {property.propertyType}. {SupportedTypesMessage}");
            }
        }

        private static (bool success, string error) SetIntValue(SerializedProperty property, JToken value)
        {
            try
            {
                property.intValue = value.Value<int>();
                return (true, null);
            }
            catch (Exception)
            {
                return (false, $"Cannot convert value to int: {value}");
            }
        }

        private static (bool success, string error) SetFloatValue(SerializedProperty property, JToken value)
        {
            float floatVal;
            try
            {
                floatVal = value.Value<float>();
            }
            catch (Exception)
            {
                return (false, $"Cannot convert value to float: {value}");
            }

            if (float.IsNaN(floatVal))
            {
                return (false, "NaN is not a valid float value");
            }

            if (float.IsInfinity(floatVal))
            {
                return (false, "Infinity is not a valid float value");
            }

            property.floatValue = floatVal;
            return (true, null);
        }

        private static (bool success, string error) SetStringValue(SerializedProperty property, JToken value)
        {
            try
            {
                property.stringValue = value.Value<string>();
                return (true, null);
            }
            catch (Exception)
            {
                return (false, $"Cannot convert value to string: {value}");
            }
        }

        private static (bool success, string error) SetBoolValue(SerializedProperty property, JToken value)
        {
            try
            {
                property.boolValue = value.Value<bool>();
                return (true, null);
            }
            catch (Exception)
            {
                return (false, $"Cannot convert value to bool: {value}");
            }
        }

        private static (bool success, string error) SetEnumValue(SerializedProperty property, JToken value)
        {
            var enumNames = property.enumNames;

            if (value.Type == JTokenType.String)
            {
                var name = value.Value<string>();
                var index = Array.IndexOf(enumNames, name);
                if (index < 0)
                {
                    var validValues = string.Join(", ", enumNames);
                    return (false, $"Invalid enum value: '{name}'. Valid values: {validValues}");
                }

                property.enumValueIndex = index;
                return (true, null);
            }

            if (value.Type == JTokenType.Integer)
            {
                var index = value.Value<int>();
                if (index < 0 || index >= enumNames.Length)
                {
                    var validValues = string.Join(", ", enumNames);
                    return (false,
                        $"Enum index {index} out of range (0-{enumNames.Length - 1}). Valid values: {validValues}");
                }

                property.enumValueIndex = index;
                return (true, null);
            }

            var validNames = string.Join(", ", enumNames);
            return (false, $"Enum value must be a string (name) or integer (index). Valid values: {validNames}");
        }

        private static (bool success, string error) SetVector2Value(SerializedProperty property, JToken value)
        {
            if (value.Type != JTokenType.Object)
            {
                return (false, "Vector2 value must be an object with x, y fields");
            }

            var obj = (JObject)value;
            if (obj["x"] == null || obj["y"] == null)
            {
                return (false, "Vector2 value must have x and y fields");
            }

            try
            {
                property.vector2Value = new Vector2(
                    obj["x"].Value<float>(),
                    obj["y"].Value<float>()
                );
                return (true, null);
            }
            catch (Exception)
            {
                return (false, "Cannot convert Vector2 fields to float");
            }
        }

        private static (bool success, string error) SetVector3Value(SerializedProperty property, JToken value)
        {
            if (value.Type != JTokenType.Object)
            {
                return (false, "Vector3 value must be an object with x, y, z fields");
            }

            var obj = (JObject)value;
            if (obj["x"] == null || obj["y"] == null || obj["z"] == null)
            {
                return (false, "Vector3 value must have x, y, and z fields");
            }

            try
            {
                property.vector3Value = new Vector3(
                    obj["x"].Value<float>(),
                    obj["y"].Value<float>(),
                    obj["z"].Value<float>()
                );
                return (true, null);
            }
            catch (Exception)
            {
                return (false, "Cannot convert Vector3 fields to float");
            }
        }

        private static (bool success, string error) SetVector4Value(SerializedProperty property, JToken value)
        {
            if (value.Type != JTokenType.Object)
            {
                return (false, "Vector4 value must be an object with x, y, z, w fields");
            }

            var obj = (JObject)value;
            if (obj["x"] == null || obj["y"] == null || obj["z"] == null || obj["w"] == null)
            {
                return (false, "Vector4 value must have x, y, z, and w fields");
            }

            try
            {
                property.vector4Value = new Vector4(
                    obj["x"].Value<float>(),
                    obj["y"].Value<float>(),
                    obj["z"].Value<float>(),
                    obj["w"].Value<float>()
                );
                return (true, null);
            }
            catch (Exception)
            {
                return (false, "Cannot convert Vector4 fields to float");
            }
        }

        private static (bool success, string error) SetColorValue(SerializedProperty property, JToken value)
        {
            if (value.Type != JTokenType.Object)
            {
                return (false, "Color value must be an object with r, g, b, a fields");
            }

            var obj = (JObject)value;
            if (obj["r"] == null || obj["g"] == null || obj["b"] == null || obj["a"] == null)
            {
                return (false, "Color value must have r, g, b, and a fields");
            }

            try
            {
                property.colorValue = new Color(
                    obj["r"].Value<float>(),
                    obj["g"].Value<float>(),
                    obj["b"].Value<float>(),
                    obj["a"].Value<float>()
                );
                return (true, null);
            }
            catch (Exception)
            {
                return (false, "Cannot convert Color fields to float");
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

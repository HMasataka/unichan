using UnityEngine;

namespace Unichan.Editor.Tests
{
    /// <summary>
    /// Test enum used by TestComponent.
    /// </summary>
    internal enum TestEnum
    {
        Alpha = 0,
        Beta = 1,
        Gamma = 2
    }

    /// <summary>
    /// MonoBehaviour with serialized fields of various types for testing SetSerializedFieldTool.
    /// </summary>
    internal sealed class TestComponent : MonoBehaviour
    {
        public int intField = 0;
        public float floatField = 0f;
        public string stringField = "";
        public bool boolField = false;
        public TestEnum enumField = TestEnum.Alpha;
        public Vector2 vector2Field = Vector2.zero;
        public Vector3 vector3Field = Vector3.zero;
        public Vector4 vector4Field = Vector4.zero;
        public Color colorField = Color.white;
    }
}

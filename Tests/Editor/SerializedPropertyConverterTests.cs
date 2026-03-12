using Newtonsoft.Json.Linq;
using NUnit.Framework;
using Unichan.Editor.Tools;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Unichan.Editor.Tests
{
    [TestFixture]
    internal sealed class SerializedPropertyConverterTests
    {
        [SetUp]
        public void SetUp()
        {
            // Clean scene
            var scene = SceneManager.GetActiveScene();
            foreach (var go in scene.GetRootGameObjects())
            {
                Object.DestroyImmediate(go);
            }
        }

        [TearDown]
        public void TearDown()
        {
            var scene = SceneManager.GetActiveScene();
            foreach (var go in scene.GetRootGameObjects())
            {
                Object.DestroyImmediate(go);
            }
        }

        // -----------------------------------------------------------------------
        // ToJToken: null property
        // -----------------------------------------------------------------------

        [Test]
        public void ToJToken_NullProperty_ReturnsNull()
        {
            var result = SerializedPropertyConverter.ToJToken(null);

            Assert.AreEqual(JTokenType.Null, result.Type);
        }

        // -----------------------------------------------------------------------
        // GetFieldDescriptors: null component
        // -----------------------------------------------------------------------

        [Test]
        public void GetFieldDescriptors_NullComponent_ReturnsEmptyArray()
        {
            var result = SerializedPropertyConverter.GetFieldDescriptors(null);

            Assert.AreEqual(0, result.Count);
        }

        // -----------------------------------------------------------------------
        // GetFieldDescriptors: Transform component
        // -----------------------------------------------------------------------

        [Test]
        public void GetFieldDescriptors_TransformComponent_ReturnsFields()
        {
            var go = new GameObject("TestObj");
            var transform = go.GetComponent<Transform>();

            var fields = SerializedPropertyConverter.GetFieldDescriptors(transform);

            Assert.Greater(fields.Count, 0, "Transform should have serialized fields");
        }

        [Test]
        public void GetFieldDescriptors_TransformComponent_FieldsHaveNameTypeValue()
        {
            var go = new GameObject("TestObj");
            var transform = go.GetComponent<Transform>();

            var fields = SerializedPropertyConverter.GetFieldDescriptors(transform);

            foreach (var field in fields)
            {
                Assert.IsNotNull(field["name"], "Each field should have a name");
                Assert.IsNotNull(field["type"], "Each field should have a type");
                Assert.IsNotNull(field["value"], "Each field should have a value");
            }
        }

        // -----------------------------------------------------------------------
        // ToJToken via SerializedObject: integer
        // -----------------------------------------------------------------------

        [Test]
        public void ToJToken_IntegerProperty_ReturnsIntegerValue()
        {
            var go = new GameObject("TestObj");
            go.layer = 5;
            var so = new SerializedObject(go);
            var layerProp = so.FindProperty("m_Layer");

            var result = SerializedPropertyConverter.ToJToken(layerProp);

            Assert.AreEqual(JTokenType.Integer, result.Type);
            Assert.AreEqual(5, result.Value<int>());
        }

        // -----------------------------------------------------------------------
        // ToJToken via SerializedObject: string
        // -----------------------------------------------------------------------

        [Test]
        public void ToJToken_StringProperty_ReturnsStringValue()
        {
            var go = new GameObject("TestObj");
            go.name = "MyName";
            var so = new SerializedObject(go);
            var nameProp = so.FindProperty("m_Name");

            var result = SerializedPropertyConverter.ToJToken(nameProp);

            Assert.AreEqual(JTokenType.String, result.Type);
            Assert.AreEqual("MyName", result.Value<string>());
        }

        // -----------------------------------------------------------------------
        // ToJToken via SerializedObject: boolean
        // -----------------------------------------------------------------------

        [Test]
        public void ToJToken_BoolProperty_ReturnsBooleanValue()
        {
            var go = new GameObject("TestObj");
            go.SetActive(false);
            var so = new SerializedObject(go);
            var activeProp = so.FindProperty("m_IsActive");

            var result = SerializedPropertyConverter.ToJToken(activeProp);

            Assert.AreEqual(JTokenType.Boolean, result.Type);
            Assert.IsFalse(result.Value<bool>());
        }

        // -----------------------------------------------------------------------
        // ToJToken: Vector3 via Transform
        // -----------------------------------------------------------------------

        [Test]
        public void ToJToken_Vector3Property_ReturnsXYZ()
        {
            var go = new GameObject("TestObj");
            go.transform.localPosition = new Vector3(1.5f, 2.5f, 3.5f);
            var so = new SerializedObject(go.transform);
            var posProp = so.FindProperty("m_LocalPosition");

            var result = SerializedPropertyConverter.ToJToken(posProp);

            Assert.AreEqual(JTokenType.Object, result.Type);
            Assert.AreEqual(1.5f, result["x"].Value<float>(), 0.001f);
            Assert.AreEqual(2.5f, result["y"].Value<float>(), 0.001f);
            Assert.AreEqual(3.5f, result["z"].Value<float>(), 0.001f);
        }

        // -----------------------------------------------------------------------
        // ToJToken: Quaternion via Transform
        // -----------------------------------------------------------------------

        [Test]
        public void ToJToken_QuaternionProperty_ReturnsXYZW()
        {
            var go = new GameObject("TestObj");
            var so = new SerializedObject(go.transform);
            var rotProp = so.FindProperty("m_LocalRotation");

            var result = SerializedPropertyConverter.ToJToken(rotProp);

            Assert.AreEqual(JTokenType.Object, result.Type);
            Assert.IsNotNull(result["x"]);
            Assert.IsNotNull(result["y"]);
            Assert.IsNotNull(result["z"]);
            Assert.IsNotNull(result["w"]);
        }

        // -----------------------------------------------------------------------
        // ToJToken: Color via Camera
        // -----------------------------------------------------------------------

        [Test]
        public void ToJToken_ColorProperty_ReturnsRGBA()
        {
            var go = new GameObject("TestObj");
            var camera = go.AddComponent<Camera>();
            camera.backgroundColor = new Color(0.1f, 0.2f, 0.3f, 1.0f);
            var so = new SerializedObject(camera);
            var colorProp = so.FindProperty("m_BackGroundColor");

            if (colorProp == null)
            {
                // Property name may vary by Unity version; skip if not found
                Assert.Pass("m_BackGroundColor property not found, skipping");
                return;
            }

            var result = SerializedPropertyConverter.ToJToken(colorProp);

            Assert.AreEqual(JTokenType.Object, result.Type);
            Assert.IsNotNull(result["r"]);
            Assert.IsNotNull(result["g"]);
            Assert.IsNotNull(result["b"]);
            Assert.IsNotNull(result["a"]);
        }

        // -----------------------------------------------------------------------
        // ToJToken: ObjectReference (null ref)
        // -----------------------------------------------------------------------

        [Test]
        public void ToJToken_ObjectReferenceNull_ReturnsNull()
        {
            var go = new GameObject("TestObj");
            var meshFilter = go.AddComponent<MeshFilter>();
            // meshFilter.sharedMesh is null by default
            var so = new SerializedObject(meshFilter);
            var meshProp = so.FindProperty("m_Mesh");

            var result = SerializedPropertyConverter.ToJToken(meshProp);

            Assert.AreEqual(JTokenType.Null, result.Type);
        }

        // -----------------------------------------------------------------------
        // Depth truncation
        // -----------------------------------------------------------------------

        [Test]
        public void ToJToken_ExceedsDepthLimit_ReturnsTruncatedString()
        {
            var go = new GameObject("TestObj");
            var so = new SerializedObject(go.transform);
            var posProp = so.FindProperty("m_LocalPosition");

            // currentDepth=4 exceeds the default maxDepth of 3
            var result = SerializedPropertyConverter.ToJToken(posProp, currentDepth: 4);

            Assert.AreEqual(JTokenType.String, result.Type);
            Assert.AreEqual("<truncated>", result.Value<string>());
        }

        // -----------------------------------------------------------------------
        // GetFieldDescriptors: BoxCollider has multiple fields
        // -----------------------------------------------------------------------

        [Test]
        public void GetFieldDescriptors_BoxCollider_ReturnsMultipleFields()
        {
            var go = new GameObject("TestObj");
            var collider = go.AddComponent<BoxCollider>();
            collider.size = new Vector3(2, 3, 4);

            var fields = SerializedPropertyConverter.GetFieldDescriptors(collider);

            Assert.Greater(fields.Count, 0, "BoxCollider should have serialized fields");

            // Check that the size field is present with correct values
            bool foundSize = false;
            foreach (var field in fields)
            {
                if ((string)field["name"] == "m_Size")
                {
                    foundSize = true;
                    var value = field["value"];
                    Assert.AreEqual(2f, value["x"].Value<float>(), 0.001f);
                    Assert.AreEqual(3f, value["y"].Value<float>(), 0.001f);
                    Assert.AreEqual(4f, value["z"].Value<float>(), 0.001f);
                    break;
                }
            }
            Assert.IsTrue(foundSize, "BoxCollider should have an m_Size field");
        }

        // -----------------------------------------------------------------------
        // GetFieldDescriptors: m_Script is filtered out
        // -----------------------------------------------------------------------

        [Test]
        public void GetFieldDescriptors_DoesNotIncludeScriptField()
        {
            var go = new GameObject("TestObj");
            var collider = go.AddComponent<BoxCollider>();

            var fields = SerializedPropertyConverter.GetFieldDescriptors(collider);

            foreach (var field in fields)
            {
                Assert.AreNotEqual("m_Script", (string)field["name"],
                    "m_Script field should be filtered out");
            }
        }
    }
}

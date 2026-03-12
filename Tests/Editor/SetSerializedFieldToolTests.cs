using System.Threading;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using Unichan.Editor.Tools;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Unichan.Editor.Tests
{
    [TestFixture]
    internal sealed class SetSerializedFieldToolTests
    {
        private SetSerializedFieldTool _tool;

        [SetUp]
        public void SetUp()
        {
            _tool = new SetSerializedFieldTool();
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
        // Tool metadata
        // -----------------------------------------------------------------------

        [Test]
        public void Name_ReturnsSetSerializedField()
        {
            Assert.AreEqual("set_serialized_field", _tool.Name);
        }

        [Test]
        public void Description_IsNotNullOrEmpty()
        {
            Assert.IsFalse(string.IsNullOrEmpty(_tool.Description));
        }

        [Test]
        public void InputSchema_HasRequiredParameters()
        {
            var schema = _tool.InputSchema;
            var required = schema["required"].ToString();
            Assert.IsTrue(required.Contains("componentInstanceId"));
            Assert.IsTrue(required.Contains("fieldName"));
            Assert.IsTrue(required.Contains("value"));
        }

        // -----------------------------------------------------------------------
        // Helper
        // -----------------------------------------------------------------------

        private TestComponent CreateTestComponent()
        {
            var go = new GameObject("TestObj");
            return go.AddComponent<TestComponent>();
        }

        private static JObject ParseResultData(Protocol.ToolResult result)
        {
            var text = (string)result.Content[0]["text"];
            return JObject.Parse(text);
        }

        // -----------------------------------------------------------------------
        // int field
        // -----------------------------------------------------------------------

        [Test]
        public void Execute_IntField_SetsValue()
        {
            var comp = CreateTestComponent();
            comp.intField = 0;

            var args = new JObject
            {
                ["componentInstanceId"] = comp.GetInstanceID(),
                ["fieldName"] = "intField",
                ["value"] = 42
            };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            Assert.IsFalse(result.IsError);
            Assert.AreEqual(42, comp.intField);
            var data = ParseResultData(result);
            Assert.AreEqual("intField", (string)data["fieldName"]);
            Assert.AreEqual(42, (int)data["newValue"]);
        }

        // -----------------------------------------------------------------------
        // float field
        // -----------------------------------------------------------------------

        [Test]
        public void Execute_FloatField_SetsValue()
        {
            var comp = CreateTestComponent();

            var args = new JObject
            {
                ["componentInstanceId"] = comp.GetInstanceID(),
                ["fieldName"] = "floatField",
                ["value"] = 3.14f
            };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            Assert.IsFalse(result.IsError);
            Assert.AreEqual(3.14f, comp.floatField, 0.001f);
        }

        [Test]
        public void Execute_FloatField_NaN_ReturnsError()
        {
            var comp = CreateTestComponent();

            var args = new JObject
            {
                ["componentInstanceId"] = comp.GetInstanceID(),
                ["fieldName"] = "floatField",
                ["value"] = float.NaN
            };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            Assert.IsTrue(result.IsError);
            StringAssert.Contains("NaN", (string)result.Content[0]["text"]);
        }

        // -----------------------------------------------------------------------
        // string field
        // -----------------------------------------------------------------------

        [Test]
        public void Execute_StringField_SetsValue()
        {
            var comp = CreateTestComponent();

            var args = new JObject
            {
                ["componentInstanceId"] = comp.GetInstanceID(),
                ["fieldName"] = "stringField",
                ["value"] = "hello world"
            };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            Assert.IsFalse(result.IsError);
            Assert.AreEqual("hello world", comp.stringField);
        }

        // -----------------------------------------------------------------------
        // bool field
        // -----------------------------------------------------------------------

        [Test]
        public void Execute_BoolField_SetsValue()
        {
            var comp = CreateTestComponent();
            comp.boolField = false;

            var args = new JObject
            {
                ["componentInstanceId"] = comp.GetInstanceID(),
                ["fieldName"] = "boolField",
                ["value"] = true
            };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            Assert.IsFalse(result.IsError);
            Assert.IsTrue(comp.boolField);
        }

        // -----------------------------------------------------------------------
        // enum field
        // -----------------------------------------------------------------------

        [Test]
        public void Execute_EnumField_ByName_SetsValue()
        {
            var comp = CreateTestComponent();
            comp.enumField = TestEnum.Alpha;

            var args = new JObject
            {
                ["componentInstanceId"] = comp.GetInstanceID(),
                ["fieldName"] = "enumField",
                ["value"] = "Beta"
            };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            Assert.IsFalse(result.IsError);
            Assert.AreEqual(TestEnum.Beta, comp.enumField);
        }

        [Test]
        public void Execute_EnumField_ByIndex_SetsValue()
        {
            var comp = CreateTestComponent();
            comp.enumField = TestEnum.Alpha;

            var args = new JObject
            {
                ["componentInstanceId"] = comp.GetInstanceID(),
                ["fieldName"] = "enumField",
                ["value"] = 2
            };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            Assert.IsFalse(result.IsError);
            Assert.AreEqual(TestEnum.Gamma, comp.enumField);
        }

        // -----------------------------------------------------------------------
        // Vector3 field
        // -----------------------------------------------------------------------

        [Test]
        public void Execute_Vector3Field_SetsValue()
        {
            var comp = CreateTestComponent();

            var args = new JObject
            {
                ["componentInstanceId"] = comp.GetInstanceID(),
                ["fieldName"] = "vector3Field",
                ["value"] = new JObject { ["x"] = 1.0f, ["y"] = 2.0f, ["z"] = 3.0f }
            };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            Assert.IsFalse(result.IsError);
            Assert.AreEqual(1.0f, comp.vector3Field.x, 0.001f);
            Assert.AreEqual(2.0f, comp.vector3Field.y, 0.001f);
            Assert.AreEqual(3.0f, comp.vector3Field.z, 0.001f);
        }

        // -----------------------------------------------------------------------
        // Color field
        // -----------------------------------------------------------------------

        [Test]
        public void Execute_ColorField_SetsValue()
        {
            var comp = CreateTestComponent();

            var args = new JObject
            {
                ["componentInstanceId"] = comp.GetInstanceID(),
                ["fieldName"] = "colorField",
                ["value"] = new JObject { ["r"] = 0.1f, ["g"] = 0.2f, ["b"] = 0.3f, ["a"] = 1.0f }
            };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            Assert.IsFalse(result.IsError);
            Assert.AreEqual(0.1f, comp.colorField.r, 0.001f);
            Assert.AreEqual(0.2f, comp.colorField.g, 0.001f);
            Assert.AreEqual(0.3f, comp.colorField.b, 0.001f);
            Assert.AreEqual(1.0f, comp.colorField.a, 0.001f);
        }

        // -----------------------------------------------------------------------
        // Non-existent field: suggest available fields
        // -----------------------------------------------------------------------

        [Test]
        public void Execute_NonExistentField_ReturnsErrorWithSuggestions()
        {
            var comp = CreateTestComponent();

            var args = new JObject
            {
                ["componentInstanceId"] = comp.GetInstanceID(),
                ["fieldName"] = "nonExistentField",
                ["value"] = 42
            };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            Assert.IsTrue(result.IsError);
            var text = (string)result.Content[0]["text"];
            StringAssert.Contains("nonExistentField", text);
            StringAssert.Contains("Available fields", text);
            // Should contain known fields
            StringAssert.Contains("intField", text);
        }

        // -----------------------------------------------------------------------
        // Unsupported type (e.g. Vector4 on built-in component with Quaternion)
        // -----------------------------------------------------------------------

        [Test]
        public void Execute_UnsupportedType_ReturnsError()
        {
            var go = new GameObject("TestObj");
            var transform = go.transform;

            // m_LocalRotation is a Quaternion which is unsupported by SetValue
            var args = new JObject
            {
                ["componentInstanceId"] = transform.GetInstanceID(),
                ["fieldName"] = "m_LocalRotation",
                ["value"] = new JObject { ["x"] = 0, ["y"] = 0, ["z"] = 0, ["w"] = 1 }
            };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            Assert.IsTrue(result.IsError);
            StringAssert.Contains("Unsupported property type", (string)result.Content[0]["text"]);
        }

        // -----------------------------------------------------------------------
        // Invalid componentInstanceId
        // -----------------------------------------------------------------------

        [Test]
        public void Execute_InvalidComponentInstanceId_ReturnsError()
        {
            var args = new JObject
            {
                ["componentInstanceId"] = -99999,
                ["fieldName"] = "intField",
                ["value"] = 1
            };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            Assert.IsTrue(result.IsError);
        }

        [Test]
        public void Execute_MissingComponentInstanceId_ReturnsError()
        {
            var args = new JObject
            {
                ["fieldName"] = "intField",
                ["value"] = 1
            };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            Assert.IsTrue(result.IsError);
        }

        [Test]
        public void Execute_NullArguments_ReturnsError()
        {
            var result = _tool.ExecuteAsync(null, CancellationToken.None).Result;

            Assert.IsTrue(result.IsError);
        }

        // -----------------------------------------------------------------------
        // Undo: Undo.PerformUndo restores the original value
        // -----------------------------------------------------------------------

        [Test]
        public void Execute_AfterUndo_RestoredToOriginalValue()
        {
            var comp = CreateTestComponent();
            comp.intField = 10;

            // Collapse any previous undo groups
            Undo.CollapseUndoOperations(Undo.GetCurrentGroup());
            Undo.IncrementCurrentGroup();

            var args = new JObject
            {
                ["componentInstanceId"] = comp.GetInstanceID(),
                ["fieldName"] = "intField",
                ["value"] = 99
            };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            Assert.IsFalse(result.IsError);
            Assert.AreEqual(99, comp.intField);

            Undo.PerformUndo();

            Assert.AreEqual(10, comp.intField);
        }

        // -----------------------------------------------------------------------
        // Response format
        // -----------------------------------------------------------------------

        [Test]
        public void Execute_Success_ResponseContainsComponentInstanceIdAndFieldNameAndNewValue()
        {
            var comp = CreateTestComponent();
            var id = comp.GetInstanceID();

            var args = new JObject
            {
                ["componentInstanceId"] = id,
                ["fieldName"] = "intField",
                ["value"] = 7
            };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            Assert.IsFalse(result.IsError);
            var data = ParseResultData(result);
            Assert.AreEqual(id, (int)data["componentInstanceId"]);
            Assert.AreEqual("intField", (string)data["fieldName"]);
            Assert.AreEqual(7, (int)data["newValue"]);
        }
    }
}

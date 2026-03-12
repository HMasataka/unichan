using System.Threading;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using Unichan.Editor.Tools;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Unichan.Editor.Tests
{
    [TestFixture]
    internal sealed class GetSerializedFieldToolTests
    {
        private GetSerializedFieldTool _tool;

        [SetUp]
        public void SetUp()
        {
            _tool = new GetSerializedFieldTool();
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
        public void Name_ReturnsGetSerializedField()
        {
            Assert.AreEqual("get_serialized_field", _tool.Name);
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
            Assert.IsNotNull(schema["required"]);
            var required = (JArray)schema["required"];
            var requiredStr = required.ToString();
            Assert.IsTrue(requiredStr.Contains("componentInstanceId"));
            Assert.IsTrue(requiredStr.Contains("fieldName"));
        }

        // -----------------------------------------------------------------------
        // int field
        // -----------------------------------------------------------------------

        [Test]
        public void Execute_IntField_ReturnsIntegerValue()
        {
            // m_Layer is an integer field on GameObject (accessed via Transform)
            var go = new GameObject("TestObj");
            go.layer = 3;
            var transform = go.GetComponent<Transform>();
            // Use Rigidbody for a clear integer field
            var rb = go.AddComponent<Rigidbody>();
            // Use m_Layer on a component via its serialized object — use GameObject's m_Layer
            // Transform doesn't expose m_Layer; we target Rigidbody which has integer fields.
            // m_SolverIterations is an integer on Rigidbody.
            rb.solverIterations = 7;

            var args = new JObject
            {
                ["componentInstanceId"] = rb.GetInstanceID(),
                ["fieldName"] = "m_SolverIterations"
            };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            Assert.IsFalse(result.IsError);
            var data = ParseResultData(result);
            Assert.AreEqual(rb.GetInstanceID(), (int)data["componentInstanceId"]);
            Assert.AreEqual("m_SolverIterations", (string)data["fieldName"]);
            Assert.AreEqual("Integer", (string)data["type"]);
            Assert.AreEqual(7, (int)data["value"]);
        }

        // -----------------------------------------------------------------------
        // float field
        // -----------------------------------------------------------------------

        [Test]
        public void Execute_FloatField_ReturnsFloatValue()
        {
            var go = new GameObject("TestObj");
            var rb = go.AddComponent<Rigidbody>();
            rb.mass = 2.5f;

            var args = new JObject
            {
                ["componentInstanceId"] = rb.GetInstanceID(),
                ["fieldName"] = "m_Mass"
            };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            Assert.IsFalse(result.IsError);
            var data = ParseResultData(result);
            Assert.AreEqual(rb.GetInstanceID(), (int)data["componentInstanceId"]);
            Assert.AreEqual("m_Mass", (string)data["fieldName"]);
            Assert.AreEqual("Float", (string)data["type"]);
            Assert.AreEqual(2.5f, (float)data["value"], 0.001f);
        }

        // -----------------------------------------------------------------------
        // Vector3 field
        // -----------------------------------------------------------------------

        [Test]
        public void Execute_Vector3Field_ReturnsVector3Value()
        {
            var go = new GameObject("TestObj");
            go.transform.localPosition = new Vector3(1f, 2f, 3f);
            var transform = go.GetComponent<Transform>();

            var args = new JObject
            {
                ["componentInstanceId"] = transform.GetInstanceID(),
                ["fieldName"] = "m_LocalPosition"
            };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            Assert.IsFalse(result.IsError);
            var data = ParseResultData(result);
            Assert.AreEqual("m_LocalPosition", (string)data["fieldName"]);
            Assert.AreEqual("Vector3", (string)data["type"]);
            var value = (JObject)data["value"];
            Assert.AreEqual(1f, (float)value["x"], 0.001f);
            Assert.AreEqual(2f, (float)value["y"], 0.001f);
            Assert.AreEqual(3f, (float)value["z"], 0.001f);
        }

        // -----------------------------------------------------------------------
        // Unknown field name — error with suggestion
        // -----------------------------------------------------------------------

        [Test]
        public void Execute_UnknownFieldName_ReturnsError()
        {
            var go = new GameObject("TestObj");
            var rb = go.AddComponent<Rigidbody>();

            var args = new JObject
            {
                ["componentInstanceId"] = rb.GetInstanceID(),
                ["fieldName"] = "nonExistentField_xyz"
            };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            Assert.IsTrue(result.IsError);
        }

        [Test]
        public void Execute_UnknownFieldName_ErrorContainsAvailableFields()
        {
            var go = new GameObject("TestObj");
            var rb = go.AddComponent<Rigidbody>();

            var args = new JObject
            {
                ["componentInstanceId"] = rb.GetInstanceID(),
                ["fieldName"] = "nonExistentField_xyz"
            };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            Assert.IsTrue(result.IsError);
            var errorText = (string)result.Content[0]["text"];
            // Error message should contain "Available fields:" with actual field names
            Assert.IsTrue(errorText.Contains("Available fields:"), "Error message should contain available field suggestions");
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
                ["fieldName"] = "m_Mass"
            };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            Assert.IsTrue(result.IsError);
        }

        [Test]
        public void Execute_MissingComponentInstanceId_ReturnsError()
        {
            var args = new JObject
            {
                ["fieldName"] = "m_Mass"
            };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            Assert.IsTrue(result.IsError);
        }

        [Test]
        public void Execute_MissingFieldName_ReturnsError()
        {
            var go = new GameObject("TestObj");
            var rb = go.AddComponent<Rigidbody>();

            var args = new JObject
            {
                ["componentInstanceId"] = rb.GetInstanceID()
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

        [Test]
        public void Execute_GameObjectInstanceId_NotComponent_ReturnsError()
        {
            // A plain GameObject instanceId is not a Component
            var go = new GameObject("TestObj");

            var args = new JObject
            {
                ["componentInstanceId"] = go.GetInstanceID(),
                ["fieldName"] = "m_Name"
            };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            Assert.IsTrue(result.IsError);
        }

        // -----------------------------------------------------------------------
        // Result structure
        // -----------------------------------------------------------------------

        [Test]
        public void Execute_ValidRequest_ResultContainsAllRequiredFields()
        {
            var go = new GameObject("TestObj");
            var rb = go.AddComponent<Rigidbody>();

            var args = new JObject
            {
                ["componentInstanceId"] = rb.GetInstanceID(),
                ["fieldName"] = "m_Mass"
            };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            Assert.IsFalse(result.IsError);
            var data = ParseResultData(result);
            Assert.IsNotNull(data["componentInstanceId"], "Result must contain componentInstanceId");
            Assert.IsNotNull(data["fieldName"], "Result must contain fieldName");
            Assert.IsNotNull(data["type"], "Result must contain type");
            Assert.IsNotNull(data["value"], "Result must contain value");
        }

        // -----------------------------------------------------------------------
        // Helpers
        // -----------------------------------------------------------------------

        private static JObject ParseResultData(Protocol.ToolResult result)
        {
            var text = (string)result.Content[0]["text"];
            return JObject.Parse(text);
        }
    }
}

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
    internal sealed class AddComponentToolTests
    {
        private AddComponentTool _tool;

        [SetUp]
        public void SetUp()
        {
            _tool = new AddComponentTool();
            // Clean scene
            var scene = SceneManager.GetActiveScene();
            foreach (var go in scene.GetRootGameObjects())
            {
                Object.DestroyImmediate(go);
            }
            Undo.ClearAll();
        }

        [TearDown]
        public void TearDown()
        {
            var scene = SceneManager.GetActiveScene();
            foreach (var go in scene.GetRootGameObjects())
            {
                Object.DestroyImmediate(go);
            }
            Undo.ClearAll();
        }

        // -----------------------------------------------------------------------
        // Tool metadata
        // -----------------------------------------------------------------------

        [Test]
        public void Name_ReturnsAddComponent()
        {
            Assert.AreEqual("add_component", _tool.Name);
        }

        [Test]
        public void Description_IsNotNullOrEmpty()
        {
            Assert.IsFalse(string.IsNullOrEmpty(_tool.Description));
        }

        [Test]
        public void InputSchema_HasRequiredFields()
        {
            var schema = _tool.InputSchema;
            Assert.IsNotNull(schema["required"]);
            var required = (JArray)schema["required"];
            Assert.IsTrue(required.ToString().Contains("instanceId"));
            Assert.IsTrue(required.ToString().Contains("componentType"));
        }

        // -----------------------------------------------------------------------
        // Normal addition
        // -----------------------------------------------------------------------

        [Test]
        public void Execute_AddRigidbody_ReturnsComponentInstanceId()
        {
            var go = new GameObject("TestGO");
            var args = new JObject
            {
                ["instanceId"] = go.GetInstanceID(),
                ["componentType"] = "Rigidbody"
            };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            Assert.IsFalse(result.IsError);
            var data = ParseResultData(result);
            Assert.IsNotNull(data["componentInstanceId"]);
            Assert.AreNotEqual(0, (int)data["componentInstanceId"]);
        }

        [Test]
        public void Execute_AddRigidbody_ComponentAddedToGameObject()
        {
            var go = new GameObject("TestGO");
            var args = new JObject
            {
                ["instanceId"] = go.GetInstanceID(),
                ["componentType"] = "Rigidbody"
            };

            _tool.ExecuteAsync(args, CancellationToken.None).Wait();

            Assert.IsNotNull(go.GetComponent<Rigidbody>());
        }

        [Test]
        public void Execute_AddRigidbody_ReturnsCorrectComponentType()
        {
            var go = new GameObject("TestGO");
            var args = new JObject
            {
                ["instanceId"] = go.GetInstanceID(),
                ["componentType"] = "Rigidbody"
            };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            var data = ParseResultData(result);
            Assert.AreEqual("Rigidbody", (string)data["componentType"]);
        }

        [Test]
        public void Execute_AddRigidbody_ReturnsGameObjectInstanceId()
        {
            var go = new GameObject("TestGO");
            var args = new JObject
            {
                ["instanceId"] = go.GetInstanceID(),
                ["componentType"] = "Rigidbody"
            };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            var data = ParseResultData(result);
            Assert.AreEqual(go.GetInstanceID(), (int)data["gameObjectInstanceId"]);
        }

        [Test]
        public void Execute_AddRigidbody_AlreadyExistedIsFalse()
        {
            var go = new GameObject("TestGO");
            var args = new JObject
            {
                ["instanceId"] = go.GetInstanceID(),
                ["componentType"] = "Rigidbody"
            };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            var data = ParseResultData(result);
            Assert.IsFalse((bool)data["alreadyExisted"]);
        }

        [Test]
        public void Execute_AddBoxCollider_ComponentAddedToGameObject()
        {
            var go = new GameObject("TestGO");
            var args = new JObject
            {
                ["instanceId"] = go.GetInstanceID(),
                ["componentType"] = "BoxCollider"
            };

            _tool.ExecuteAsync(args, CancellationToken.None).Wait();

            Assert.IsNotNull(go.GetComponent<BoxCollider>());
        }

        // -----------------------------------------------------------------------
        // Unknown type with suggestion
        // -----------------------------------------------------------------------

        [Test]
        public void Execute_UnknownTypeName_ReturnsError()
        {
            var go = new GameObject("TestGO");
            var args = new JObject
            {
                ["instanceId"] = go.GetInstanceID(),
                ["componentType"] = "XyzAbcDefGhiJklMno"
            };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            Assert.IsTrue(result.IsError);
        }

        [Test]
        public void Execute_TypoTypeName_ReturnsErrorWithSuggestion()
        {
            var go = new GameObject("TestGO");
            var args = new JObject
            {
                ["instanceId"] = go.GetInstanceID(),
                ["componentType"] = "Rigibody"
            };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            Assert.IsTrue(result.IsError);
            var text = (string)result.Content[0]["text"];
            StringAssert.Contains("Rigidbody", text);
        }

        // -----------------------------------------------------------------------
        // DisallowMultipleComponent -- returns existing without error
        // -----------------------------------------------------------------------

        [Test]
        public void Execute_DisallowMultiple_ExistingComponent_ReturnsExistingInstanceId()
        {
            var go = new GameObject("TestGO");
            // Rigidbody has DisallowMultipleComponent
            var existing = go.AddComponent<Rigidbody>();
            var args = new JObject
            {
                ["instanceId"] = go.GetInstanceID(),
                ["componentType"] = "Rigidbody"
            };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            Assert.IsFalse(result.IsError);
            var data = ParseResultData(result);
            Assert.AreEqual(existing.GetInstanceID(), (int)data["componentInstanceId"]);
        }

        [Test]
        public void Execute_DisallowMultiple_ExistingComponent_AlreadyExistedIsTrue()
        {
            var go = new GameObject("TestGO");
            go.AddComponent<Rigidbody>();
            var args = new JObject
            {
                ["instanceId"] = go.GetInstanceID(),
                ["componentType"] = "Rigidbody"
            };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            var data = ParseResultData(result);
            Assert.IsTrue((bool)data["alreadyExisted"]);
        }

        [Test]
        public void Execute_DisallowMultiple_ExistingComponent_OnlyOneComponentExists()
        {
            var go = new GameObject("TestGO");
            go.AddComponent<Rigidbody>();
            var args = new JObject
            {
                ["instanceId"] = go.GetInstanceID(),
                ["componentType"] = "Rigidbody"
            };

            _tool.ExecuteAsync(args, CancellationToken.None).Wait();

            // Should still only have one Rigidbody
            Assert.AreEqual(1, go.GetComponents<Rigidbody>().Length);
        }

        // -----------------------------------------------------------------------
        // Invalid instanceId
        // -----------------------------------------------------------------------

        [Test]
        public void Execute_InvalidInstanceId_ReturnsError()
        {
            var args = new JObject
            {
                ["instanceId"] = -99999,
                ["componentType"] = "Rigidbody"
            };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            Assert.IsTrue(result.IsError);
        }

        [Test]
        public void Execute_MissingInstanceId_ReturnsError()
        {
            var args = new JObject
            {
                ["componentType"] = "Rigidbody"
            };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            Assert.IsTrue(result.IsError);
        }

        [Test]
        public void Execute_MissingComponentType_ReturnsError()
        {
            var go = new GameObject("TestGO");
            var args = new JObject
            {
                ["instanceId"] = go.GetInstanceID()
            };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            Assert.IsTrue(result.IsError);
        }

        // -----------------------------------------------------------------------
        // Undo
        // -----------------------------------------------------------------------

        [Test]
        public void Execute_AddRigidbody_UndoRemovesComponent()
        {
            var go = new GameObject("TestGO");
            var args = new JObject
            {
                ["instanceId"] = go.GetInstanceID(),
                ["componentType"] = "Rigidbody"
            };

            _tool.ExecuteAsync(args, CancellationToken.None).Wait();
            Assert.IsNotNull(go.GetComponent<Rigidbody>(), "Rigidbody should exist after add");

            Undo.PerformUndo();

            Assert.IsNull(go.GetComponent<Rigidbody>(), "Rigidbody should be removed after Undo");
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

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
    internal sealed class RemoveComponentToolTests
    {
        private RemoveComponentTool _tool;

        [SetUp]
        public void SetUp()
        {
            _tool = new RemoveComponentTool();

            Undo.ClearAll();

            var scene = SceneManager.GetActiveScene();
            foreach (var go in scene.GetRootGameObjects())
            {
                Object.DestroyImmediate(go);
            }
        }

        [TearDown]
        public void TearDown()
        {
            Undo.ClearAll();

            var scene = SceneManager.GetActiveScene();
            foreach (var go in scene.GetRootGameObjects())
            {
                Object.DestroyImmediate(go);
            }
        }

        // -----------------------------------------------------------------------
        // Successful removal
        // -----------------------------------------------------------------------

        [Test]
        public void ExecuteAsync_ValidComponent_RemovesComponent()
        {
            var go = new GameObject("TestObject");
            go.AddComponent<BoxCollider>();
            Assert.IsNotNull(go.GetComponent<BoxCollider>(), "Precondition: BoxCollider should exist");

            var args = new JObject
            {
                ["instanceId"] = go.GetInstanceID(),
                ["componentType"] = "BoxCollider"
            };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            Assert.IsFalse(result.IsError, "Expected no error");
            Assert.IsNull(go.GetComponent<BoxCollider>(), "BoxCollider should have been removed");
        }

        [Test]
        public void ExecuteAsync_ValidComponent_ReturnsCorrectJson()
        {
            var go = new GameObject("TestObject");
            go.AddComponent<BoxCollider>();
            int instanceId = go.GetInstanceID();

            var args = new JObject
            {
                ["instanceId"] = instanceId,
                ["componentType"] = "BoxCollider"
            };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            Assert.IsFalse(result.IsError);
            var text = result.Content[0]["text"].Value<string>();
            var json = JObject.Parse(text);
            Assert.AreEqual(true, json["removed"].Value<bool>());
            Assert.AreEqual("BoxCollider", json["componentType"].Value<string>());
            Assert.AreEqual(instanceId, json["gameObjectInstanceId"].Value<int>());
        }

        // -----------------------------------------------------------------------
        // Transform removal prevention
        // -----------------------------------------------------------------------

        [Test]
        public void ExecuteAsync_RemoveTransform_ReturnsError()
        {
            var go = new GameObject("TestObject");

            var args = new JObject
            {
                ["instanceId"] = go.GetInstanceID(),
                ["componentType"] = "Transform"
            };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            Assert.IsTrue(result.IsError);
            var text = result.Content[0]["text"].Value<string>();
            StringAssert.Contains("Cannot remove Transform component", text);
        }

        [Test]
        public void ExecuteAsync_RemoveTransform_TransformStillExists()
        {
            var go = new GameObject("TestObject");

            var args = new JObject
            {
                ["instanceId"] = go.GetInstanceID(),
                ["componentType"] = "Transform"
            };

            _tool.ExecuteAsync(args, CancellationToken.None).Wait();

            Assert.IsNotNull(go.GetComponent<Transform>(), "Transform should still exist");
        }

        // -----------------------------------------------------------------------
        // Component not found
        // -----------------------------------------------------------------------

        [Test]
        public void ExecuteAsync_ComponentNotPresent_ReturnsError()
        {
            var go = new GameObject("TestObject");
            // No BoxCollider added

            var args = new JObject
            {
                ["instanceId"] = go.GetInstanceID(),
                ["componentType"] = "BoxCollider"
            };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            Assert.IsTrue(result.IsError);
            var text = result.Content[0]["text"].Value<string>();
            StringAssert.Contains("BoxCollider", text);
            StringAssert.Contains("TestObject", text);
        }

        // -----------------------------------------------------------------------
        // RequireComponent constraint violation
        // -----------------------------------------------------------------------

        [Test]
        public void ExecuteAsync_RequireComponentViolation_ReturnsError()
        {
            // Rigidbody requires Transform (but Transform check fires first).
            // Use a pair where component A requires component B.
            // CharacterController requires nothing, but Joint requires Rigidbody.
            // We use a GameObject with a HingeJoint (which requires Rigidbody):
            // adding HingeJoint to a GO will auto-add Rigidbody, then try to remove Rigidbody.
            var go = new GameObject("JointObject");
            // AddComponent<HingeJoint> will implicitly add Rigidbody as well via RequireComponent
            go.AddComponent<Rigidbody>();
            go.AddComponent<HingeJoint>();

            var args = new JObject
            {
                ["instanceId"] = go.GetInstanceID(),
                ["componentType"] = "Rigidbody"
            };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            Assert.IsTrue(result.IsError);
            var text = result.Content[0]["text"].Value<string>();
            StringAssert.Contains("Rigidbody", text);
            StringAssert.Contains("RequireComponent", text);
        }

        [Test]
        public void ExecuteAsync_RequireComponentViolation_ComponentNotRemoved()
        {
            var go = new GameObject("JointObject");
            go.AddComponent<Rigidbody>();
            go.AddComponent<HingeJoint>();

            var args = new JObject
            {
                ["instanceId"] = go.GetInstanceID(),
                ["componentType"] = "Rigidbody"
            };

            _tool.ExecuteAsync(args, CancellationToken.None).Wait();

            Assert.IsNotNull(go.GetComponent<Rigidbody>(), "Rigidbody should not have been removed");
        }

        // -----------------------------------------------------------------------
        // Invalid instanceId / type errors
        // -----------------------------------------------------------------------

        [Test]
        public void ExecuteAsync_InvalidInstanceId_ReturnsError()
        {
            var args = new JObject
            {
                ["instanceId"] = -99999,
                ["componentType"] = "BoxCollider"
            };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            Assert.IsTrue(result.IsError);
        }

        [Test]
        public void ExecuteAsync_MissingInstanceId_ReturnsError()
        {
            var args = new JObject
            {
                ["componentType"] = "BoxCollider"
            };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            Assert.IsTrue(result.IsError);
        }

        [Test]
        public void ExecuteAsync_MissingComponentType_ReturnsError()
        {
            var go = new GameObject("TestObject");
            var args = new JObject
            {
                ["instanceId"] = go.GetInstanceID()
            };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            Assert.IsTrue(result.IsError);
        }

        [Test]
        public void ExecuteAsync_UnknownComponentType_ReturnsError()
        {
            var go = new GameObject("TestObject");
            var args = new JObject
            {
                ["instanceId"] = go.GetInstanceID(),
                ["componentType"] = "XyzNonExistentComponent"
            };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            Assert.IsTrue(result.IsError);
        }

        // -----------------------------------------------------------------------
        // Undo restoration
        // -----------------------------------------------------------------------

        [Test]
        public void ExecuteAsync_AfterUndo_ComponentRestored()
        {
            var go = new GameObject("TestObject");
            go.AddComponent<BoxCollider>();

            var args = new JObject
            {
                ["instanceId"] = go.GetInstanceID(),
                ["componentType"] = "BoxCollider"
            };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            Assert.IsFalse(result.IsError, "Remove should succeed");
            Assert.IsNull(go.GetComponent<BoxCollider>(), "BoxCollider should be removed before Undo");

            Undo.PerformUndo();

            Assert.IsNotNull(go.GetComponent<BoxCollider>(), "BoxCollider should be restored after Undo");
        }
    }
}

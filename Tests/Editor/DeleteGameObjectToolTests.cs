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
    internal sealed class DeleteGameObjectToolTests
    {
        private DeleteGameObjectTool _tool;

        [SetUp]
        public void SetUp()
        {
            _tool = new DeleteGameObjectTool();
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
        public void Name_ReturnsDeleteGameobject()
        {
            Assert.AreEqual("delete_gameobject", _tool.Name);
        }

        [Test]
        public void Description_IsNotNullOrEmpty()
        {
            Assert.IsFalse(string.IsNullOrEmpty(_tool.Description));
        }

        [Test]
        public void InputSchema_HasRequiredInstanceId()
        {
            var schema = _tool.InputSchema;
            Assert.IsNotNull(schema["required"]);
            Assert.IsTrue(((JArray)schema["required"]).ToString().Contains("instanceId"));
        }

        // -----------------------------------------------------------------------
        // Normal deletion
        // -----------------------------------------------------------------------

        [Test]
        public void Execute_ValidInstanceId_ReturnsDeletedTrue()
        {
            var go = new GameObject("ToDelete");
            var args = new JObject { ["instanceId"] = go.GetInstanceID() };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            Assert.IsFalse(result.IsError);
            var data = ParseResultData(result);
            Assert.AreEqual(true, (bool)data["deleted"]);
        }

        [Test]
        public void Execute_ValidInstanceId_ReturnsInstanceId()
        {
            var go = new GameObject("ToDelete");
            var instanceId = go.GetInstanceID();
            var args = new JObject { ["instanceId"] = instanceId };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            var data = ParseResultData(result);
            Assert.AreEqual(instanceId, (int)data["instanceId"]);
        }

        [Test]
        public void Execute_ValidInstanceId_ReturnsName()
        {
            var go = new GameObject("ToDelete");
            var args = new JObject { ["instanceId"] = go.GetInstanceID() };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            var data = ParseResultData(result);
            Assert.AreEqual("ToDelete", (string)data["name"]);
        }

        [Test]
        public void Execute_ValidInstanceId_GameObjectIsDestroyed()
        {
            var go = new GameObject("ToDelete");
            var instanceId = go.GetInstanceID();
            var args = new JObject { ["instanceId"] = instanceId };

            _tool.ExecuteAsync(args, CancellationToken.None).Wait();

            var obj = EditorUtility.InstanceIDToObject(instanceId);
            Assert.IsNull(obj);
        }

        // -----------------------------------------------------------------------
        // Deletion with children
        // -----------------------------------------------------------------------

        [Test]
        public void Execute_GameObjectWithChildren_ChildrenAreAlsoDeleted()
        {
            var parent = new GameObject("Parent");
            var child = new GameObject("Child");
            child.transform.SetParent(parent.transform);
            var childInstanceId = child.GetInstanceID();
            var args = new JObject { ["instanceId"] = parent.GetInstanceID() };

            _tool.ExecuteAsync(args, CancellationToken.None).Wait();

            var childObj = EditorUtility.InstanceIDToObject(childInstanceId);
            Assert.IsNull(childObj);
        }

        [Test]
        public void Execute_GameObjectWithNestedChildren_AllDescendantsAreDeleted()
        {
            var parent = new GameObject("Parent");
            var child = new GameObject("Child");
            var grandchild = new GameObject("Grandchild");
            child.transform.SetParent(parent.transform);
            grandchild.transform.SetParent(child.transform);
            var grandchildInstanceId = grandchild.GetInstanceID();
            var args = new JObject { ["instanceId"] = parent.GetInstanceID() };

            _tool.ExecuteAsync(args, CancellationToken.None).Wait();

            var grandchildObj = EditorUtility.InstanceIDToObject(grandchildInstanceId);
            Assert.IsNull(grandchildObj);
        }

        // -----------------------------------------------------------------------
        // Error: invalid instanceId
        // -----------------------------------------------------------------------

        [Test]
        public void Execute_InvalidInstanceId_ReturnsError()
        {
            var args = new JObject { ["instanceId"] = -99999 };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            Assert.IsTrue(result.IsError);
        }

        [Test]
        public void Execute_MissingInstanceId_ReturnsError()
        {
            var result = _tool.ExecuteAsync(new JObject(), CancellationToken.None).Result;

            Assert.IsTrue(result.IsError);
        }

        [Test]
        public void Execute_NullArguments_ReturnsError()
        {
            var result = _tool.ExecuteAsync(null, CancellationToken.None).Result;

            Assert.IsTrue(result.IsError);
        }

        // -----------------------------------------------------------------------
        // Undo: restoration
        // -----------------------------------------------------------------------

        [Test]
        public void Execute_AfterUndo_GameObjectIsRestored()
        {
            var go = new GameObject("ToRestore");
            var instanceId = go.GetInstanceID();
            var args = new JObject { ["instanceId"] = instanceId };

            _tool.ExecuteAsync(args, CancellationToken.None).Wait();

            // Verify it was deleted
            Assert.IsNull(EditorUtility.InstanceIDToObject(instanceId));

            Undo.PerformUndo();

            // Verify it was restored
            var restored = EditorUtility.InstanceIDToObject(instanceId);
            Assert.IsNotNull(restored);
        }

        [Test]
        public void Execute_WithChildren_AfterUndo_ChildrenAreRestored()
        {
            var parent = new GameObject("Parent");
            var child = new GameObject("Child");
            child.transform.SetParent(parent.transform);
            var parentInstanceId = parent.GetInstanceID();
            var childInstanceId = child.GetInstanceID();
            var args = new JObject { ["instanceId"] = parentInstanceId };

            _tool.ExecuteAsync(args, CancellationToken.None).Wait();

            Assert.IsNull(EditorUtility.InstanceIDToObject(parentInstanceId));
            Assert.IsNull(EditorUtility.InstanceIDToObject(childInstanceId));

            Undo.PerformUndo();

            Assert.IsNotNull(EditorUtility.InstanceIDToObject(parentInstanceId));
            Assert.IsNotNull(EditorUtility.InstanceIDToObject(childInstanceId));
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

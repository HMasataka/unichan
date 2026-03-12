using Newtonsoft.Json.Linq;
using NUnit.Framework;
using Unichan.Editor.Tools;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Unichan.Editor.Tests
{
    [TestFixture]
    internal sealed class ReparentGameObjectToolTests
    {
        private ReparentGameObjectTool _tool;

        [SetUp]
        public void SetUp()
        {
            _tool = new ReparentGameObjectTool();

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
        // Normal reparent
        // -----------------------------------------------------------------------

        [Test]
        public void ExecuteAsync_ValidReparent_ChangesParent()
        {
            var parent = new GameObject("Parent");
            var child = new GameObject("Child");
            // child is initially at root

            var args = new JObject
            {
                ["instanceId"] = child.GetInstanceID(),
                ["parentInstanceId"] = parent.GetInstanceID()
            };

            var task = _tool.ExecuteAsync(args, default);
            var result = task.Result;

            Assert.IsFalse(result.IsError);
            Assert.AreEqual(parent.transform, child.transform.parent);
        }

        [Test]
        public void ExecuteAsync_ValidReparent_ReturnsCorrectJson()
        {
            var parent = new GameObject("Parent");
            var child = new GameObject("Child");

            var args = new JObject
            {
                ["instanceId"] = child.GetInstanceID(),
                ["parentInstanceId"] = parent.GetInstanceID()
            };

            var task = _tool.ExecuteAsync(args, default);
            var result = task.Result;

            Assert.IsFalse(result.IsError);
            var content = result.Content as JArray;
            Assert.IsNotNull(content);
            var text = content[0]["text"].Value<string>();
            var json = JObject.Parse(text);
            Assert.AreEqual(child.GetInstanceID(), json["instanceId"].Value<int>());
            Assert.AreEqual("Child", json["name"].Value<string>());
            Assert.AreEqual(parent.GetInstanceID(), json["newParentInstanceId"].Value<int>());
        }

        // -----------------------------------------------------------------------
        // Move to root (parentInstanceId omitted)
        // -----------------------------------------------------------------------

        [Test]
        public void ExecuteAsync_NoParentInstanceId_MovesToRoot()
        {
            var parent = new GameObject("Parent");
            var child = new GameObject("Child");
            child.transform.SetParent(parent.transform);
            Assert.AreEqual(parent.transform, child.transform.parent);

            var args = new JObject
            {
                ["instanceId"] = child.GetInstanceID()
                // parentInstanceId is omitted
            };

            var task = _tool.ExecuteAsync(args, default);
            var result = task.Result;

            Assert.IsFalse(result.IsError);
            Assert.IsNull(child.transform.parent);
        }

        [Test]
        public void ExecuteAsync_NullParentInstanceId_MovesToRoot()
        {
            var parent = new GameObject("Parent");
            var child = new GameObject("Child");
            child.transform.SetParent(parent.transform);

            var args = new JObject
            {
                ["instanceId"] = child.GetInstanceID(),
                ["parentInstanceId"] = JValue.CreateNull()
            };

            var task = _tool.ExecuteAsync(args, default);
            var result = task.Result;

            Assert.IsFalse(result.IsError);
            Assert.IsNull(child.transform.parent);
        }

        [Test]
        public void ExecuteAsync_MovesToRoot_NewParentInstanceIdIsNull()
        {
            var parent = new GameObject("Parent");
            var child = new GameObject("Child");
            child.transform.SetParent(parent.transform);

            var args = new JObject
            {
                ["instanceId"] = child.GetInstanceID()
            };

            var task = _tool.ExecuteAsync(args, default);
            var result = task.Result;

            Assert.IsFalse(result.IsError);
            var content = result.Content as JArray;
            Assert.IsNotNull(content);
            var text = content[0]["text"].Value<string>();
            var json = JObject.Parse(text);
            Assert.IsTrue(json["newParentInstanceId"].Type == JTokenType.Null);
        }

        // -----------------------------------------------------------------------
        // Circular reference error
        // -----------------------------------------------------------------------

        [Test]
        public void ExecuteAsync_CircularReference_ReturnsError()
        {
            var parent = new GameObject("Parent");
            var child = new GameObject("Child");
            child.transform.SetParent(parent.transform);

            // Trying to make parent a child of child (circular)
            var args = new JObject
            {
                ["instanceId"] = parent.GetInstanceID(),
                ["parentInstanceId"] = child.GetInstanceID()
            };

            var task = _tool.ExecuteAsync(args, default);
            var result = task.Result;

            Assert.IsTrue(result.IsError);
            var content = result.Content as JArray;
            Assert.IsNotNull(content);
            var text = content[0]["text"].Value<string>();
            StringAssert.Contains("Cannot reparent", text);
            StringAssert.Contains("descendant", text);
        }

        [Test]
        public void ExecuteAsync_CircularReference_ParentRemainsUnchanged()
        {
            var parent = new GameObject("Parent");
            var child = new GameObject("Child");
            child.transform.SetParent(parent.transform);

            var args = new JObject
            {
                ["instanceId"] = parent.GetInstanceID(),
                ["parentInstanceId"] = child.GetInstanceID()
            };

            _tool.ExecuteAsync(args, default).Wait();

            // parent's parent should still be null (not changed)
            Assert.IsNull(parent.transform.parent);
        }

        // -----------------------------------------------------------------------
        // Invalid instanceId error
        // -----------------------------------------------------------------------

        [Test]
        public void ExecuteAsync_InvalidInstanceId_ReturnsError()
        {
            var args = new JObject
            {
                ["instanceId"] = -99999
            };

            var task = _tool.ExecuteAsync(args, default);
            var result = task.Result;

            Assert.IsTrue(result.IsError);
        }

        [Test]
        public void ExecuteAsync_MissingInstanceId_ReturnsError()
        {
            var args = new JObject();

            var task = _tool.ExecuteAsync(args, default);
            var result = task.Result;

            Assert.IsTrue(result.IsError);
        }

        [Test]
        public void ExecuteAsync_InvalidParentInstanceId_ReturnsError()
        {
            var child = new GameObject("Child");

            var args = new JObject
            {
                ["instanceId"] = child.GetInstanceID(),
                ["parentInstanceId"] = -99999
            };

            var task = _tool.ExecuteAsync(args, default);
            var result = task.Result;

            Assert.IsTrue(result.IsError);
        }

        // -----------------------------------------------------------------------
        // worldPositionStays=true preserves world position
        // -----------------------------------------------------------------------

        [Test]
        public void ExecuteAsync_WorldPositionStaysTrue_PreservesWorldPosition()
        {
            var parent = new GameObject("Parent");
            parent.transform.position = new Vector3(10f, 0f, 0f);

            var child = new GameObject("Child");
            child.transform.position = new Vector3(5f, 0f, 0f);
            // child is at world (5, 0, 0), parent is at world (10, 0, 0)

            var args = new JObject
            {
                ["instanceId"] = child.GetInstanceID(),
                ["parentInstanceId"] = parent.GetInstanceID(),
                ["worldPositionStays"] = true
            };

            var task = _tool.ExecuteAsync(args, default);
            var result = task.Result;

            Assert.IsFalse(result.IsError);
            // World position should remain (5, 0, 0)
            Assert.AreEqual(5f, child.transform.position.x, 0.001f);
        }

        [Test]
        public void ExecuteAsync_WorldPositionStaysFalse_UsesLocalPosition()
        {
            var parent = new GameObject("Parent");
            parent.transform.position = new Vector3(10f, 0f, 0f);

            var child = new GameObject("Child");
            child.transform.position = new Vector3(5f, 0f, 0f);
            // child local position before reparent is (5, 0, 0)

            var args = new JObject
            {
                ["instanceId"] = child.GetInstanceID(),
                ["parentInstanceId"] = parent.GetInstanceID(),
                ["worldPositionStays"] = false
            };

            var task = _tool.ExecuteAsync(args, default);
            var result = task.Result;

            Assert.IsFalse(result.IsError);
            // When worldPositionStays=false, local position is preserved, so world = parent + local = (10+5, 0, 0) = (15, 0, 0)
            Assert.AreEqual(15f, child.transform.position.x, 0.001f);
        }

        // -----------------------------------------------------------------------
        // Undo restores original parent
        // -----------------------------------------------------------------------

        [Test]
        public void ExecuteAsync_AfterUndo_RestoresOriginalParent()
        {
            var parent = new GameObject("Parent");
            var child = new GameObject("Child");
            // child starts at root

            var args = new JObject
            {
                ["instanceId"] = child.GetInstanceID(),
                ["parentInstanceId"] = parent.GetInstanceID()
            };

            var task = _tool.ExecuteAsync(args, default);
            var result = task.Result;

            Assert.IsFalse(result.IsError);
            Assert.AreEqual(parent.transform, child.transform.parent);

            Undo.PerformUndo();

            // After undo, child should be back at root
            Assert.IsNull(child.transform.parent);
        }

        [Test]
        public void ExecuteAsync_MoveToRootThenUndo_RestoresOriginalParent()
        {
            var parent = new GameObject("Parent");
            var child = new GameObject("Child");
            child.transform.SetParent(parent.transform);

            var args = new JObject
            {
                ["instanceId"] = child.GetInstanceID()
                // parentInstanceId omitted -> move to root
            };

            var task = _tool.ExecuteAsync(args, default);
            var result = task.Result;

            Assert.IsFalse(result.IsError);
            Assert.IsNull(child.transform.parent);

            Undo.PerformUndo();

            // After undo, child should be back under parent
            Assert.AreEqual(parent.transform, child.transform.parent);
        }
    }
}

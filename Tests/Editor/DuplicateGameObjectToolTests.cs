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
    internal sealed class DuplicateGameObjectToolTests
    {
        private DuplicateGameObjectTool _tool;

        [SetUp]
        public void SetUp()
        {
            _tool = new DuplicateGameObjectTool();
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
        public void Name_ReturnsDuplicateGameObject()
        {
            Assert.AreEqual("duplicate_gameobject", _tool.Name);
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
        // Normal duplication
        // -----------------------------------------------------------------------

        [Test]
        public void Execute_ValidInstanceId_ReturnsDuplicateData()
        {
            var go = new GameObject("SourceObject");
            var args = new JObject { ["instanceId"] = go.GetInstanceID() };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            Assert.IsFalse(result.IsError);
            var data = ParseResultData(result);
            Assert.IsNotNull(data["instanceId"]);
            Assert.IsNotNull(data["name"]);
            Assert.AreEqual(go.GetInstanceID(), (int)data["sourceInstanceId"]);
        }

        [Test]
        public void Execute_ValidInstanceId_CloneHasDifferentInstanceId()
        {
            var go = new GameObject("SourceObject");
            var sourceId = go.GetInstanceID();
            var args = new JObject { ["instanceId"] = sourceId };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            Assert.IsFalse(result.IsError);
            var data = ParseResultData(result);
            var cloneId = (int)data["instanceId"];
            Assert.AreNotEqual(sourceId, cloneId);
        }

        [Test]
        public void Execute_ValidInstanceId_CloneHasSameParent_WhenRootObject()
        {
            var go = new GameObject("SourceObject");
            var args = new JObject { ["instanceId"] = go.GetInstanceID() };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            Assert.IsFalse(result.IsError);
            var data = ParseResultData(result);
            var cloneId = (int)data["instanceId"];
            var clone = EditorUtility.InstanceIDToObject(cloneId) as GameObject;
            Assert.IsNotNull(clone);
            Assert.IsNull(clone.transform.parent, "Clone of a root object should also be at the root");
        }

        [Test]
        public void Execute_ValidInstanceId_CloneHasSameParent_WhenChildObject()
        {
            var parent = new GameObject("ParentObject");
            var child = new GameObject("ChildObject");
            child.transform.SetParent(parent.transform);
            var args = new JObject { ["instanceId"] = child.GetInstanceID() };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            Assert.IsFalse(result.IsError);
            var data = ParseResultData(result);
            var cloneId = (int)data["instanceId"];
            var clone = EditorUtility.InstanceIDToObject(cloneId) as GameObject;
            Assert.IsNotNull(clone);
            Assert.AreEqual(parent.transform, clone.transform.parent,
                "Clone should have the same parent as the source object");
        }

        // -----------------------------------------------------------------------
        // Invalid instanceId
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
        // Undo
        // -----------------------------------------------------------------------

        [Test]
        public void Execute_AfterUndo_CloneIsDestroyed()
        {
            var go = new GameObject("SourceObject");
            var args = new JObject { ["instanceId"] = go.GetInstanceID() };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;
            Assert.IsFalse(result.IsError);

            var data = ParseResultData(result);
            var cloneId = (int)data["instanceId"];
            var cloneBefore = EditorUtility.InstanceIDToObject(cloneId) as GameObject;
            Assert.IsNotNull(cloneBefore, "Clone should exist before Undo");

            Undo.PerformUndo();

            var cloneAfter = EditorUtility.InstanceIDToObject(cloneId) as GameObject;
            Assert.IsTrue(cloneAfter == null, "Clone should be destroyed after Undo");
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

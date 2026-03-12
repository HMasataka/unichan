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
    internal sealed class CreateGameObjectToolTests
    {
        private CreateGameObjectTool _tool;

        [SetUp]
        public void SetUp()
        {
            _tool = new CreateGameObjectTool();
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
        public void Name_ReturnsCreateGameObject()
        {
            Assert.AreEqual("create_gameobject", _tool.Name);
        }

        [Test]
        public void Description_IsNotNullOrEmpty()
        {
            Assert.IsFalse(string.IsNullOrEmpty(_tool.Description));
        }

        [Test]
        public void InputSchema_HasNameProperty()
        {
            var schema = _tool.InputSchema;
            Assert.IsNotNull(schema["properties"]);
            Assert.IsNotNull(schema["properties"]["name"]);
        }

        [Test]
        public void InputSchema_HasParentInstanceIdProperty()
        {
            var schema = _tool.InputSchema;
            Assert.IsNotNull(schema["properties"]);
            Assert.IsNotNull(schema["properties"]["parentInstanceId"]);
        }

        // -----------------------------------------------------------------------
        // Default name creation
        // -----------------------------------------------------------------------

        [Test]
        public void Execute_NoArguments_CreatesGameObjectWithDefaultName()
        {
            var result = _tool.ExecuteAsync(new JObject(), CancellationToken.None).Result;

            Assert.IsFalse(result.IsError);
            var data = ParseResultData(result);
            Assert.AreEqual("New GameObject", (string)data["name"]);
        }

        [Test]
        public void Execute_NoArguments_ReturnsInstanceId()
        {
            var result = _tool.ExecuteAsync(new JObject(), CancellationToken.None).Result;

            Assert.IsFalse(result.IsError);
            var data = ParseResultData(result);
            Assert.IsNotNull(data["instanceId"]);
            var instanceId = (int)data["instanceId"];
            Assert.AreNotEqual(0, instanceId);
        }

        [Test]
        public void Execute_NoArguments_GameObjectExistsInScene()
        {
            var result = _tool.ExecuteAsync(new JObject(), CancellationToken.None).Result;

            Assert.IsFalse(result.IsError);
            var data = ParseResultData(result);
            var instanceId = (int)data["instanceId"];
            var go = EditorUtility.InstanceIDToObject(instanceId) as GameObject;
            Assert.IsNotNull(go);
        }

        // -----------------------------------------------------------------------
        // Custom name creation
        // -----------------------------------------------------------------------

        [Test]
        public void Execute_WithCustomName_CreatesGameObjectWithGivenName()
        {
            var args = new JObject { ["name"] = "MyCustomObject" };
            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            Assert.IsFalse(result.IsError);
            var data = ParseResultData(result);
            Assert.AreEqual("MyCustomObject", (string)data["name"]);
        }

        [Test]
        public void Execute_WithCustomName_GameObjectExistsInScene()
        {
            var args = new JObject { ["name"] = "MyCustomObject" };
            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            Assert.IsFalse(result.IsError);
            var data = ParseResultData(result);
            var instanceId = (int)data["instanceId"];
            var go = EditorUtility.InstanceIDToObject(instanceId) as GameObject;
            Assert.IsNotNull(go);
            Assert.AreEqual("MyCustomObject", go.name);
        }

        [Test]
        public void Execute_WithEmptyName_FallsBackToDefaultName()
        {
            var args = new JObject { ["name"] = "" };
            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            Assert.IsFalse(result.IsError);
            var data = ParseResultData(result);
            Assert.AreEqual("New GameObject", (string)data["name"]);
        }

        // -----------------------------------------------------------------------
        // Parent specified
        // -----------------------------------------------------------------------

        [Test]
        public void Execute_WithParentInstanceId_CreatesChildGameObject()
        {
            var parent = new GameObject("Parent");
            var args = new JObject
            {
                ["name"] = "Child",
                ["parentInstanceId"] = parent.GetInstanceID()
            };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            Assert.IsFalse(result.IsError);
            var data = ParseResultData(result);
            var childInstanceId = (int)data["instanceId"];
            var child = EditorUtility.InstanceIDToObject(childInstanceId) as GameObject;
            Assert.IsNotNull(child);
            Assert.AreEqual(parent.transform, child.transform.parent);
        }

        [Test]
        public void Execute_WithParentInstanceId_ChildHasCorrectName()
        {
            var parent = new GameObject("Parent");
            var args = new JObject
            {
                ["name"] = "Child",
                ["parentInstanceId"] = parent.GetInstanceID()
            };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            Assert.IsFalse(result.IsError);
            var data = ParseResultData(result);
            Assert.AreEqual("Child", (string)data["name"]);
        }

        [Test]
        public void Execute_WithParentInstanceId_ParentHasOneChild()
        {
            var parent = new GameObject("Parent");
            var args = new JObject
            {
                ["name"] = "Child",
                ["parentInstanceId"] = parent.GetInstanceID()
            };

            _tool.ExecuteAsync(args, CancellationToken.None).Wait();

            Assert.AreEqual(1, parent.transform.childCount);
        }

        // -----------------------------------------------------------------------
        // Invalid parentInstanceId
        // -----------------------------------------------------------------------

        [Test]
        public void Execute_WithInvalidParentInstanceId_ReturnsError()
        {
            var args = new JObject
            {
                ["name"] = "Child",
                ["parentInstanceId"] = -99999
            };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            Assert.IsTrue(result.IsError);
        }

        [Test]
        public void Execute_WithComponentAsParentInstanceId_ReturnsError()
        {
            var go = new GameObject("TestObject");
            var component = go.GetComponent<Transform>();
            var args = new JObject
            {
                ["name"] = "Child",
                ["parentInstanceId"] = component.GetInstanceID()
            };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            Assert.IsTrue(result.IsError);
        }

        // -----------------------------------------------------------------------
        // Undo
        // -----------------------------------------------------------------------

        [Test]
        public void Execute_AfterUndo_GameObjectIsRemoved()
        {
            var args = new JObject { ["name"] = "UndoTest" };
            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            Assert.IsFalse(result.IsError);
            var data = ParseResultData(result);
            var instanceId = (int)data["instanceId"];

            // Verify the object exists before undo
            var goBefore = EditorUtility.InstanceIDToObject(instanceId) as GameObject;
            Assert.IsNotNull(goBefore);

            // Perform undo
            Undo.PerformUndo();

            // The object should no longer exist
            var goAfter = EditorUtility.InstanceIDToObject(instanceId) as GameObject;
            Assert.IsNull(goAfter);
        }

        [Test]
        public void Execute_UndoDefaultName_RemovesCreatedObject()
        {
            var result = _tool.ExecuteAsync(new JObject(), CancellationToken.None).Result;

            Assert.IsFalse(result.IsError);
            var data = ParseResultData(result);
            var instanceId = (int)data["instanceId"];

            Undo.PerformUndo();

            var go = EditorUtility.InstanceIDToObject(instanceId) as GameObject;
            Assert.IsNull(go);
        }

        // -----------------------------------------------------------------------
        // Null arguments
        // -----------------------------------------------------------------------

        [Test]
        public void Execute_NullArguments_CreatesGameObjectWithDefaultName()
        {
            var result = _tool.ExecuteAsync(null, CancellationToken.None).Result;

            Assert.IsFalse(result.IsError);
            var data = ParseResultData(result);
            Assert.AreEqual("New GameObject", (string)data["name"]);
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

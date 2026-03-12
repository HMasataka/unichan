using System.Threading;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using Unichan.Editor.Tools;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Unichan.Editor.Tests
{
    [TestFixture]
    internal sealed class GetHierarchyToolTests
    {
        private GetHierarchyTool _tool;

        [SetUp]
        public void SetUp()
        {
            _tool = new GetHierarchyTool();
            // Clean scene: destroy all root GameObjects
            var scene = SceneManager.GetActiveScene();
            foreach (var go in scene.GetRootGameObjects())
            {
                Object.DestroyImmediate(go);
            }
        }

        [TearDown]
        public void TearDown()
        {
            // Clean up after each test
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
        public void Name_ReturnsGetHierarchy()
        {
            Assert.AreEqual("get_hierarchy", _tool.Name);
        }

        [Test]
        public void Description_IsNotNullOrEmpty()
        {
            Assert.IsFalse(string.IsNullOrEmpty(_tool.Description));
        }

        [Test]
        public void InputSchema_IsNotNull()
        {
            Assert.IsNotNull(_tool.InputSchema);
        }

        // -----------------------------------------------------------------------
        // Empty scene
        // -----------------------------------------------------------------------

        [Test]
        public void Execute_EmptyScene_ReturnsEmptyGameObjectsArray()
        {
            var result = _tool.ExecuteAsync(new JObject(), CancellationToken.None).Result;

            Assert.IsFalse(result.IsError);
            var data = ParseResultData(result);
            var gameObjects = (JArray)data["gameObjects"];
            Assert.AreEqual(0, gameObjects.Count);
        }

        [Test]
        public void Execute_EmptyScene_ReturnsTotalRootCountZero()
        {
            var result = _tool.ExecuteAsync(new JObject(), CancellationToken.None).Result;

            var data = ParseResultData(result);
            Assert.AreEqual(0, (int)data["totalRootCount"]);
        }

        [Test]
        public void Execute_EmptyScene_ReturnsMainSceneContext()
        {
            var result = _tool.ExecuteAsync(new JObject(), CancellationToken.None).Result;

            var data = ParseResultData(result);
            Assert.AreEqual("main_scene", (string)data["context"]);
        }

        [Test]
        public void Execute_EmptyScene_ReturnsSceneName()
        {
            var result = _tool.ExecuteAsync(new JObject(), CancellationToken.None).Result;

            var data = ParseResultData(result);
            Assert.IsNotNull(data["scene"]);
        }

        // -----------------------------------------------------------------------
        // Single root GameObject
        // -----------------------------------------------------------------------

        [Test]
        public void Execute_SingleRoot_ReturnsOneGameObject()
        {
            new GameObject("TestObject");

            var result = _tool.ExecuteAsync(new JObject(), CancellationToken.None).Result;

            var data = ParseResultData(result);
            var gameObjects = (JArray)data["gameObjects"];
            Assert.AreEqual(1, gameObjects.Count);
            Assert.AreEqual("TestObject", (string)gameObjects[0]["name"]);
        }

        [Test]
        public void Execute_SingleRoot_IncludesInstanceId()
        {
            var go = new GameObject("TestObject");

            var result = _tool.ExecuteAsync(new JObject(), CancellationToken.None).Result;

            var data = ParseResultData(result);
            var gameObjects = (JArray)data["gameObjects"];
            Assert.AreEqual(go.GetInstanceID(), (int)gameObjects[0]["instanceId"]);
        }

        [Test]
        public void Execute_SingleRoot_IncludesActiveSelf()
        {
            new GameObject("TestObject");

            var result = _tool.ExecuteAsync(new JObject(), CancellationToken.None).Result;

            var data = ParseResultData(result);
            var gameObjects = (JArray)data["gameObjects"];
            Assert.IsTrue((bool)gameObjects[0]["activeSelf"]);
        }

        [Test]
        public void Execute_SingleRoot_IncludesTag_WhenIncludeTagTrue()
        {
            new GameObject("TestObject");

            var args = new JObject { ["includeTag"] = true };
            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            var data = ParseResultData(result);
            var gameObjects = (JArray)data["gameObjects"];
            Assert.AreEqual("Untagged", (string)gameObjects[0]["tag"]);
        }

        [Test]
        public void Execute_SingleRoot_ExcludesTag_WhenIncludeTagFalse()
        {
            new GameObject("TestObject");

            var result = _tool.ExecuteAsync(new JObject(), CancellationToken.None).Result;

            var data = ParseResultData(result);
            var gameObjects = (JArray)data["gameObjects"];
            Assert.IsNull(gameObjects[0]["tag"]);
        }

        [Test]
        public void Execute_SingleRoot_IncludesLayer()
        {
            new GameObject("TestObject");

            var result = _tool.ExecuteAsync(new JObject(), CancellationToken.None).Result;

            var data = ParseResultData(result);
            var gameObjects = (JArray)data["gameObjects"];
            Assert.AreEqual(0, (int)gameObjects[0]["layer"]);
        }

        [Test]
        public void Execute_SingleRoot_IncludesChildCount()
        {
            new GameObject("TestObject");

            var result = _tool.ExecuteAsync(new JObject(), CancellationToken.None).Result;

            var data = ParseResultData(result);
            var gameObjects = (JArray)data["gameObjects"];
            Assert.AreEqual(0, (int)gameObjects[0]["childCount"]);
        }

        [Test]
        public void Execute_SingleRoot_TotalRootCountIsOne()
        {
            new GameObject("TestObject");

            var result = _tool.ExecuteAsync(new JObject(), CancellationToken.None).Result;

            var data = ParseResultData(result);
            Assert.AreEqual(1, (int)data["totalRootCount"]);
        }

        // -----------------------------------------------------------------------
        // Multiple roots
        // -----------------------------------------------------------------------

        [Test]
        public void Execute_MultipleRoots_ReturnsAllRoots()
        {
            new GameObject("A");
            new GameObject("B");
            new GameObject("C");

            var result = _tool.ExecuteAsync(new JObject(), CancellationToken.None).Result;

            var data = ParseResultData(result);
            Assert.AreEqual(3, (int)data["totalRootCount"]);
            Assert.AreEqual(3, ((JArray)data["gameObjects"]).Count);
        }

        // -----------------------------------------------------------------------
        // Depth limiting
        // -----------------------------------------------------------------------

        [Test]
        public void Execute_WithChildren_DepthZero_ReturnsEmptyChildrenArray()
        {
            var parent = new GameObject("Parent");
            var child = new GameObject("Child");
            child.transform.SetParent(parent.transform);

            var args = new JObject { ["depth"] = 0 };
            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            var data = ParseResultData(result);
            var gameObjects = (JArray)data["gameObjects"];
            var children = (JArray)gameObjects[0]["children"];
            Assert.AreEqual(0, children.Count);
            // childCount still reports the real count
            Assert.AreEqual(1, (int)gameObjects[0]["childCount"]);
        }

        [Test]
        public void Execute_WithChildren_DepthOne_ReturnsDirectChildren()
        {
            var parent = new GameObject("Parent");
            var child = new GameObject("Child");
            var grandchild = new GameObject("Grandchild");
            child.transform.SetParent(parent.transform);
            grandchild.transform.SetParent(child.transform);

            var args = new JObject { ["depth"] = 1 };
            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            var data = ParseResultData(result);
            var gameObjects = (JArray)data["gameObjects"];
            var children = (JArray)gameObjects[0]["children"];
            Assert.AreEqual(1, children.Count);
            Assert.AreEqual("Child", (string)children[0]["name"]);
            // Grandchild should not appear (depth 1 reached)
            var grandchildren = (JArray)children[0]["children"];
            Assert.AreEqual(0, grandchildren.Count);
        }

        // -----------------------------------------------------------------------
        // Pagination: offset and limit
        // -----------------------------------------------------------------------

        [Test]
        public void Execute_OffsetSkipsRoots()
        {
            new GameObject("A");
            new GameObject("B");
            new GameObject("C");

            var args = new JObject { ["offset"] = 1 };
            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            var data = ParseResultData(result);
            Assert.AreEqual(3, (int)data["totalRootCount"]);
            var gameObjects = (JArray)data["gameObjects"];
            Assert.AreEqual(2, gameObjects.Count);
        }

        [Test]
        public void Execute_LimitRestricsRoots()
        {
            new GameObject("A");
            new GameObject("B");
            new GameObject("C");

            var args = new JObject { ["limit"] = 2 };
            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            var data = ParseResultData(result);
            Assert.AreEqual(3, (int)data["totalRootCount"]);
            var gameObjects = (JArray)data["gameObjects"];
            Assert.AreEqual(2, gameObjects.Count);
        }

        [Test]
        public void Execute_OffsetAndLimit_Combined()
        {
            new GameObject("A");
            new GameObject("B");
            new GameObject("C");
            new GameObject("D");

            var args = new JObject { ["offset"] = 1, ["limit"] = 2 };
            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            var data = ParseResultData(result);
            Assert.AreEqual(4, (int)data["totalRootCount"]);
            var gameObjects = (JArray)data["gameObjects"];
            Assert.AreEqual(2, gameObjects.Count);
        }

        [Test]
        public void Execute_OffsetBeyondCount_ReturnsEmpty()
        {
            new GameObject("A");

            var args = new JObject { ["offset"] = 100 };
            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            var data = ParseResultData(result);
            Assert.AreEqual(1, (int)data["totalRootCount"]);
            var gameObjects = (JArray)data["gameObjects"];
            Assert.AreEqual(0, gameObjects.Count);
        }

        // -----------------------------------------------------------------------
        // Default arguments (null)
        // -----------------------------------------------------------------------

        [Test]
        public void Execute_NullArguments_DoesNotThrow()
        {
            var result = _tool.ExecuteAsync(null, CancellationToken.None).Result;

            Assert.IsFalse(result.IsError);
        }

        // -----------------------------------------------------------------------
        // includeTag parameter in InputSchema
        // -----------------------------------------------------------------------

        [Test]
        public void InputSchema_ContainsIncludeTagProperty()
        {
            var schema = _tool.InputSchema;
            var properties = (JObject)schema["properties"];
            Assert.IsNotNull(properties["includeTag"]);
            Assert.AreEqual("boolean", (string)properties["includeTag"]["type"]);
        }

        // -----------------------------------------------------------------------
        // Truncation
        // -----------------------------------------------------------------------

        [Test]
        public void Execute_NoTruncation_DoesNotIncludeTruncatedField()
        {
            new GameObject("TestObject");

            var result = _tool.ExecuteAsync(new JObject(), CancellationToken.None).Result;

            var data = ParseResultData(result);
            Assert.IsNull(data["truncated"]);
            Assert.IsNull(data["truncatedAt"]);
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

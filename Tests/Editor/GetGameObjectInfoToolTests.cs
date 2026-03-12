using System.Threading;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using Unichan.Editor.Tools;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Unichan.Editor.Tests
{
    [TestFixture]
    internal sealed class GetGameObjectInfoToolTests
    {
        private GetGameObjectInfoTool _tool;

        [SetUp]
        public void SetUp()
        {
            _tool = new GetGameObjectInfoTool();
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
        public void Name_ReturnsGetGameObjectInfo()
        {
            Assert.AreEqual("get_gameobject_info", _tool.Name);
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
        // Valid instanceId
        // -----------------------------------------------------------------------

        [Test]
        public void Execute_ValidInstanceId_ReturnsName()
        {
            var go = new GameObject("MyGameObject");
            var args = new JObject { ["instanceId"] = go.GetInstanceID() };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            Assert.IsFalse(result.IsError);
            var data = ParseResultData(result);
            Assert.AreEqual("MyGameObject", (string)data["name"]);
        }

        [Test]
        public void Execute_ValidInstanceId_ReturnsInstanceId()
        {
            var go = new GameObject("MyGameObject");
            var args = new JObject { ["instanceId"] = go.GetInstanceID() };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            var data = ParseResultData(result);
            Assert.AreEqual(go.GetInstanceID(), (int)data["instanceId"]);
        }

        [Test]
        public void Execute_ValidInstanceId_ReturnsActiveSelf()
        {
            var go = new GameObject("MyGameObject");
            var args = new JObject { ["instanceId"] = go.GetInstanceID() };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            var data = ParseResultData(result);
            Assert.IsTrue((bool)data["activeSelf"]);
        }

        [Test]
        public void Execute_InactiveGameObject_ReturnsActiveSelfFalse()
        {
            var go = new GameObject("MyGameObject");
            go.SetActive(false);
            var args = new JObject { ["instanceId"] = go.GetInstanceID() };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            var data = ParseResultData(result);
            Assert.IsFalse((bool)data["activeSelf"]);
        }

        [Test]
        public void Execute_ValidInstanceId_ReturnsActiveInHierarchy()
        {
            var go = new GameObject("MyGameObject");
            var args = new JObject { ["instanceId"] = go.GetInstanceID() };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            var data = ParseResultData(result);
            Assert.IsTrue((bool)data["activeInHierarchy"]);
        }

        [Test]
        public void Execute_ValidInstanceId_ReturnsTag()
        {
            var go = new GameObject("MyGameObject");
            var args = new JObject { ["instanceId"] = go.GetInstanceID() };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            var data = ParseResultData(result);
            Assert.AreEqual("Untagged", (string)data["tag"]);
        }

        [Test]
        public void Execute_ValidInstanceId_ReturnsLayer()
        {
            var go = new GameObject("MyGameObject");
            var args = new JObject { ["instanceId"] = go.GetInstanceID() };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            var data = ParseResultData(result);
            Assert.AreEqual(0, (int)data["layer"]);
        }

        [Test]
        public void Execute_ValidInstanceId_ReturnsIsStatic()
        {
            var go = new GameObject("MyGameObject");
            var args = new JObject { ["instanceId"] = go.GetInstanceID() };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            var data = ParseResultData(result);
            Assert.IsFalse((bool)data["isStatic"]);
        }

        [Test]
        public void Execute_ValidInstanceId_ReturnsTransform()
        {
            var go = new GameObject("MyGameObject");
            go.transform.localPosition = new Vector3(1, 2, 3);
            var args = new JObject { ["instanceId"] = go.GetInstanceID() };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            var data = ParseResultData(result);
            var transform = (JObject)data["transform"];
            Assert.IsNotNull(transform["localPosition"]);
            Assert.AreEqual(1f, (float)transform["localPosition"]["x"], 0.001f);
            Assert.AreEqual(2f, (float)transform["localPosition"]["y"], 0.001f);
            Assert.AreEqual(3f, (float)transform["localPosition"]["z"], 0.001f);
        }

        [Test]
        public void Execute_ValidInstanceId_ReturnsComponents()
        {
            var go = new GameObject("MyGameObject");
            var args = new JObject { ["instanceId"] = go.GetInstanceID() };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            var data = ParseResultData(result);
            var components = (JArray)data["components"];
            Assert.IsNotNull(components);
            // At minimum, Transform component should be present
            Assert.GreaterOrEqual(components.Count, 1);
        }

        [Test]
        public void Execute_GameObjectWithBoxCollider_IncludesBoxColliderComponent()
        {
            var go = new GameObject("MyGameObject");
            go.AddComponent<BoxCollider>();
            var args = new JObject { ["instanceId"] = go.GetInstanceID() };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            var data = ParseResultData(result);
            var components = (JArray)data["components"];
            bool hasBoxCollider = false;
            foreach (var comp in components)
            {
                if ((string)comp["type"] == "BoxCollider")
                {
                    hasBoxCollider = true;
                    break;
                }
            }
            Assert.IsTrue(hasBoxCollider, "BoxCollider component should be in the components list");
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
        // Helpers
        // -----------------------------------------------------------------------

        private static JObject ParseResultData(Protocol.ToolResult result)
        {
            var text = (string)result.Content[0]["text"];
            return JObject.Parse(text);
        }
    }
}

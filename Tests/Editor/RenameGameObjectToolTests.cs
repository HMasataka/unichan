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
    internal sealed class RenameGameObjectToolTests
    {
        private RenameGameObjectTool _tool;

        [SetUp]
        public void SetUp()
        {
            _tool = new RenameGameObjectTool();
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
        public void Name_ReturnsRenameGameObject()
        {
            Assert.AreEqual("rename_gameobject", _tool.Name);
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

        [Test]
        public void InputSchema_HasRequiredName()
        {
            var schema = _tool.InputSchema;
            Assert.IsNotNull(schema["required"]);
            Assert.IsTrue(((JArray)schema["required"]).ToString().Contains("name"));
        }

        // -----------------------------------------------------------------------
        // Successful rename
        // -----------------------------------------------------------------------

        [Test]
        public void Execute_ValidRename_ReturnsSuccess()
        {
            var go = new GameObject("OldName");
            var args = new JObject
            {
                ["instanceId"] = go.GetInstanceID(),
                ["name"] = "NewName"
            };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            Assert.IsFalse(result.IsError);
        }

        [Test]
        public void Execute_ValidRename_ChangesName()
        {
            var go = new GameObject("OldName");
            var args = new JObject
            {
                ["instanceId"] = go.GetInstanceID(),
                ["name"] = "NewName"
            };

            _tool.ExecuteAsync(args, CancellationToken.None).Wait();

            Assert.AreEqual("NewName", go.name);
        }

        [Test]
        public void Execute_ValidRename_ReturnsOldName()
        {
            var go = new GameObject("OldName");
            var args = new JObject
            {
                ["instanceId"] = go.GetInstanceID(),
                ["name"] = "NewName"
            };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            var data = ParseResultData(result);
            Assert.AreEqual("OldName", (string)data["oldName"]);
        }

        [Test]
        public void Execute_ValidRename_ReturnsNewName()
        {
            var go = new GameObject("OldName");
            var args = new JObject
            {
                ["instanceId"] = go.GetInstanceID(),
                ["name"] = "NewName"
            };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            var data = ParseResultData(result);
            Assert.AreEqual("NewName", (string)data["newName"]);
        }

        [Test]
        public void Execute_ValidRename_ReturnsInstanceId()
        {
            var go = new GameObject("OldName");
            var instanceId = go.GetInstanceID();
            var args = new JObject
            {
                ["instanceId"] = instanceId,
                ["name"] = "NewName"
            };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            var data = ParseResultData(result);
            Assert.AreEqual(instanceId, (int)data["instanceId"]);
        }

        // -----------------------------------------------------------------------
        // Undo
        // -----------------------------------------------------------------------

        [Test]
        public void Execute_AfterUndo_RestoresOriginalName()
        {
            var go = new GameObject("OriginalName");
            var args = new JObject
            {
                ["instanceId"] = go.GetInstanceID(),
                ["name"] = "RenamedName"
            };

            _tool.ExecuteAsync(args, CancellationToken.None).Wait();
            Assert.AreEqual("RenamedName", go.name);

            Undo.PerformUndo();

            Assert.AreEqual("OriginalName", go.name);
        }

        // -----------------------------------------------------------------------
        // Empty name error
        // -----------------------------------------------------------------------

        [Test]
        public void Execute_EmptyName_ReturnsError()
        {
            var go = new GameObject("SomeName");
            var args = new JObject
            {
                ["instanceId"] = go.GetInstanceID(),
                ["name"] = ""
            };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            Assert.IsTrue(result.IsError);
        }

        [Test]
        public void Execute_EmptyName_DoesNotChangeName()
        {
            var go = new GameObject("SomeName");
            var args = new JObject
            {
                ["instanceId"] = go.GetInstanceID(),
                ["name"] = ""
            };

            _tool.ExecuteAsync(args, CancellationToken.None).Wait();

            Assert.AreEqual("SomeName", go.name);
        }

        [Test]
        public void Execute_MissingName_ReturnsError()
        {
            var go = new GameObject("SomeName");
            var args = new JObject
            {
                ["instanceId"] = go.GetInstanceID()
            };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            Assert.IsTrue(result.IsError);
        }

        // -----------------------------------------------------------------------
        // Invalid instanceId error
        // -----------------------------------------------------------------------

        [Test]
        public void Execute_InvalidInstanceId_ReturnsError()
        {
            var args = new JObject
            {
                ["instanceId"] = -99999,
                ["name"] = "NewName"
            };

            var result = _tool.ExecuteAsync(args, CancellationToken.None).Result;

            Assert.IsTrue(result.IsError);
        }

        [Test]
        public void Execute_MissingInstanceId_ReturnsError()
        {
            var args = new JObject
            {
                ["name"] = "NewName"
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
        // Helpers
        // -----------------------------------------------------------------------

        private static JObject ParseResultData(Protocol.ToolResult result)
        {
            var text = (string)result.Content[0]["text"];
            return JObject.Parse(text);
        }
    }
}

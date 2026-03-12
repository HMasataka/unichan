using Newtonsoft.Json.Linq;
using NUnit.Framework;
using Unichan.Editor.Tools;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Unichan.Editor.Tests
{
    [TestFixture]
    internal sealed class GameObjectResolverTests
    {
        [SetUp]
        public void SetUp()
        {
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
        // Successful resolution
        // -----------------------------------------------------------------------

        [Test]
        public void Resolve_ValidInstanceId_ReturnsGameObject()
        {
            var go = new GameObject("TestObject");
            var args = new JObject { ["instanceId"] = go.GetInstanceID() };

            var (result, error) = GameObjectResolver.Resolve(args);

            Assert.IsNull(error);
            Assert.IsNotNull(result);
            Assert.AreEqual(go.GetInstanceID(), result.GetInstanceID());
        }

        [Test]
        public void Resolve_ValidInstanceId_ErrorIsNull()
        {
            var go = new GameObject("TestObject");
            var args = new JObject { ["instanceId"] = go.GetInstanceID() };

            var (_, error) = GameObjectResolver.Resolve(args);

            Assert.IsNull(error);
        }

        [Test]
        public void Resolve_CustomParamName_ResolvesCorrectly()
        {
            var go = new GameObject("CustomParam");
            var args = new JObject { ["targetId"] = go.GetInstanceID() };

            var (result, error) = GameObjectResolver.Resolve(args, "targetId");

            Assert.IsNull(error);
            Assert.IsNotNull(result);
            Assert.AreEqual(go.GetInstanceID(), result.GetInstanceID());
        }

        // -----------------------------------------------------------------------
        // Missing parameter
        // -----------------------------------------------------------------------

        [Test]
        public void Resolve_MissingInstanceId_ReturnsError()
        {
            var args = new JObject();

            var (result, error) = GameObjectResolver.Resolve(args);

            Assert.IsNull(result);
            Assert.IsNotNull(error);
            Assert.IsTrue(error.IsError);
        }

        [Test]
        public void Resolve_NullArguments_ReturnsError()
        {
            var (result, error) = GameObjectResolver.Resolve(null);

            Assert.IsNull(result);
            Assert.IsNotNull(error);
            Assert.IsTrue(error.IsError);
        }

        // -----------------------------------------------------------------------
        // Invalid instanceId (cannot convert to int)
        // -----------------------------------------------------------------------

        [Test]
        public void Resolve_NonIntegerInstanceId_ReturnsError()
        {
            var args = new JObject { ["instanceId"] = "not_an_int" };

            var (result, error) = GameObjectResolver.Resolve(args);

            Assert.IsNull(result);
            Assert.IsNotNull(error);
            Assert.IsTrue(error.IsError);
        }

        // -----------------------------------------------------------------------
        // Object not found
        // -----------------------------------------------------------------------

        [Test]
        public void Resolve_InvalidInstanceId_ReturnsError()
        {
            var args = new JObject { ["instanceId"] = -99999 };

            var (result, error) = GameObjectResolver.Resolve(args);

            Assert.IsNull(result);
            Assert.IsNotNull(error);
            Assert.IsTrue(error.IsError);
        }

        // -----------------------------------------------------------------------
        // Object is not a GameObject (e.g. Component instanceId)
        // -----------------------------------------------------------------------

        [Test]
        public void Resolve_ComponentInstanceId_ReturnsError()
        {
            var go = new GameObject("TestObject");
            var component = go.GetComponent<Transform>();
            var args = new JObject { ["instanceId"] = component.GetInstanceID() };

            var (result, error) = GameObjectResolver.Resolve(args);

            Assert.IsNull(result);
            Assert.IsNotNull(error);
            Assert.IsTrue(error.IsError);
        }
    }
}

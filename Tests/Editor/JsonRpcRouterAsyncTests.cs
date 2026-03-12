using System;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using Unichan.Editor.Protocol;

namespace Unichan.Editor.Tests
{
    [TestFixture]
    internal sealed class JsonRpcRouterAsyncTests
    {
        private JsonRpcRouter _router;

        [SetUp]
        public void SetUp()
        {
            _router = new JsonRpcRouter();
        }

        // -----------------------------------------------------------------------
        // RouteAsync: sync handler compatibility
        // -----------------------------------------------------------------------

        [Test]
        public async Task RouteAsync_SyncHandler_ReturnsResult()
        {
            _router.RegisterHandler("ping", req =>
                JsonRpcRouter.CreateSuccessResponse(req["id"], new JObject()));

            var (responseJson, isNotification) = await _router.RouteAsync(
                "{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"ping\"}");

            Assert.IsFalse(isNotification);
            var response = JObject.Parse(responseJson);
            Assert.AreEqual("2.0", (string)response["jsonrpc"]);
            Assert.AreEqual(1, (int)response["id"]);
            Assert.IsNotNull(response["result"]);
        }

        [Test]
        public async Task RouteAsync_SyncHandlerThrows_ReturnsInternalError()
        {
            _router.RegisterHandler("boom", _ => throw new InvalidOperationException("test"));

            var (responseJson, _) = await _router.RouteAsync(
                "{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"boom\"}");

            var response = JObject.Parse(responseJson);
            Assert.AreEqual(-32603, (int)response["error"]["code"]);
        }

        // -----------------------------------------------------------------------
        // RouteAsync: async handler
        // -----------------------------------------------------------------------

        [Test]
        public async Task RouteAsync_AsyncHandler_IsAwaited()
        {
            bool handlerCalled = false;
            _router.RegisterAsyncHandler("async/method", async req =>
            {
                await Task.Yield();
                handlerCalled = true;
                return JsonRpcRouter.CreateSuccessResponse(req["id"], new JObject { ["async"] = true });
            });

            var (responseJson, isNotification) = await _router.RouteAsync(
                "{\"jsonrpc\":\"2.0\",\"id\":10,\"method\":\"async/method\"}");

            Assert.IsTrue(handlerCalled);
            Assert.IsFalse(isNotification);
            var response = JObject.Parse(responseJson);
            Assert.AreEqual(10, (int)response["id"]);
            Assert.AreEqual(true, (bool)response["result"]["async"]);
        }

        [Test]
        public async Task RouteAsync_AsyncHandlerThrows_ReturnsInternalError()
        {
            _router.RegisterAsyncHandler("async/boom", async _ =>
            {
                await Task.Yield();
                throw new InvalidOperationException("async error");
            });

            var (responseJson, _) = await _router.RouteAsync(
                "{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"async/boom\"}");

            var response = JObject.Parse(responseJson);
            Assert.AreEqual(-32603, (int)response["error"]["code"]);
        }

        // -----------------------------------------------------------------------
        // RouteAsync: async handler takes priority over sync handler
        // -----------------------------------------------------------------------

        [Test]
        public async Task RouteAsync_BothSyncAndAsyncRegistered_AsyncTakesPriority()
        {
            _router.RegisterHandler("dual", req =>
                JsonRpcRouter.CreateSuccessResponse(req["id"], new JObject { ["from"] = "sync" }));

            _router.RegisterAsyncHandler("dual", req =>
                Task.FromResult(
                    JsonRpcRouter.CreateSuccessResponse(req["id"], new JObject { ["from"] = "async" })));

            var (responseJson, _) = await _router.RouteAsync(
                "{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"dual\"}");

            var response = JObject.Parse(responseJson);
            Assert.AreEqual("async", (string)response["result"]["from"]);
        }

        // -----------------------------------------------------------------------
        // RouteAsync: parse errors
        // -----------------------------------------------------------------------

        [Test]
        public async Task RouteAsync_InvalidJson_ReturnsParseError()
        {
            var (responseJson, isNotification) = await _router.RouteAsync("not-json{{{");

            Assert.IsFalse(isNotification);
            var response = JObject.Parse(responseJson);
            Assert.AreEqual(-32700, (int)response["error"]["code"]);
        }

        // -----------------------------------------------------------------------
        // RouteAsync: notifications
        // -----------------------------------------------------------------------

        [Test]
        public async Task RouteAsync_Notification_ReturnsIsNotificationTrue()
        {
            bool handlerCalled = false;
            _router.RegisterNotificationHandler("notifications/test", _ => { handlerCalled = true; });

            var (responseJson, isNotification) = await _router.RouteAsync(
                "{\"jsonrpc\":\"2.0\",\"method\":\"notifications/test\"}");

            Assert.IsTrue(handlerCalled);
            Assert.IsTrue(isNotification);
            Assert.IsNull(responseJson);
        }

        // -----------------------------------------------------------------------
        // RouteAsync: method not found
        // -----------------------------------------------------------------------

        [Test]
        public async Task RouteAsync_UnknownMethod_ReturnsMethodNotFound()
        {
            var (responseJson, _) = await _router.RouteAsync(
                "{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"nonexistent\"}");

            var response = JObject.Parse(responseJson);
            Assert.AreEqual(-32601, (int)response["error"]["code"]);
        }

        // -----------------------------------------------------------------------
        // RouteAsync: invalid request
        // -----------------------------------------------------------------------

        [Test]
        public async Task RouteAsync_MissingJsonrpc_ReturnsInvalidRequest()
        {
            var (responseJson, _) = await _router.RouteAsync(
                "{\"id\":1,\"method\":\"ping\"}");

            var response = JObject.Parse(responseJson);
            Assert.AreEqual(-32600, (int)response["error"]["code"]);
        }

        [Test]
        public async Task RouteAsync_BatchArray_ReturnsBatchNotSupported()
        {
            var (responseJson, _) = await _router.RouteAsync(
                "[{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"ping\"}]");

            var response = JObject.Parse(responseJson);
            Assert.AreEqual(-32600, (int)response["error"]["code"]);
        }

        // -----------------------------------------------------------------------
        // Existing Route still works (not broken by RouteAsync additions)
        // -----------------------------------------------------------------------

        [Test]
        public void Route_StillWorksAfterRegisteringAsyncHandler()
        {
            _router.RegisterHandler("ping", req =>
                JsonRpcRouter.CreateSuccessResponse(req["id"], new JObject()));

            _router.RegisterAsyncHandler("async/method", req =>
                Task.FromResult(
                    JsonRpcRouter.CreateSuccessResponse(req["id"], new JObject())));

            // The sync Route method should still work for sync handlers
            var (responseJson, isNotification) = _router.Route(
                "{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"ping\"}");

            Assert.IsFalse(isNotification);
            var response = JObject.Parse(responseJson);
            Assert.AreEqual(1, (int)response["id"]);
            Assert.IsNotNull(response["result"]);
        }
    }
}

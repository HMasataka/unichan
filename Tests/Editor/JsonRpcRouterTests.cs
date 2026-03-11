using System;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using Unichan.Editor.Protocol;

namespace Unichan.Editor.Tests
{
    [TestFixture]
    internal sealed class JsonRpcRouterTests
    {
        private JsonRpcRouter _router;

        [SetUp]
        public void SetUp()
        {
            _router = new JsonRpcRouter();
        }

        // -----------------------------------------------------------------------
        // Route: Parse errors
        // -----------------------------------------------------------------------

        [Test]
        public void Route_InvalidJson_ReturnsParsErrorCode()
        {
            var (responseJson, isNotification) = _router.Route("not-json{{{");

            Assert.IsFalse(isNotification);
            var response = JObject.Parse(responseJson);
            Assert.AreEqual("2.0", (string)response["jsonrpc"]);
            Assert.AreEqual(JTokenType.Null, response["id"].Type);
            Assert.AreEqual(-32700, (int)response["error"]["code"]);
            Assert.AreEqual("Parse error", (string)response["error"]["message"]);
        }

        [Test]
        public void Route_EmptyString_ReturnsParseError()
        {
            var (responseJson, isNotification) = _router.Route("");

            Assert.IsFalse(isNotification);
            var response = JObject.Parse(responseJson);
            Assert.AreEqual(-32700, (int)response["error"]["code"]);
        }

        // -----------------------------------------------------------------------
        // Route: Invalid Request (batch)
        // -----------------------------------------------------------------------

        [Test]
        public void Route_JsonArray_ReturnsBatchNotSupportedError()
        {
            var (responseJson, isNotification) = _router.Route("[{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"ping\"}]");

            Assert.IsFalse(isNotification);
            var response = JObject.Parse(responseJson);
            Assert.AreEqual(-32600, (int)response["error"]["code"]);
            StringAssert.Contains("batch", (string)response["error"]["message"]);
        }

        // -----------------------------------------------------------------------
        // Route: Invalid Request (malformed objects)
        // -----------------------------------------------------------------------

        [Test]
        public void Route_NonObjectNonArrayToken_ReturnsInvalidRequest()
        {
            var (responseJson, isNotification) = _router.Route("\"just a string\"");

            Assert.IsFalse(isNotification);
            var response = JObject.Parse(responseJson);
            Assert.AreEqual(-32600, (int)response["error"]["code"]);
        }

        [Test]
        public void Route_MissingJsonrpcField_ReturnsInvalidRequest()
        {
            var (responseJson, isNotification) = _router.Route("{\"id\":1,\"method\":\"ping\"}");

            Assert.IsFalse(isNotification);
            var response = JObject.Parse(responseJson);
            Assert.AreEqual(-32600, (int)response["error"]["code"]);
        }

        [Test]
        public void Route_JsonrpcFieldNotTwoPointZero_ReturnsInvalidRequest()
        {
            var (responseJson, isNotification) = _router.Route("{\"jsonrpc\":\"1.0\",\"id\":1,\"method\":\"ping\"}");

            Assert.IsFalse(isNotification);
            var response = JObject.Parse(responseJson);
            Assert.AreEqual(-32600, (int)response["error"]["code"]);
        }

        [Test]
        public void Route_MissingMethodField_ReturnsInvalidRequest()
        {
            var (responseJson, isNotification) = _router.Route("{\"jsonrpc\":\"2.0\",\"id\":1}");

            Assert.IsFalse(isNotification);
            var response = JObject.Parse(responseJson);
            Assert.AreEqual(-32600, (int)response["error"]["code"]);
        }

        [Test]
        public void Route_MethodFieldIsNumber_ReturnsInvalidRequest()
        {
            var (responseJson, isNotification) = _router.Route("{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":42}");

            Assert.IsFalse(isNotification);
            var response = JObject.Parse(responseJson);
            Assert.AreEqual(-32600, (int)response["error"]["code"]);
        }

        // -----------------------------------------------------------------------
        // Route: Method not found
        // -----------------------------------------------------------------------

        [Test]
        public void Route_UnknownMethod_ReturnsMethodNotFound()
        {
            var (responseJson, isNotification) = _router.Route("{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"nonexistent/method\"}");

            Assert.IsFalse(isNotification);
            var response = JObject.Parse(responseJson);
            Assert.AreEqual(-32601, (int)response["error"]["code"]);
            Assert.AreEqual("Method not found", (string)response["error"]["message"]);
        }

        [Test]
        public void Route_UnknownMethod_ResponseIdMatchesRequest()
        {
            var (responseJson, _) = _router.Route("{\"jsonrpc\":\"2.0\",\"id\":42,\"method\":\"unknown\"}");

            var response = JObject.Parse(responseJson);
            Assert.AreEqual(42, (int)response["id"]);
        }

        // -----------------------------------------------------------------------
        // Route: Registered request handlers
        // -----------------------------------------------------------------------

        [Test]
        public void Route_RegisteredMethod_CallsHandlerAndReturnsResult()
        {
            bool handlerCalled = false;
            _router.RegisterHandler("ping", req =>
            {
                handlerCalled = true;
                return JsonRpcRouter.CreateSuccessResponse(req["id"], new JObject());
            });

            var (responseJson, isNotification) = _router.Route("{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"ping\"}");

            Assert.IsTrue(handlerCalled);
            Assert.IsFalse(isNotification);
            var response = JObject.Parse(responseJson);
            Assert.AreEqual("2.0", (string)response["jsonrpc"]);
            Assert.AreEqual(1, (int)response["id"]);
            Assert.IsNotNull(response["result"]);
        }

        [Test]
        public void Route_RegisteredMethod_HandlerReceivesFullRequestObject()
        {
            JObject receivedRequest = null;
            _router.RegisterHandler("echo", req =>
            {
                receivedRequest = req;
                return JsonRpcRouter.CreateSuccessResponse(req["id"], new JObject());
            });

            _router.Route("{\"jsonrpc\":\"2.0\",\"id\":99,\"method\":\"echo\",\"params\":{\"text\":\"hello\"}}");

            Assert.IsNotNull(receivedRequest);
            Assert.AreEqual(99, (int)receivedRequest["id"]);
            Assert.AreEqual("hello", (string)receivedRequest["params"]["text"]);
        }

        [Test]
        public void Route_HandlerThrowsException_ReturnsInternalError()
        {
            _router.RegisterHandler("boom", _ => throw new InvalidOperationException("test error"));

            var (responseJson, isNotification) = _router.Route("{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"boom\"}");

            Assert.IsFalse(isNotification);
            var response = JObject.Parse(responseJson);
            Assert.AreEqual(-32603, (int)response["error"]["code"]);
            Assert.AreEqual("Internal error", (string)response["error"]["message"]);
        }

        // -----------------------------------------------------------------------
        // Route: id field handling
        // -----------------------------------------------------------------------

        [Test]
        public void Route_RequestWithNullId_IsNotTreatedAsNotification()
        {
            _router.RegisterHandler("ping", req =>
                JsonRpcRouter.CreateSuccessResponse(req["id"], new JObject()));

            var (responseJson, isNotification) = _router.Route("{\"jsonrpc\":\"2.0\",\"id\":null,\"method\":\"ping\"}");

            // id: null is a valid request (not a notification)
            Assert.IsFalse(isNotification);
            Assert.IsNotNull(responseJson);
            var response = JObject.Parse(responseJson);
            Assert.AreEqual(JTokenType.Null, response["id"].Type);
        }

        [Test]
        public void Route_RequestWithStringId_PreservesIdInResponse()
        {
            _router.RegisterHandler("ping", req =>
                JsonRpcRouter.CreateSuccessResponse(req["id"], new JObject()));

            var (responseJson, _) = _router.Route("{\"jsonrpc\":\"2.0\",\"id\":\"req-abc\",\"method\":\"ping\"}");

            var response = JObject.Parse(responseJson);
            Assert.AreEqual("req-abc", (string)response["id"]);
        }

        // -----------------------------------------------------------------------
        // Route: Notifications (no "id" field)
        // -----------------------------------------------------------------------

        [Test]
        public void Route_NotificationWithRegisteredHandler_ReturnsIsNotificationTrue()
        {
            bool handlerCalled = false;
            _router.RegisterNotificationHandler("notifications/initialized", _ => { handlerCalled = true; });

            var (responseJson, isNotification) = _router.Route("{\"jsonrpc\":\"2.0\",\"method\":\"notifications/initialized\"}");

            Assert.IsTrue(handlerCalled);
            Assert.IsTrue(isNotification);
            Assert.IsNull(responseJson);
        }

        [Test]
        public void Route_NotificationWithUnknownMethod_SilentlyAcceptsReturnsIsNotificationTrue()
        {
            // JSON-RPC 2.0 spec: unknown notifications are silently accepted
            var (responseJson, isNotification) = _router.Route("{\"jsonrpc\":\"2.0\",\"method\":\"unknown/notification\"}");

            Assert.IsTrue(isNotification);
            Assert.IsNull(responseJson);
        }

        [Test]
        public void Route_NotificationHandlerThrowsException_StillReturnsIsNotificationTrue()
        {
            _router.RegisterNotificationHandler("badnotif", _ => throw new Exception("notification error"));

            var (responseJson, isNotification) = _router.Route("{\"jsonrpc\":\"2.0\",\"method\":\"badnotif\"}");

            // Notification errors are logged but do not produce an error response
            Assert.IsTrue(isNotification);
            Assert.IsNull(responseJson);
        }

        // -----------------------------------------------------------------------
        // CreateSuccessResponse
        // -----------------------------------------------------------------------

        [Test]
        public void CreateSuccessResponse_WithIntId_ReturnsWellFormedResponse()
        {
            var id = new JValue(1);
            var result = new JObject { ["foo"] = "bar" };

            var response = JsonRpcRouter.CreateSuccessResponse(id, result);

            Assert.AreEqual("2.0", (string)response["jsonrpc"]);
            Assert.AreEqual(1, (int)response["id"]);
            Assert.AreEqual("bar", (string)response["result"]["foo"]);
        }

        [Test]
        public void CreateSuccessResponse_WithNullId_SetsIdToJsonNull()
        {
            var response = JsonRpcRouter.CreateSuccessResponse(null, new JObject());

            Assert.AreEqual(JTokenType.Null, response["id"].Type);
        }

        [Test]
        public void CreateSuccessResponse_WithNullResult_SetsResultToEmptyObject()
        {
            var response = JsonRpcRouter.CreateSuccessResponse(new JValue(1), null);

            Assert.IsNotNull(response["result"]);
            Assert.AreEqual(JTokenType.Object, response["result"].Type);
        }

        // -----------------------------------------------------------------------
        // CreateErrorResponse
        // -----------------------------------------------------------------------

        [Test]
        public void CreateErrorResponse_WithCode_ReturnsWellFormedErrorObject()
        {
            var id = new JValue(5);

            var response = JsonRpcRouter.CreateErrorResponse(id, -32601, "Method not found");

            Assert.AreEqual("2.0", (string)response["jsonrpc"]);
            Assert.AreEqual(5, (int)response["id"]);
            Assert.AreEqual(-32601, (int)response["error"]["code"]);
            Assert.AreEqual("Method not found", (string)response["error"]["message"]);
        }

        [Test]
        public void CreateErrorResponse_WithNullId_SetsIdToJsonNull()
        {
            var response = JsonRpcRouter.CreateErrorResponse(null, -32700, "Parse error");

            Assert.AreEqual(JTokenType.Null, response["id"].Type);
        }

        // -----------------------------------------------------------------------
        // RegisterHandler: last registration wins
        // -----------------------------------------------------------------------

        [Test]
        public void RegisterHandler_RegisteringSameMethodTwice_LastHandlerIsUsed()
        {
            _router.RegisterHandler("ping", _ =>
                JsonRpcRouter.CreateSuccessResponse(new JValue(1), new JObject { ["from"] = "first" }));
            _router.RegisterHandler("ping", req =>
                JsonRpcRouter.CreateSuccessResponse(req["id"], new JObject { ["from"] = "second" }));

            var (responseJson, _) = _router.Route("{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"ping\"}");

            var response = JObject.Parse(responseJson);
            Assert.AreEqual("second", (string)response["result"]["from"]);
        }
    }
}

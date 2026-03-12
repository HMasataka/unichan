using Newtonsoft.Json.Linq;
using NUnit.Framework;
using Unichan.Editor.Protocol;

namespace Unichan.Editor.Tests
{
    [TestFixture]
    internal sealed class McpProtocolHandlerTests
    {
        private ToolRegistry _toolRegistry;
        private McpProtocolHandler _handler;
        private JsonRpcRouter _router;

        [SetUp]
        public void SetUp()
        {
            _toolRegistry = new ToolRegistry();
            _handler = new McpProtocolHandler(_toolRegistry);
            _router = new JsonRpcRouter();
            _handler.RegisterHandlers(_router);
        }

        // -----------------------------------------------------------------------
        // initialize
        // -----------------------------------------------------------------------

        [Test]
        public void HandleInitialize_ReturnsProtocolVersionTwoZeroTwoFiveZeroThreeZeroTwoSix()
        {
            var request = MakeRequest("initialize", 1);

            var response = _handler.HandleInitialize(request);

            Assert.AreEqual("2025-03-26", (string)response["result"]["protocolVersion"]);
        }

        [Test]
        public void HandleInitialize_ReturnsServerNameUnichan()
        {
            var request = MakeRequest("initialize", 1);

            var response = _handler.HandleInitialize(request);

            Assert.AreEqual("unichan", (string)response["result"]["serverInfo"]["name"]);
        }

        [Test]
        public void HandleInitialize_ReturnsServerVersionZeroPointThreePointZero()
        {
            var request = MakeRequest("initialize", 1);

            var response = _handler.HandleInitialize(request);

            Assert.AreEqual("0.3.0", (string)response["result"]["serverInfo"]["version"]);
        }

        [Test]
        public void HandleInitialize_ReturnsCapabilitiesWithToolsListChangedFalse()
        {
            var request = MakeRequest("initialize", 1);

            var response = _handler.HandleInitialize(request);

            var tools = response["result"]["capabilities"]["tools"];
            Assert.IsNotNull(tools);
            Assert.AreEqual(false, (bool)tools["listChanged"]);
        }

        [Test]
        public void HandleInitialize_ResponseIdMatchesRequestId()
        {
            var request = MakeRequest("initialize", 7);

            var response = _handler.HandleInitialize(request);

            Assert.AreEqual(7, (int)response["id"]);
        }

        [Test]
        public void HandleInitialize_ResponseHasJsonrpcTwoPointZero()
        {
            var request = MakeRequest("initialize", 1);

            var response = _handler.HandleInitialize(request);

            Assert.AreEqual("2.0", (string)response["jsonrpc"]);
        }

        [Test]
        public void HandleInitialize_CalledTwice_SecondCallSucceeds()
        {
            // v0.1 allows re-initialization (no session management)
            var request = MakeRequest("initialize", 1);

            _handler.HandleInitialize(request);
            var response2 = _handler.HandleInitialize(MakeRequest("initialize", 2));

            Assert.AreEqual("2025-03-26", (string)response2["result"]["protocolVersion"]);
        }

        [Test]
        public void HandleInitialize_ViaRouter_ReturnsSuccessResponse()
        {
            const string json = "{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"initialize\","
                + "\"params\":{\"protocolVersion\":\"2025-03-26\",\"capabilities\":{},"
                + "\"clientInfo\":{\"name\":\"test\",\"version\":\"1.0\"}}}";

            var (responseJson, isNotification) = _router.Route(json);

            Assert.IsFalse(isNotification);
            var response = JObject.Parse(responseJson);
            Assert.AreEqual("2025-03-26", (string)response["result"]["protocolVersion"]);
        }

        // -----------------------------------------------------------------------
        // notifications/initialized
        // -----------------------------------------------------------------------

        [Test]
        public void HandleInitialized_ViaRouter_Returns202Notification()
        {
            const string json = "{\"jsonrpc\":\"2.0\",\"method\":\"notifications/initialized\"}";

            var (responseJson, isNotification) = _router.Route(json);

            Assert.IsTrue(isNotification);
            Assert.IsNull(responseJson);
        }

        [Test]
        public void HandleInitialized_DirectCall_DoesNotThrow()
        {
            var notification = new JObject
            {
                ["jsonrpc"] = "2.0",
                ["method"] = "notifications/initialized"
            };

            Assert.DoesNotThrow(() => _handler.HandleInitialized(notification));
        }

        // -----------------------------------------------------------------------
        // ping
        // -----------------------------------------------------------------------

        [Test]
        public void HandlePing_ReturnsEmptyResultObject()
        {
            var request = MakeRequest("ping", 2);

            var response = _handler.HandlePing(request);

            Assert.IsNotNull(response["result"]);
            Assert.AreEqual(JTokenType.Object, response["result"].Type);
            Assert.AreEqual(0, ((JObject)response["result"]).Count);
        }

        [Test]
        public void HandlePing_ResponseIdMatchesRequestId()
        {
            var request = MakeRequest("ping", 99);

            var response = _handler.HandlePing(request);

            Assert.AreEqual(99, (int)response["id"]);
        }

        [Test]
        public void HandlePing_ResponseHasJsonrpcTwoPointZero()
        {
            var request = MakeRequest("ping", 1);

            var response = _handler.HandlePing(request);

            Assert.AreEqual("2.0", (string)response["jsonrpc"]);
        }

        [Test]
        public void HandlePing_ViaRouter_ReturnsSuccessResponse()
        {
            const string json = "{\"jsonrpc\":\"2.0\",\"id\":2,\"method\":\"ping\"}";

            var (responseJson, isNotification) = _router.Route(json);

            Assert.IsFalse(isNotification);
            var response = JObject.Parse(responseJson);
            Assert.AreEqual(2, (int)response["id"]);
            Assert.IsNotNull(response["result"]);
        }

        // -----------------------------------------------------------------------
        // tools/list (empty registry)
        // -----------------------------------------------------------------------

        [Test]
        public void HandleToolsList_WithNoToolsRegistered_ReturnsEmptyToolsArray()
        {
            var request = MakeRequest("tools/list", 3);

            var response = _handler.HandleToolsList(request);

            var tools = response["result"]["tools"];
            Assert.IsNotNull(tools);
            Assert.AreEqual(JTokenType.Array, tools.Type);
            Assert.AreEqual(0, ((JArray)tools).Count);
        }

        [Test]
        public void HandleToolsList_ResponseIdMatchesRequestId()
        {
            var request = MakeRequest("tools/list", 55);

            var response = _handler.HandleToolsList(request);

            Assert.AreEqual(55, (int)response["id"]);
        }

        [Test]
        public void HandleToolsList_ResponseHasJsonrpcTwoPointZero()
        {
            var request = MakeRequest("tools/list", 1);

            var response = _handler.HandleToolsList(request);

            Assert.AreEqual("2.0", (string)response["jsonrpc"]);
        }

        [Test]
        public void HandleToolsList_WithOneToolRegistered_ReturnsToolInArray()
        {
            _toolRegistry.Register(new FakeMcpTool("my_tool", "Does something", null));
            var request = MakeRequest("tools/list", 1);

            var response = _handler.HandleToolsList(request);

            var tools = (JArray)response["result"]["tools"];
            Assert.AreEqual(1, tools.Count);
            Assert.AreEqual("my_tool", (string)tools[0]["name"]);
        }

        [Test]
        public void HandleToolsList_ViaRouter_ReturnsSuccessResponse()
        {
            const string json = "{\"jsonrpc\":\"2.0\",\"id\":3,\"method\":\"tools/list\"}";

            var (responseJson, isNotification) = _router.Route(json);

            Assert.IsFalse(isNotification);
            var response = JObject.Parse(responseJson);
            Assert.AreEqual(JTokenType.Array, response["result"]["tools"].Type);
        }

        // -----------------------------------------------------------------------
        // RegisterHandlers: all four methods are wired to the router
        // -----------------------------------------------------------------------

        [Test]
        public void RegisterHandlers_InitializeIsRouted()
        {
            const string json = "{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"initialize\",\"params\":{}}";

            var (responseJson, _) = _router.Route(json);

            var response = JObject.Parse(responseJson);
            Assert.IsNull(response["error"]);
            Assert.IsNotNull(response["result"]);
        }

        [Test]
        public void RegisterHandlers_PingIsRouted()
        {
            const string json = "{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"ping\"}";

            var (responseJson, _) = _router.Route(json);

            var response = JObject.Parse(responseJson);
            Assert.IsNull(response["error"]);
        }

        [Test]
        public void RegisterHandlers_ToolsListIsRouted()
        {
            const string json = "{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"tools/list\"}";

            var (responseJson, _) = _router.Route(json);

            var response = JObject.Parse(responseJson);
            Assert.IsNull(response["error"]);
        }

        [Test]
        public void RegisterHandlers_NotificationsInitializedIsRouted()
        {
            const string json = "{\"jsonrpc\":\"2.0\",\"method\":\"notifications/initialized\"}";

            var (responseJson, isNotification) = _router.Route(json);

            Assert.IsTrue(isNotification);
            Assert.IsNull(responseJson);
        }

        // -----------------------------------------------------------------------
        // Helpers
        // -----------------------------------------------------------------------

        private static JObject MakeRequest(string method, int id)
        {
            return new JObject
            {
                ["jsonrpc"] = "2.0",
                ["id"] = id,
                ["method"] = method
            };
        }

        private sealed class FakeMcpTool : IMcpTool
        {
            public string Name { get; }
            public string Description { get; }
            public JObject InputSchema { get; }

            public FakeMcpTool(string name, string description, JObject inputSchema)
            {
                Name = name;
                Description = description;
                InputSchema = inputSchema;
            }
        }
    }
}

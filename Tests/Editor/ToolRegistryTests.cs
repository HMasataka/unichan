using Newtonsoft.Json.Linq;
using NUnit.Framework;
using Unichan.Editor.Protocol;

namespace Unichan.Editor.Tests
{
    [TestFixture]
    internal sealed class ToolRegistryTests
    {
        private ToolRegistry _registry;

        [SetUp]
        public void SetUp()
        {
            _registry = new ToolRegistry();
        }

        // -----------------------------------------------------------------------
        // GetToolsList: empty registry
        // -----------------------------------------------------------------------

        [Test]
        public void GetToolsList_WithNoToolsRegistered_ReturnsEmptyArray()
        {
            var list = _registry.GetToolsList();

            Assert.IsNotNull(list);
            Assert.AreEqual(0, list.Count);
        }

        // -----------------------------------------------------------------------
        // Register + GetToolsList: single tool
        // -----------------------------------------------------------------------

        [Test]
        public void GetToolsList_AfterRegisteringOneTool_ReturnsArrayWithOneTool()
        {
            _registry.Register(new FakeMcpTool("tool_a", "Description A", null));

            var list = _registry.GetToolsList();

            Assert.AreEqual(1, list.Count);
        }

        [Test]
        public void GetToolsList_RegisteredToolName_IsIncludedInDescriptor()
        {
            _registry.Register(new FakeMcpTool("my_tool", "Does stuff", null));

            var list = _registry.GetToolsList();

            Assert.AreEqual("my_tool", (string)list[0]["name"]);
        }

        [Test]
        public void GetToolsList_RegisteredToolDescription_IsIncludedInDescriptor()
        {
            _registry.Register(new FakeMcpTool("my_tool", "Does stuff", null));

            var list = _registry.GetToolsList();

            Assert.AreEqual("Does stuff", (string)list[0]["description"]);
        }

        [Test]
        public void GetToolsList_RegisteredToolWithNullInputSchema_DefaultsToObjectType()
        {
            _registry.Register(new FakeMcpTool("my_tool", "Desc", null));

            var list = _registry.GetToolsList();

            var schema = (JObject)list[0]["inputSchema"];
            Assert.IsNotNull(schema);
            Assert.AreEqual("object", (string)schema["type"]);
        }

        [Test]
        public void GetToolsList_RegisteredToolWithInputSchema_SchemaIsPreserved()
        {
            var schema = new JObject
            {
                ["type"] = "object",
                ["properties"] = new JObject
                {
                    ["scene_name"] = new JObject { ["type"] = "string" }
                }
            };
            _registry.Register(new FakeMcpTool("open_scene", "Opens a scene", schema));

            var list = _registry.GetToolsList();

            var returnedSchema = (JObject)list[0]["inputSchema"];
            Assert.AreEqual("object", (string)returnedSchema["type"]);
            Assert.IsNotNull(returnedSchema["properties"]["scene_name"]);
        }

        [Test]
        public void GetToolsList_InputSchemaIsDeepCopy_MutatingReturnedValueDoesNotAffectRegistry()
        {
            var schema = new JObject { ["type"] = "object" };
            _registry.Register(new FakeMcpTool("my_tool", "Desc", schema));

            var list = _registry.GetToolsList();
            ((JObject)list[0]["inputSchema"])["type"] = "array";

            // Second call should return the original schema
            var list2 = _registry.GetToolsList();
            Assert.AreEqual("object", (string)list2[0]["inputSchema"]["type"]);
        }

        // -----------------------------------------------------------------------
        // Register + GetToolsList: multiple tools
        // -----------------------------------------------------------------------

        [Test]
        public void GetToolsList_AfterRegisteringThreeTools_ReturnsAllThree()
        {
            _registry.Register(new FakeMcpTool("tool_a", "A", null));
            _registry.Register(new FakeMcpTool("tool_b", "B", null));
            _registry.Register(new FakeMcpTool("tool_c", "C", null));

            var list = _registry.GetToolsList();

            Assert.AreEqual(3, list.Count);
        }

        [Test]
        public void GetToolsList_MultipleTools_OrderMatchesRegistrationOrder()
        {
            _registry.Register(new FakeMcpTool("first", "First", null));
            _registry.Register(new FakeMcpTool("second", "Second", null));

            var list = _registry.GetToolsList();

            Assert.AreEqual("first", (string)list[0]["name"]);
            Assert.AreEqual("second", (string)list[1]["name"]);
        }

        // -----------------------------------------------------------------------
        // Helpers
        // -----------------------------------------------------------------------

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

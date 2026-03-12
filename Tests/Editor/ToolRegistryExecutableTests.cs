using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using Unichan.Editor.Protocol;

namespace Unichan.Editor.Tests
{
    [TestFixture]
    internal sealed class ToolRegistryExecutableTests
    {
        private ToolRegistry _registry;

        [SetUp]
        public void SetUp()
        {
            _registry = new ToolRegistry();
        }

        // -----------------------------------------------------------------------
        // RegisterExecutable + GetToolsList
        // -----------------------------------------------------------------------

        [Test]
        public void RegisterExecutable_ToolAppearsInGetToolsList()
        {
            _registry.RegisterExecutable(new FakeExecutableTool("exec_tool", "An executable tool", null));

            var list = _registry.GetToolsList();

            Assert.AreEqual(1, list.Count);
            Assert.AreEqual("exec_tool", (string)list[0]["name"]);
        }

        [Test]
        public void RegisterExecutable_MultipleTimes_AllAppearInGetToolsList()
        {
            _registry.RegisterExecutable(new FakeExecutableTool("tool_a", "A", null));
            _registry.RegisterExecutable(new FakeExecutableTool("tool_b", "B", null));

            var list = _registry.GetToolsList();

            Assert.AreEqual(2, list.Count);
        }

        [Test]
        public void RegisterExecutable_MixedWithRegister_AllAppearInGetToolsList()
        {
            _registry.Register(new FakeMcpTool("plain_tool", "Plain", null));
            _registry.RegisterExecutable(new FakeExecutableTool("exec_tool", "Exec", null));

            var list = _registry.GetToolsList();

            Assert.AreEqual(2, list.Count);
            Assert.AreEqual("plain_tool", (string)list[0]["name"]);
            Assert.AreEqual("exec_tool", (string)list[1]["name"]);
        }

        // -----------------------------------------------------------------------
        // GetExecutableTool
        // -----------------------------------------------------------------------

        [Test]
        public void GetExecutableTool_RegisteredName_ReturnsTool()
        {
            var tool = new FakeExecutableTool("my_exec", "Desc", null);
            _registry.RegisterExecutable(tool);

            var result = _registry.GetExecutableTool("my_exec");

            Assert.IsNotNull(result);
            Assert.AreEqual("my_exec", result.Name);
        }

        [Test]
        public void GetExecutableTool_UnregisteredName_ReturnsNull()
        {
            _registry.RegisterExecutable(new FakeExecutableTool("existing", "Desc", null));

            var result = _registry.GetExecutableTool("nonexistent");

            Assert.IsNull(result);
        }

        [Test]
        public void GetExecutableTool_EmptyRegistry_ReturnsNull()
        {
            var result = _registry.GetExecutableTool("anything");

            Assert.IsNull(result);
        }

        [Test]
        public void GetExecutableTool_PlainToolRegistered_ReturnsNull()
        {
            // Plain IMcpTool registered via Register() should not be returned by GetExecutableTool
            _registry.Register(new FakeMcpTool("plain_only", "Desc", null));

            var result = _registry.GetExecutableTool("plain_only");

            Assert.IsNull(result);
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

        private sealed class FakeExecutableTool : IExecutableMcpTool
        {
            public string Name { get; }
            public string Description { get; }
            public JObject InputSchema { get; }

            public FakeExecutableTool(string name, string description, JObject inputSchema)
            {
                Name = name;
                Description = description;
                InputSchema = inputSchema;
            }

            public Task<ToolResult> ExecuteAsync(JObject arguments, CancellationToken cancellationToken)
            {
                var content = new JArray
                {
                    new JObject
                    {
                        ["type"] = "text",
                        ["text"] = "fake result"
                    }
                };
                return Task.FromResult(new ToolResult(content));
            }
        }
    }
}

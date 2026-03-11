using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace Unichan.Editor.Protocol
{
    /// <summary>
    /// Defines the interface for an MCP tool.
    /// v0.1: metadata only (Name, Description, InputSchema).
    /// v0.2: will extend with IExecutableMcpTool adding ExecuteAsync.
    /// </summary>
    internal interface IMcpTool
    {
        string Name { get; }
        string Description { get; }
        JObject InputSchema { get; }
    }

    /// <summary>
    /// Manages registration and lookup of MCP tools.
    /// </summary>
    internal sealed class ToolRegistry
    {
        private readonly List<IMcpTool> _tools = new List<IMcpTool>();

        public void Register(IMcpTool tool)
        {
            _tools.Add(tool);
        }

        /// <summary>
        /// Returns a JArray of tool descriptors for the tools/list response.
        /// </summary>
        public JArray GetToolsList()
        {
            var array = new JArray();
            foreach (var tool in _tools)
            {
                var toolObj = new JObject
                {
                    ["name"] = tool.Name,
                    ["description"] = tool.Description,
                    ["inputSchema"] = tool.InputSchema?.DeepClone() ?? new JObject
                    {
                        ["type"] = "object"
                    }
                };
                array.Add(toolObj);
            }
            return array;
        }
    }
}

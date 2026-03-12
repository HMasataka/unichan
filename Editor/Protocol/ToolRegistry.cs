using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace Unichan.Editor.Protocol
{
    /// <summary>
    /// Defines the interface for an MCP tool.
    /// v0.1: metadata only (Name, Description, InputSchema).
    /// </summary>
    internal interface IMcpTool
    {
        string Name { get; }
        string Description { get; }
        JObject InputSchema { get; }
    }

    /// <summary>
    /// Extends IMcpTool with execution capability.
    /// Tools that can be invoked via tools/call implement this interface.
    /// </summary>
    internal interface IExecutableMcpTool : IMcpTool
    {
        Task<ToolResult> ExecuteAsync(JObject arguments, CancellationToken cancellationToken);
    }

    /// <summary>
    /// Represents the result of a tool execution.
    /// </summary>
    internal sealed class ToolResult
    {
        public JArray Content { get; }
        public bool IsError { get; }

        /// <summary>
        /// Indicates whether the client may retry the request.
        /// null means unspecified (v0.4 default for tool-level errors).
        /// Protocol-level errors (EditorStateGuard, Timeout, RateLimit) use CreateRetryableErrorResponse instead.
        /// </summary>
        public bool? Retryable { get; }

        public ToolResult(JArray content, bool isError = false)
        {
            Content = content;
            IsError = isError;
            Retryable = null;
        }
    }

    /// <summary>
    /// Manages registration and lookup of MCP tools.
    /// </summary>
    internal sealed class ToolRegistry
    {
        private readonly List<IMcpTool> _tools = new List<IMcpTool>();
        private readonly Dictionary<string, IExecutableMcpTool> _executableTools =
            new Dictionary<string, IExecutableMcpTool>();

        public void Register(IMcpTool tool)
        {
            _tools.Add(tool);
        }

        /// <summary>
        /// Registers an executable tool in both the tool list and the executable lookup.
        /// </summary>
        public void RegisterExecutable(IExecutableMcpTool tool)
        {
            _tools.Add(tool);
            _executableTools[tool.Name] = tool;
        }

        /// <summary>
        /// Returns the executable tool with the given name, or null if not found.
        /// </summary>
        public IExecutableMcpTool GetExecutableTool(string name)
        {
            _executableTools.TryGetValue(name, out var tool);
            return tool;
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

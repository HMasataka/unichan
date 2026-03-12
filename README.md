# Unichan — MCP Server for Unity

Unichan embeds a [Model Context Protocol (MCP)](https://modelcontextprotocol.io/) server directly inside the Unity Editor. It lets AI agents such as [Claude Code](https://claude.ai/claude-code) inspect and manipulate your Unity scene in real time — no external process required.

## Requirements

- Unity 2022.3 LTS or later
- [Newtonsoft.Json for Unity](https://docs.unity3d.com/Packages/com.unity.nuget.newtonsoft-json@3.0/manual/index.html) (installed automatically as a UPM dependency)

## Installation

Open the Unity Package Manager (`Window > Package Manager`), click the **+** button, choose **Add package from git URL**, and enter:

```
https://github.com/HMasataka/unichan.git
```

The package installs into your project and the MCP server starts automatically when the Editor launches (configurable).

## Configuration

Open **Edit > Project Settings > Unichan** to configure the server:

| Setting | Description | Default |
|---------|-------------|---------|
| Port | Port number the server listens on | 8090 |
| Auto Start | Start the server automatically when the Editor opens | true |
| Log Level | Console/file logging verbosity (Off / Error / Info / Verbose) | Info |

The settings panel also shows the current server status and provides buttons to start or stop the server without restarting Unity.

## Connecting an AI Agent

### Step 1: Obtain the authentication token

The server requires a Bearer token for every request. You can get it from the Project Settings UI:

1. Open **Edit > Project Settings > Unichan**
2. Click **Copy Auth Token** to copy the token to your clipboard

Alternatively, the token is stored in `<project root>/.unichan-auth`.

### Step 2: Add the MCP server to Claude Code

#### Streamable HTTP transport (MCP 2025-03-26, recommended)

```bash
claude mcp add --transport http unichan http://127.0.0.1:8090/mcp \
  --header "Authorization: Bearer <your-token>"
```

#### SSE transport (MCP 2024-11-05, legacy clients)

```bash
claude mcp add --transport sse unichan http://127.0.0.1:8090/sse \
  --header "Authorization: Bearer <your-token>"
```

Replace `<your-token>` with the token copied in Step 1. The `--header` flag is available in Claude Code 1.x and later.

> **Note:** Both transports listen on the same port simultaneously. Use whichever transport your client supports.

## Available Tools

The following 11 tools are registered in the MCP server and callable via `tools/call`.

### Scene Inspection

#### `get_hierarchy`

Returns the scene hierarchy as a nested JSON tree.

| Parameter | Type | Required | Description |
|-----------|------|----------|-------------|
| `depth` | integer | no | Maximum child traversal depth (default: 50, max: 100) |
| `offset` | integer | no | Number of root GameObjects to skip for pagination (default: 0) |
| `limit` | integer | no | Maximum number of root GameObjects to return (default: 1000, max: 5000) |
| `includeTag` | boolean | no | Include the Unity tag for each GameObject (default: false) |

#### `get_gameobject_info`

Returns detailed information about a single GameObject: transform, component list, and serialized fields.

| Parameter | Type | Required | Description |
|-----------|------|----------|-------------|
| `instanceId` | integer | yes | Instance ID obtained from `get_hierarchy` |

### GameObject Operations

All mutating operations are registered in the Unity Undo history and can be reversed with **Ctrl+Z / Cmd+Z**.

#### `create_gameobject`

Creates a new GameObject in the current scene.

| Parameter | Type | Required | Description |
|-----------|------|----------|-------------|
| `name` | string | no | Name for the new GameObject (default: `"New GameObject"`) |
| `parentInstanceId` | integer | no | Instance ID of the parent. Omit to create at scene root. |

#### `delete_gameobject`

Deletes a GameObject from the scene.

| Parameter | Type | Required | Description |
|-----------|------|----------|-------------|
| `instanceId` | integer | yes | Instance ID of the GameObject to delete |

#### `rename_gameobject`

Renames a GameObject.

| Parameter | Type | Required | Description |
|-----------|------|----------|-------------|
| `instanceId` | integer | yes | Instance ID of the GameObject to rename |
| `name` | string | yes | New name |

#### `reparent_gameobject`

Moves a GameObject to a new parent.

| Parameter | Type | Required | Description |
|-----------|------|----------|-------------|
| `instanceId` | integer | yes | Instance ID of the GameObject to move |
| `parentInstanceId` | integer | no | Instance ID of the new parent. Omit to move to scene root. |

#### `duplicate_gameobject`

Duplicates a GameObject including all of its children.

| Parameter | Type | Required | Description |
|-----------|------|----------|-------------|
| `instanceId` | integer | yes | Instance ID of the GameObject to duplicate |

### Component Operations

#### `add_component`

Adds a component to a GameObject by type name.

| Parameter | Type | Required | Description |
|-----------|------|----------|-------------|
| `instanceId` | integer | yes | Instance ID of the target GameObject |
| `componentType` | string | yes | Fully qualified or short type name (e.g. `"Rigidbody"`, `"UnityEngine.BoxCollider"`) |

#### `remove_component`

Removes a component from a GameObject by type name.

| Parameter | Type | Required | Description |
|-----------|------|----------|-------------|
| `instanceId` | integer | yes | Instance ID of the target GameObject |
| `componentType` | string | yes | Type name of the component to remove |

### Serialized Field Operations

#### `set_serialized_field`

Sets a serialized field on a Component. Supports `int`, `float`, `string`, `bool`, `enum`, `Vector2`, `Vector3`, `Vector4`, and `Color`.

| Parameter | Type | Required | Description |
|-----------|------|----------|-------------|
| `componentInstanceId` | integer | yes | Instance ID of the Component to modify |
| `fieldName` | string | yes | Serialized field name (e.g. `"m_Mass"`, `"speed"`) |
| `value` | any | yes | New value. Use `{x, y}` for Vector2, `{x, y, z}` for Vector3, `{r, g, b, a}` for Color. |

#### `get_serialized_field`

Reads the current value of a serialized field from a Component.

| Parameter | Type | Required | Description |
|-----------|------|----------|-------------|
| `componentInstanceId` | integer | yes | Instance ID of the Component to inspect |
| `fieldName` | string | yes | Serialized field name to read |

## License

MIT — see [LICENSE](LICENSE).

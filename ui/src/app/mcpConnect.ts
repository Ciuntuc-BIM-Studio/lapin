/**
 * Help → Connect an AI agent: the lines that connect an MCP client (Claude Code, Claude Desktop, Gemini CLI, any stdio
 * client) to the open Lapin through the bridge script bundled in the installed app (scripts/lapin-mcp.mjs, docs/mcp.md).
 * Pure text builders: the path of the script comes from the desktop shell (`mcp_script_path`).
 */

/** The path as the user's shell takes it: Windows' `\\?\` prefix (what Tauri's resource folder can carry) dropped. */
export const cleanPath = (path: string): string => path.replace(/^\\\\\?\\(?=[A-Za-z]:\\)/, '').replace(/^\\\\\?\\UNC\\/, '\\\\');

/** Whether a path is a Windows one (a drive letter or a share). */
export const isWindowsPath = (path: string): boolean => /^[A-Za-z]:[\\/]/.test(path) || path.startsWith('\\\\');

/**
 * The path as one shell argument, in double quotes: on Windows (cmd and PowerShell take `"…"` as it is, a path has no
 * quote in it); elsewhere with `\`, `"`, `$` and the backtick escaped, so a folder such as `Application Support` or one
 * with a quote in its name stays one argument.
 */
export function quotePath(path: string): string {
  const p = cleanPath(path);
  if (isWindowsPath(p)) return `"${p}"`;
  return `"${p.replace(/[\\"$`]/g, '\\$&')}"`;
}

/** Claude Code: `claude mcp add lapin -- node "<path>"`. */
export const claudeCodeCommand = (path: string): string => `claude mcp add lapin -- node ${quotePath(path)}`;

/**
 * OpenCode, and with it a local model (Ollama, LM Studio): `opencode mcp add lapin -- node "<path>" --profile small`. The command
 * (not a JSON file) because OpenCode's settings file has changed its shape between versions; the CLI writes the current one.
 * `--profile small` is the bridge's profile for small models (docs/plan-mcp-small-models.md).
 */
export const openCodeCommand = (path: string): string => `opencode mcp add lapin -- node ${quotePath(path)} --profile small`;

/** The `mcpServers` setting for Claude Desktop (claude_desktop_config.json), Gemini CLI (settings.json) and the clients that read the same shape; backslashes are escaped by JSON. */
export const mcpServersJson = (path: string): string =>
  JSON.stringify({ mcpServers: { lapin: { command: 'node', args: [cleanPath(path)] } } }, null, 2);

/** The Node.js major version the bridge needs (scripts/lapin-mcp.mjs). */
export const NODE_MIN_MAJOR = 22;

/** What the Node check found: no Node, a version that is old enough, or one that is too old (or not understood). */
export type NodeCheck = { state: 'missing' } | { state: 'ok' | 'old'; version: string };

/** The `major.minor.patch` of `node --version` output (`v22.3.1`, possibly with a line around it); null when it holds none. */
export function parseNodeVersion(output: string | null | undefined): { major: number; version: string } | null {
  const m = /v?(\d+)\.(\d+)\.(\d+)/.exec(output ?? '');
  return m ? { major: Number(m[1]), version: `${m[1]}.${m[2]}.${m[3]}` } : null;
}

/** The check from what `node --version` printed (null: it did not run, so Node is not installed). */
export function checkNode(output: string | null | undefined): NodeCheck {
  const v = parseNodeVersion(output);
  if (!v) return { state: 'missing' };
  return { state: v.major >= NODE_MIN_MAJOR ? 'ok' : 'old', version: v.version };
}

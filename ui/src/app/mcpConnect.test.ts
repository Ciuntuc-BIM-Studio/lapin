import { describe, expect, it } from 'vitest';
import { checkNode, parseNodeVersion, claudeCodeCommand, openCodeCommand, cleanPath, mcpServersJson, quotePath } from './mcpConnect';

const MAC = '/Applications/Lapin.app/Contents/Resources/resources/lapin-mcp.mjs';
const SUPPORT = '/Users/me/Library/Application Support/Lapin/resources/lapin-mcp.mjs';
const WIN = 'C:\\Program Files\\Lapin\\resources\\lapin-mcp.mjs';

describe('connecting an MCP client', () => {
  it('quotes a path so a space stays inside one argument', () => {
    expect(claudeCodeCommand(MAC)).toBe(`claude mcp add lapin -- node "${MAC}"`);
    expect(claudeCodeCommand(SUPPORT)).toBe(`claude mcp add lapin -- node "${SUPPORT}"`);
  });

  it('escapes what a POSIX shell reads inside double quotes', () => {
    expect(quotePath('/a/b "c"/$HOME/`x`/lapin-mcp.mjs')).toBe('"/a/b \\"c\\"/\\$HOME/\\`x\\`/lapin-mcp.mjs"');
  });

  it('keeps a Windows path as it is in the command (no escaping of backslashes) and drops the \\\\?\\ prefix', () => {
    expect(claudeCodeCommand(WIN)).toBe(`claude mcp add lapin -- node "${WIN}"`);
    expect(cleanPath(`\\\\?\\${WIN}`)).toBe(WIN);
    expect(cleanPath('\\\\?\\UNC\\server\\share\\lapin-mcp.mjs')).toBe('\\\\server\\share\\lapin-mcp.mjs');
    expect(quotePath(`\\\\?\\${WIN}`)).toBe(`"${WIN}"`);
  });

  it('writes the mcpServers JSON, backslashes escaped, that parses back to the path', () => {
    const json = mcpServersJson(WIN);
    expect(json).toContain('C:\\\\Program Files\\\\Lapin');
    expect(JSON.parse(json)).toEqual({ mcpServers: { lapin: { command: 'node', args: [WIN] } } });
    expect(JSON.parse(mcpServersJson(SUPPORT)).mcpServers.lapin.args[0]).toBe(SUPPORT);
  });
});

describe('the Node check', () => {
  it('reads node --version output', () => {
    expect(parseNodeVersion('v22.3.1\n')).toEqual({ major: 22, version: '22.3.1' });
    expect(parseNodeVersion('  v18.19.0  ')).toEqual({ major: 18, version: '18.19.0' });
    expect(parseNodeVersion('')).toBeNull();
    expect(parseNodeVersion('command not found')).toBeNull();
    expect(parseNodeVersion(null)).toBeNull();
  });

  it('accepts 22 and newer, warns on older, reports a missing Node', () => {
    expect(checkNode('v22.0.0')).toEqual({ state: 'ok', version: '22.0.0' });
    expect(checkNode('v24.1.0')).toEqual({ state: 'ok', version: '24.1.0' });
    expect(checkNode('v100.0.0')).toEqual({ state: 'ok', version: '100.0.0' });
    expect(checkNode('v21.7.3')).toEqual({ state: 'old', version: '21.7.3' });
    expect(checkNode('v8.0.0')).toEqual({ state: 'old', version: '8.0.0' });
    expect(checkNode(null)).toEqual({ state: 'missing' });
    expect(checkNode('nonsense')).toEqual({ state: 'missing' });
  });
});

describe('openCodeCommand', () => {
  it('adds the bridge to OpenCode with the small profile, the path quoted', () => {
    expect(openCodeCommand(MAC)).toBe(`opencode mcp add lapin -- node "${MAC}" --profile small`);
    expect(openCodeCommand(WIN)).toBe(`opencode mcp add lapin -- node "${WIN}" --profile small`);
    expect(openCodeCommand('/a/b "c"/lapin-mcp.mjs')).toBe('opencode mcp add lapin -- node "/a/b \\"c\\"/lapin-mcp.mjs" --profile small');
  });
});

import { afterEach, expect, it, vi } from "vitest";
import { SERVER_VERSION } from "../src/version.js";

afterEach(() => {
  vi.restoreAllMocks();
  vi.unstubAllGlobals();
  vi.doUnmock("../src/mcp/server.js");
});

// Run the entry point without attaching a transport or shutdown handlers to Vitest.
async function start(args: string[], isTTY = false) {
  vi.resetModules();
  const runStdio = vi.fn();
  vi.doMock("../src/mcp/server.js", () => ({
    createMcpServer: () => ({ server: {} }), runStdio, SERVER_VERSION,
  }));
  vi.stubGlobal("process", {
    ...process, argv: ["node", "index.js", ...args], stdin: { isTTY, once: vi.fn() }, on: vi.fn(),
    version: "v20.19.0", exitCode: undefined,
  });
  const stdout = vi.spyOn(console, "log").mockImplementation(() => {});
  const stderr = vi.spyOn(console, "error").mockImplementation(() => {});
  await import("../src/index.js");
  expect(process.exitCode ?? 0).toBe(0);
  return { stdout, stderr, runStdio };
}

it.each(["--help", "-h"])("%s shows setup help without waiting for a client", async (flag) => {
  const { stdout, runStdio } = await start([flag], true);
  expect(stdout).toHaveBeenCalledWith(expect.stringMatching(/Unity MCP.*AI app[^]*doctor[^]*https:.*INSTALL\.md/));
  expect(runStdio).not.toHaveBeenCalled();
});

it.each(["--version", "-v"])("%s prints the server version and exits", async (flag) => {
  const { stdout, runStdio } = await start([flag]);
  expect(stdout).toHaveBeenCalledWith(SERVER_VERSION);
  expect(runStdio).not.toHaveBeenCalled();
});

it.each([[], ["--stdio"], ["--client-option", "-v"], ["help"], ["doctro"]].map((args) => ({ args })))(
  "keeps stdout for MCP with client arguments $args", async ({ args }) => {
    const { stdout, stderr, runStdio } = await start(args);
    expect(runStdio).toHaveBeenCalledOnce();
    expect(stdout).not.toHaveBeenCalled();
    expect(stderr).not.toHaveBeenCalledWith(expect.stringContaining("doctor"));
  },
);

it("explains the wait on a terminal in one line on stderr", async () => {
  const { stdout, stderr, runStdio } = await start([], true);
  expect(runStdio).toHaveBeenCalledOnce();
  expect(stdout).not.toHaveBeenCalled();
  expect(stderr).toHaveBeenCalledOnce();
  expect(stderr).toHaveBeenCalledWith(expect.stringMatching(/^.*AI app.*waiting.*doctor.*$/i));
});

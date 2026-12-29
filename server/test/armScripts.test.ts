import { spawnSync } from "node:child_process";
import fs from "node:fs";
import os from "node:os";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { afterEach, beforeEach, describe, expect, it } from "vitest";

// tools/arm-vrc-upload.bat and disarm-vrc-upload.bat, on a folder of their own: LOCALAPPDATA
// and UNITY_MCP_ARM_FILE never point to the real permission here.
const tools = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "../../tools");

describe.runIf(process.platform === "win32")("the arm and disarm scripts", () => {
  let dir: string;
  beforeEach(() => {
    dir = fs.mkdtempSync(path.join(os.tmpdir(), "umcp-arm-"));
  });
  afterEach(() => fs.rmSync(dir, { recursive: true, force: true }));

  const run = (name: string, armFile?: string) => {
    const env: NodeJS.ProcessEnv = { ...process.env, LOCALAPPDATA: dir };
    delete env.UNITY_MCP_ARM_FILE;
    if (armFile !== undefined) env.UNITY_MCP_ARM_FILE = armFile;
    return spawnSync("cmd.exe", ["/d", "/c", path.join(tools, name)], { env, input: "\r\n", encoding: "utf8", windowsHide: true });
  };

  it.each([
    ["no variable", undefined],
    ["an absolute path", "own\\press.arm"],
    ["a folder with brackets and an ampersand", "own (x86) & [1]\\press it.arm"],
    ["a relative path, which does not count", "press.arm"],
  ])("arm and disarm with %s", (_, name) => {
    const own = name?.includes("\\") ? path.join(dir, name) : undefined;
    const file = own ?? path.join(dir, "UnityMCP", "arm", "vrc-upload.arm");
    const armed = run("arm-vrc-upload.bat", own ?? name);
    expect(armed.stdout + armed.stderr).toContain("ARMED (one-shot)");
    expect(armed.status).toBe(0);
    expect(fs.existsSync(file)).toBe(true);
    const disarmed = run("disarm-vrc-upload.bat", own ?? name);
    expect(disarmed.stdout + disarmed.stderr).toContain("DISARMED");
    expect(fs.existsSync(file)).toBe(false);
    expect(run("disarm-vrc-upload.bat", own ?? name).stdout).toContain("already disarmed");
  });

  it.each(["press.arm", "own (x86) & [1]\\press.arm"])("say it when the file stays as it was: %s", (name) => {
    const file = path.join(dir, name);
    fs.mkdirSync(file, { recursive: true }); // neither written nor deleted
    const armed = run("arm-vrc-upload.bat", file);
    expect(armed.stdout).toContain("NOT armed");
    expect(armed.status).toBe(1);
    const disarmed = run("disarm-vrc-upload.bat", file);
    expect(disarmed.stdout).toContain("STILL ARMED");
    expect(disarmed.status).toBe(1);
  });
});

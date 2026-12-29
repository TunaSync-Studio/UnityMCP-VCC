import { expect, it, vi } from "vitest";
import { clickNativeDialogButton, describeNativeDialogs, unityProcesses } from "../src/vcc.js";
import { unreachableEditors } from "../src/openEditors.js";

vi.mock("node:child_process", async (original) => ({
  ...await original<typeof import("node:child_process")>(),
  execFile: () => { throw Object.assign(new Error("spawn EPERM"), { code: "EPERM" }); },
}));

it("a refused process launch leaves editor state unknown and diagnostics usable", async () => {
  await expect(unityProcesses()).resolves.toBeNull();
  await expect(unreachableEditors()).resolves.toBeNull();
  await expect(describeNativeDialogs(999)).resolves.toBeNull();
});

it.runIf(process.platform === "win32")("never reports a click when Windows blocks the helper", async () => {
  await expect(clickNativeDialogButton(999, "Unity", "OK")).resolves.toMatchObject({
    clicked: false, reason: "dialog click helper failed",
  });
});

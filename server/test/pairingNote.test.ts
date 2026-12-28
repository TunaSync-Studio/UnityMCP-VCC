// npx updates the server, VCC does not update the Unity package: the tools have to say so.
import * as fs from "node:fs";
import * as os from "node:os";
import * as path from "node:path";
import { describe, expect, it } from "vitest";
import { packageOnDisk, pairingNote } from "../src/version.js";

describe("pairingNote", () => {
  it("is silent for the same release and for versions it cannot read", () => {
    expect(pairingNote("2.7.0", "2.7.0")).toBeNull();
    for (const v of [undefined, null, "", "2.0.0-mock", "unknown"]) {
      expect(pairingNote(v, "2.7.0")).toBeNull();
    }
  });

  it("asks for the package when that is older", () => {
    for (const v of ["2.6.10", "2.6.9", "1.9.9"]) {
      const note = pairingNote(v, "2.7.0");
      expect(note).toContain(`Unity package ${v}`);
      expect(note).toContain("VCC");
    }
  });

  it("compares numbers, not letters", () => {
    expect(pairingNote("2.6.9", "2.6.10")).toContain("VCC");
    expect(pairingNote("2.10.0", "2.9.9")).toContain("npx");
  });

  it("asks for a restart of the client when the server is older", () => {
    const note = pairingNote("2.7.1", "2.7.0");
    expect(note).toContain("restart of the AI client");
    expect(note).not.toContain("VCC");
  });

  it("asks for a click on the window when the update is there and Unity has not taken it in", () => {
    const note = pairingNote("2.6.10", "2.7.0", "2.7.0");
    expect(note).toMatch(/2\.7\.0 is in the project already.*still runs 2\.6\.10.*AssetDatabase\.Refresh/);
    expect(note).not.toContain("VCC");
    expect(pairingNote("2.6.10", "2.7.0", "2.6.10")).toContain("VCC");
    expect(pairingNote("2.7.0", "2.7.0", "2.7.0")).toBeNull();
  });

  it("reads the version that the package manager has put into the project", () => {
    const project = fs.mkdtempSync(path.join(os.tmpdir(), "umcp-pairing-"));
    try {
      expect(packageOnDisk(project)).toBeNull();
      const folder = path.join(project, "Packages", "com.tunasync.unity-mcp");
      fs.mkdirSync(folder, { recursive: true });
      fs.writeFileSync(path.join(folder, "package.json"), '{"version": "2.7.0"}');
      expect(packageOnDisk(project)).toBe("2.7.0");
      expect(packageOnDisk(undefined)).toBeNull();
    } finally {
      fs.rmSync(project, { recursive: true, force: true });
    }
  });
});

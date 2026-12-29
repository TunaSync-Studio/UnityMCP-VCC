// npx and VCC can resolve different versions.
import * as fs from "node:fs";
import * as os from "node:os";
import * as path from "node:path";
import { describe, expect, it } from "vitest";
import { packageOnDisk, pairingNote } from "../src/version.js";
import { CAPTURE_POSITION_FEATURE, pluginUpdateRequiredResult } from "../src/pluginFeatures.js";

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
      expect(note).toMatch(/reload.*unity_health_check.*still older.*VCC/);
      expect(note).not.toContain("tunasync-unity-mcp@");
    }
  });

  it("explains how to update each kind of install without assuming an upload is blocked", () => {
    const error = pluginUpdateRequiredResult(null, CAPTURE_POSITION_FEATURE).content[0]!;
    expect(error.type).toBe("text");
    for (const note of [pairingNote("2.7.0", "2.7.1"), error.type === "text" ? error.text : ""]) {
      expect(note).toMatch(/VCC.*Manage Project.*ALCOM/);
      expect(note).toMatch(/Git URL.*Package Manager.*Update/);
      expect(note).toMatch(/file:.*linked package folder/);
      expect(note).not.toMatch(/real uploads are refused/);
    }
  });

  it("compares numbers, not letters", () => {
    expect(pairingNote("2.6.9", "2.6.10")).toContain("VCC");
    expect(pairingNote("2.10.0", "2.9.9")).toContain("npx");
  });

  it("rechecks an older server before recommending a matching published npx version", () => {
    const note = pairingNote("2.7.1", "2.7.0");
    expect(note).toMatch(/Restart the AI client.*reload.*unity_health_check.*npx.*still.*published/);
    expect(note).toContain("existing npx package argument");
    expect(note).toContain("tunasync-unity-mcp@2.7.1");
    expect(note).toMatch(/Update this pin.*source build.*rebuild/);
    expect(note).not.toContain("VCC");
    const reloading = pairingNote("2.7.1", "2.7.0", "2.7.2");
    expect(reloading).toContain("compile_idle");
    expect(reloading).not.toContain("tunasync-unity-mcp@");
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

import { describe, expect, it } from "vitest";
import {
  fnv1a32,
  normalizeProjectPath,
  preferredPort,
  registryFileName,
} from "../src/protocol.js";

// Server and plugin find each other through these values: both sides must
// compute the same ones. ProtocolVectorsTests.cs has the same table.
describe("path hash shared with the plugin", () => {
  it.each([
    ["C:\\Projects\\My Avatar\\", "c:/projects/my avatar", 47723, "aed3a597.json"],
    ["D:/VRChat/プロジェクト Ａ", "d:/vrchat/プロジェクト ａ", 47706, "fcf59106.json"],
    ["/Users/dev/World", "/users/dev/world", 47745, "944ebb6d.json"],
  ])("%s", (projectPath, normalized, port, file) => {
    expect(normalizeProjectPath(projectPath)).toBe(normalized);
    expect(preferredPort(projectPath)).toBe(port);
    expect(registryFileName(projectPath)).toBe(file);
  });

  it("is FNV-1a (published test vectors)", () => {
    expect([fnv1a32(""), fnv1a32("a"), fnv1a32("foobar")]).toEqual([0x811c9dc5, 0xe40c292c, 0xbf9cf968]);
  });
});

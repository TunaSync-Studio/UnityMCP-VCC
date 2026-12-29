// Cross-language contract: the server submits a real vrc_upload only to a
// plugin whose welcome advertises ARM_CLAIM_FEATURE, so the Unity plugin must
// advertise that exact string. Unity is not available in CI, so this reads
// the plugin source; the EditMode test UploadArmClaimTests checks the
// compiled welcome.
import * as fs from "node:fs";
import * as path from "node:path";
import { fileURLToPath } from "node:url";
import { describe, expect, it } from "vitest";
import {
  ARM_CLAIM_FEATURE,
  CAPTURE_POSITION_FEATURE,
  EVAL_ARGS_FEATURE,
  SCENE_BOUNDS_FEATURE,
  UPLOAD_VERIFIED_FEATURE,
  WORLD_AI_USAGE_FEATURE,
} from "../src/pluginFeatures.js";

const here = path.dirname(fileURLToPath(import.meta.url));
const pluginEditor = path.resolve(here, "../../package/com.tunasync.unity-mcp/Editor");

function buildFeaturesBody(): string {
  const src = fs.readFileSync(path.join(pluginEditor, "Handlers/SysHandlers.cs"), "utf8");
  const start = src.indexOf("string[] BuildFeatures()");
  expect(start).toBeGreaterThan(-1);
  const end = src.indexOf("return features.ToArray();", start);
  expect(end).toBeGreaterThan(start);
  return src.slice(start, end);
}

describe("server/plugin feature contract", () => {
  it("the plugin advertises the features the server requires", () => {
    const body = buildFeaturesBody();
    expect(ARM_CLAIM_FEATURE).toBe("vrcUploadArmClaim");
    expect(WORLD_AI_USAGE_FEATURE).toBe("vrcWorldAiUsage");
    expect(UPLOAD_VERIFIED_FEATURE).toBe("vrcUploadVerified");
    // Listed unconditionally - not behind an #if that could compile it out.
    const unconditional = body.slice(0, body.search(/^#if /m) === -1 ? undefined : body.search(/^#if /m));
    for (const feature of [
      ARM_CLAIM_FEATURE,
      WORLD_AI_USAGE_FEATURE,
      UPLOAD_VERIFIED_FEATURE,
      EVAL_ARGS_FEATURE,
      CAPTURE_POSITION_FEATURE,
      SCENE_BOUNDS_FEATURE,
    ]) {
      expect(unconditional).toContain(`"${feature}"`);
    }
  });

  it("the package leaves its tests out in a project without Unity's Test Framework", () => {
    const file = "../Tests/Editor/TunaSync.UnityMCP.Editor.Tests.asmdef";
    const asmdef = JSON.parse(fs.readFileSync(path.join(pluginEditor, file), "utf8")) as {
      defineConstraints: string[];
      versionDefines: Array<{ name: string; define: string }>;
    };
    const known = asmdef.versionDefines.find((v) => v.name === "com.unity.test-framework");
    expect(known?.define).toBe("MCP_TEST_FRAMEWORK");
    expect(asmdef.defineConstraints).toContain("MCP_TEST_FRAMEWORK");
  });

  it("both sides know the same AI usage choices and length limit", () => {
    const plugin = fs.readFileSync(path.join(pluginEditor, "Handlers/WorldAiUsage.cs"), "utf8");
    const tools = fs.readFileSync(path.resolve(here, "../src/mcp/tools.ts"), "utf8");
    expect(plugin).toContain('Names = { "assets", "code", "other", None }');
    expect(tools).toContain('z.enum(["assets", "code", "other", "none"])');
    expect(plugin).toContain("MaxDetailsLength = 512");
    expect(tools).toMatch(/ai_usage_details: z\s*\.string\(\)\s*\.max\(512\)/);
  });

  it("everything that can refuse an upload beforehand runs before the permission is claimed", () => {
    const src = fs.readFileSync(path.join(pluginEditor, "Handlers/VrcHandlers.cs"), "utf8");
    const realUpload = src.indexOf("private async Task<JObject> RealUpload(");
    const claim = src.indexOf("permission.Claim(", realUpload);
    for (const check of [
      "CountPipelineManagers()",
      "WorldAiUsage.ExistingWorldRefusal(",
      "NewPrivateWorldData(dataType, objectName, thumbnailPath, aiUsage)",
      "File.Exists(thumbnailPath)",
      "?? OtherThanPermitted(subject, Subject(ctx.Params, target, content));",
      "string notReady = ScriptsRefusal();",
      "WorldRefusals(descriptor) : AvatarBuildErrors.Of(content)",
      "WorldBuilderRefusal(builder) ?? SdkListRefusal(builder, descriptor)",
      "McpEditorInfo.ThrowIfDisabled();",
    ]) {
      const at = src.indexOf(check, realUpload);
      expect(at, check).toBeGreaterThan(realUpload);
      expect(at, check).toBeLessThan(claim);
    }
  });

  it("the plugin's vrc.upload claims the permission once the builder is ready, before any change", () => {
    const src = fs.readFileSync(path.join(pluginEditor, "Handlers/VrcHandlers.cs"), "utf8");
    // Exactly one call site, inside RealUpload.
    const calls = src.split("permission.Claim(").length - 1;
    expect(calls).toBe(1);
    const realUpload = src.indexOf("private async Task<JObject> RealUpload(");
    const builder = src.indexOf("await PollForBuilder(", realUpload);
    const claim = src.indexOf("permission.Claim(", realUpload);
    const pin = src.indexOf('"blueprintId", blueprintId', realUpload);
    const invoke = src.indexOf("bau.Invoke(builder, args)", realUpload);
    expect(realUpload).toBeGreaterThan(-1);
    expect(builder).toBeGreaterThan(realUpload);
    expect(claim).toBeGreaterThan(builder); // setup failures before it leave it good
    expect(pin).toBeGreaterThan(claim); // nothing is changed before the claim
    expect(invoke).toBeGreaterThan(pin);
    // SDK types are looked up before the claim (a missing one leaves it good).
    expect(src.indexOf("content data type not found", realUpload)).toBeLessThan(claim);
    expect(src.indexOf("PickBuildAndUpload(iface, dataType)", realUpload)).toBeLessThan(claim);
    // Run refuses a call without a permission (read-only) before RealUpload.
    const runPreCheck = src.indexOf("UploadPermission.Find(");
    expect(runPreCheck).toBeGreaterThan(-1);
    expect(runPreCheck).toBeLessThan(src.indexOf("await RealUpload("));
  });

  it("the switch and the ticket are the person's: no MCP method turns the chat on", () => {
    const permission = fs.readFileSync(path.join(pluginEditor, "UploadPermission.cs"), "utf8");
    expect(permission).toContain("UploadArmClaim.TryClaim(");
    for (const dir of ["Core", "Handlers"]) {
      for (const file of fs.readdirSync(path.join(pluginEditor, dir))) {
        if (!file.endsWith(".cs")) continue;
        const src = fs.readFileSync(path.join(pluginEditor, dir, file), "utf8");
        expect(src, file).not.toMatch(/(SwitchOn|ArmUpload)HumanOnly\(/);
      }
    }
  });

  it("server and Unity package carry the same version everywhere", () => {
    const root = path.resolve(here, "../..");
    const read = (rel: string): string => fs.readFileSync(path.join(root, rel), "utf8");
    const serverPkg = (JSON.parse(read("server/package.json")) as { version: string }).version;
    const lock = JSON.parse(read("server/package-lock.json")) as {
      version: string;
      packages: Record<string, { version?: string }>;
    };
    const versionTs = /SERVER_VERSION = "([^"]+)"/.exec(read("server/src/version.ts"))?.[1];
    const pluginPkg = (
      JSON.parse(read("package/com.tunasync.unity-mcp/package.json")) as { version: string }
    ).version;
    const pluginConst = /PluginVersion = "([^"]+)"/.exec(
      read("package/com.tunasync.unity-mcp/Editor/Bootstrap.cs"),
    )?.[1];
    const all = [serverPkg, lock.version, lock.packages[""]?.version, versionTs, pluginPkg, pluginConst];
    expect(new Set(all).size, JSON.stringify(all)).toBe(1);
  });
});

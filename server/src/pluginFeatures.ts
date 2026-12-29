// What the connected plugin can do (welcome.features). npx can update this server
// while the Unity package stays where it is, so whatever an older
// plugin would ignore without a word is checked here before it is sent.

import type { CallToolResult } from "@modelcontextprotocol/sdk/types.js";
import type { WelcomePayload } from "./protocol.js";
import { PACKAGE_UPDATE_HELP, SERVER_VERSION, packageOnDisk, reloadNote, serverIdentity } from "./version.js";

/**
 * vrc.upload checks and uses up a person's permission itself. The server never
 * looks at it, so it must not submit a real upload to a plugin without this:
 * <= 2.6.6 would upload without one, 2.6.7-2.6.8 would refuse it.
 */
export const ARM_CLAIM_FEATURE = "vrcUploadArmClaim";
/** vrc.upload knows aiUsage. */
export const WORLD_AI_USAGE_FEATURE = "vrcWorldAiUsage";
/**
 * vrc.upload refuses to choose between several avatars and reads the record
 * back before it reports success (2.7.0+).
 */
export const UPLOAD_VERIFIED_FEATURE = "vrcUploadVerified";
/**
 * eval.run hands args to the code and lets it await (2.7.0+). For a plugin without
 * it, args are written into the code where that is possible.
 */
export const EVAL_ARGS_FEATURE = "evalArgs";
/** camera.capture knows position, lookAt and fov. */
export const CAPTURE_POSITION_FEATURE = "capturePosition";
/** scene.query knows bounds. */
export const SCENE_BOUNDS_FEATURE = "sceneBounds";

/** What a plugin without the feature would do. */
const WITHOUT = {
  [ARM_CLAIM_FEATURE]:
    "it does not check by itself whether a person has permitted a real upload " +
    "(dry_run:true still works)",
  [WORLD_AI_USAGE_FEATURE]: "it would ignore ai_usage",
  [UPLOAD_VERIFIED_FEATURE]:
    "it takes the first of several avatars without asking and can report a failed " +
    "upload as done, so this server sends it no real upload (dry_run:true still works)",
  [EVAL_ARGS_FEATURE]:
    "it hands no args to a class of your own and runs no recipe that waits for " +
    "something (other code and recipes work)",
  [CAPTURE_POSITION_FEATURE]: "it would ignore position and take another picture",
  [SCENE_BOUNDS_FEATURE]: "it would ignore bounds (without it, scene_query still works)",
} as const;

export type RequiredFeature = keyof typeof WITHOUT;

export function hasFeature(welcome: WelcomePayload | null, feature: string): boolean {
  return Array.isArray(welcome?.features) && welcome.features.includes(feature);
}

/**
 * Refusal for a call to a plugin that lacks a feature it needs. Nothing was sent.
 */
export function pluginUpdateRequiredResult(
  welcome: WelcomePayload | null,
  feature: RequiredFeature,
): CallToolResult {
  const version = welcome?.plugin?.version;
  const pluginVersion = typeof version === "string" ? version : null;
  const reload = reloadNote(pluginVersion, packageOnDisk(welcome?.unity?.projectPath));
  const message =
    `The connected Unity plugin (com.tunasync.unity-mcp ${pluginVersion ?? "unknown version"}) ` +
    `does not advertise the "${feature}" feature: ${WITHOUT[feature]}. ` +
    (reload !== null
      ? `${reload} Then retry. `
      : `Ask the user to update TunaSync Unity MCP to match this server (${SERVER_VERSION}). ` +
        PACKAGE_UPDATE_HELP + " Wait for Unity to reload, then retry. ") +
    (feature.startsWith("vrc")
      ? "Nothing was submitted, and no permission was used up."
      : "Nothing was done.");
  return {
    content: [
      { type: "text", text: `[PLUGIN_UPDATE_REQUIRED] ${message}` },
      {
        type: "text",
        text: JSON.stringify(
          {
            error: {
              code: "PLUGIN_UPDATE_REQUIRED",
              message,
              retryable: false,
              detail: { pluginVersion, requiredFeature: feature },
            },
            server: serverIdentity(),
          },
          null,
          2,
        ),
      },
    ],
    isError: true,
  };
}

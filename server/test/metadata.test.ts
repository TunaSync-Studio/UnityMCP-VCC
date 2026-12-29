import * as fs from "node:fs";
import * as os from "node:os";
import * as path from "node:path";
import { describe, expect, it } from "vitest";
import { Client } from "@modelcontextprotocol/sdk/client/index.js";
import { InMemoryTransport } from "@modelcontextprotocol/sdk/inMemory.js";
import { CallToolResultSchema, type ToolAnnotations } from "@modelcontextprotocol/sdk/types.js";
import type { Config } from "../src/config.js";
import { editorScan } from "../src/openEditors.js";
import { createMcpServer, SERVER_INSTRUCTIONS } from "../src/mcp/server.js";
import { RecipeLibrary } from "../src/recipes.js";
import { ProjectPool } from "../src/unity/pool.js";

const RO = { readOnlyHint: true, destructiveHint: false, openWorldHint: false };
const WRITE = { readOnlyHint: false, destructiveHint: false, openWorldHint: false };
const DESTRUCTIVE = { readOnlyHint: false, destructiveHint: true, openWorldHint: false };
const PUBLIC = { readOnlyHint: false, destructiveHint: true, openWorldHint: true };

const EXPECTED_ANNOTATIONS: Record<string, ToolAnnotations> = {
  execute_editor_command: PUBLIC,
  unity_health_check: WRITE,
  get_editor_state: RO,
  scene_query: RO,
  camera_capture: DESTRUCTIVE,
  ndmf_bake_run: WRITE,
  vrc_upload: PUBLIC,
  vrc_avatar_audit: RO,
  find_recipe: RO,
  get_logs: DESTRUCTIVE,
  session_lease: WRITE,
  job_status: RO,
  job_cancel: DESTRUCTIVE,
  vcc_project: RO,
  vpm_manage: DESTRUCTIVE,
  unity_editor: DESTRUCTIVE,
  native_dialog: PUBLIC,
  asset_import: DESTRUCTIVE,
  vrc_menu: RO,
};

editorScan.processes = async () => []; // not the editors that are open on this PC

describe("MCP metadata", () => {
  it("advertises self-contained server instructions and explicit annotations for all tools", async () => {
    const tmp = fs.mkdtempSync(path.join(os.tmpdir(), "unitymcp-metadata-"));
    const cfg: Config = { projectSelector: undefined, registryDir: tmp, defaultTimeoutMs: 5000 };
    const pool = new ProjectPool(cfg);
    const recipes = new RecipeLibrary(path.join(tmp, "no-recipes"));
    const server = createMcpServer({ pool, cfg, recipes });
    const client = new Client({ name: "metadata-test", version: "0.0.0" });
    const [clientTransport, serverTransport] = InMemoryTransport.createLinkedPair();

    try {
      await Promise.all([server.connect(serverTransport), client.connect(clientTransport)]);
      expect(client.getInstructions()).toBe(SERVER_INSTRUCTIONS);
      expect(SERVER_INSTRUCTIONS.split("\n\n", 1)[0]?.length).toBeLessThanOrEqual(512);

      const listed = await client.listTools();
      const actual = Object.fromEntries(listed.tools.map((t) => [t.name, t.annotations]));
      expect(listed.tools).toHaveLength(19);
      expect(actual).toEqual(EXPECTED_ANNOTATIONS);
      const help = listed.tools.find((t) => t.name === "execute_editor_command")?.description;
      expect(help).not.toContain("Each call is one step of Undo");
      expect(help).toContain("Undo.DestroyObjectImmediate");
      const find = listed.tools.find((t) => t.name === "find_recipe")?.description;
      expect(find).toMatch(/notes.*only entries containing C#.*execute_editor_command/i);
      expect(help).toMatch(/C# recipe.*notes cannot run/i);
      // The client receives these descriptions on every connection.
      expect(find?.length).toBeLessThanOrEqual(379);
      expect(help?.length).toBeLessThanOrEqual(1025);

      // The protocol makes `arguments` optional.
      const health = await client.request(
        { method: "tools/call", params: { name: "unity_health_check" } },
        CallToolResultSchema,
      );
      expect(JSON.stringify(health)).toContain("no_unity");
    } finally {
      await client.close().catch(() => undefined);
      await server.close().catch(() => undefined);
      pool.disposeAll();
      fs.rmSync(tmp, { recursive: true, force: true });
    }
  });
});

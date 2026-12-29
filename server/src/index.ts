// Entry point. Builds config, starts the stdio MCP server, and connects to
// Unity lazily on the first tool call - the MCP server must come up even when
// no Unity Editor is running. stdout is the MCP channel; all logging goes to
// stderr (console.error) only.

import { config } from "./config.js";
import { RecipeLibrary } from "./recipes.js";
import { ProjectPool } from "./unity/pool.js";
import { createMcpServer, runStdio, SERVER_VERSION } from "./mcp/server.js";
import { nodeWarning, runDoctorCli } from "./doctor.js";
import { maskText, STREAM_DISABLED } from "./streamMode.js";

function log(message: string, error?: unknown): void {
  const stream = config.stream ?? STREAM_DISABLED;
  const detail = error === undefined || stream.enabled ? "" : `: ${String(error)}`;
  console.error(maskText(`[unity-mcp] ${message}${detail}`, stream));
}

async function main(): Promise<void> {
  if (process.argv[2] === "doctor") {
    process.exitCode = await runDoctorCli(process.argv.slice(3));
    return;
  }

  // Clients can pass their own arguments. Only these standalone flags exit.
  const flag = process.argv.length === 3 ? process.argv[2] : undefined;
  if (flag === "--help" || flag === "-h") {
    console.log(
      "TunaSync Unity MCP connects an AI app to the Unity Editor.\n" +
      "Run npx -y tunasync-unity-mcp doctor to check your setup.\n" +
      "https://github.com/TunaSync-Studio/UnityMCP-VCC/blob/main/docs/INSTALL.md",
    );
    return;
  }
  if (flag === "--version" || flag === "-v") {
    console.log(SERVER_VERSION);
    return;
  }

  const warning = nodeWarning(process.version);
  if (warning) log(warning);

  const pool = new ProjectPool(config);
  const recipes = new RecipeLibrary(config.recipesDir);
  const server = createMcpServer({ pool, cfg: config, recipes });

  function shutdown(code: number): void {
    try {
      pool.disposeAll();
    } catch (err) {
      log("dispose failed", err);
    }
    process.exit(code);
  }

  server.server.onclose = () => {
    log("transport closed, shutting down");
    shutdown(0);
  };
  // MCP stdio shutdown starts with the host closing our stdin. The SDK
  // transport only listens for data/error, so without this the live Unity
  // socket kept an orphaned server (and its write lease) alive - and on
  // Windows there is no SIGTERM to fall back on.
  process.stdin.once("end", () => {
    log("stdin closed, shutting down");
    shutdown(0);
  });
  process.on("SIGINT", () => shutdown(0));
  process.on("SIGTERM", () => shutdown(0));

  await runStdio(server);
  if (process.stdin.isTTY) {
    log("An AI app normally starts this program. Waiting for it to connect. Run with doctor to check your setup.");
    return;
  }
  const details = config.stream?.enabled
    ? "streaming mode"
    : `registry: ${config.registryDir}` +
      (config.projectSelector !== undefined ? `, project: ${config.projectSelector}` : "");
  log(`v${SERVER_VERSION} on stdio (${details})`);
}

main().catch((err: unknown) => {
  log("fatal", err);
  process.exitCode = 1;
});

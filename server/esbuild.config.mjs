// Build script:
// 1. bundles src/index.ts into a single self-contained build/index.js with a
//    shebang (the package bin entry),
// 2. writes build/THIRD_PARTY_LICENSES.txt for the packages esbuild actually
//    put into that bundle,
// 3. copies <repo>/recipes -> server/recipes for npm packaging, excluding
//    field/, _quarantine/ and _report.md, and regenerates a filtered
//    _index.json for the copied set.
// Kept as a config file (not an inline npm script) because the banner does
// not survive cmd.exe quoting on Windows.
import { build } from "esbuild";
import * as fs from "node:fs";
import { isBuiltin } from "node:module";
import * as path from "node:path";
import { fileURLToPath } from "node:url";

const serverDir = path.dirname(fileURLToPath(import.meta.url));

const { metafile } = await build({
  entryPoints: ["src/index.ts"],
  bundle: true,
  platform: "node",
  format: "esm",
  target: "node20",
  outfile: "build/index.js",
  // No externals: everything except node builtins is bundled into the one file.
  external: [],
  metafile: true,
  // F-13: stamp the bundle so a running server can prove WHICH build it is
  // (three same-day "tested a stale server" incidents were only caught by
  // comparing process start time against the bundle mtime by hand).
  define: {
    __UNITY_MCP_BUILD_TS__: JSON.stringify(new Date().toISOString()),
  },
  banner: {
    // Shebang first (bin entry), then a require shim for transitive CJS deps.
    js: "#!/usr/bin/env node\nimport { createRequire as __unityMcpCreateRequire } from 'node:module'; const require = __unityMcpCreateRequire(import.meta.url);",
  },
  logLevel: "info",
});

const bundled = metafile.outputs["build/index.js"];
assertSelfContained(bundled);
writeThirdPartyLicenses(bundled);
copyRecipes();

// The bundled packages are devDependencies: npx installs this package and
// nothing else. An import that is not a node builtin would therefore only
// fail on a user's machine - fail the build instead.
function assertSelfContained(output) {
  const foreign = output.imports.filter((i) => i.external && !isBuiltin(i.path)).map((i) => i.path);
  if (foreign.length > 0) {
    throw new Error(`[build] the bundle still imports packages users do not get: ${foreign.join(", ")}`);
  }
}

// The bundle contains MIT/ISC/BSD code whose licences ask for the notice to
// travel with every copy. Generated from the bundle's real contents, so a new
// transitive package cannot be forgotten; one without a licence file stops
// the build until somebody looks at it.
function writeThirdPartyLicenses(output) {
  const dirs = new Map();
  for (const input of Object.keys(output.inputs)) {
    const m = /^(.*node_modules\/(?:@[^/]+\/)?[^/]+)\//.exec(input);
    if (m) dirs.set(m[1], JSON.parse(fs.readFileSync(path.join(serverDir, m[1], "package.json"), "utf8")));
  }
  const sections = [...dirs]
    .sort(([, a], [, b]) => (a.name < b.name ? -1 : a.name > b.name ? 1 : 0))
    .map(([dir, pkg]) => {
      const file = fs.readdirSync(path.join(serverDir, dir)).find((f) => /^(licen[cs]e|copying)/i.test(f));
      if (file === undefined) {
        throw new Error(`[build] bundled package ${pkg.name}@${pkg.version} has no licence file`);
      }
      const text = fs.readFileSync(path.join(serverDir, dir, file), "utf8").replaceAll("\r\n", "\n").trim();
      return `${"=".repeat(78)}\n${pkg.name} ${pkg.version} (${pkg.license})\n${"=".repeat(78)}\n\n${text}\n`;
    });
  fs.writeFileSync(
    path.join(serverDir, "build", "THIRD_PARTY_LICENSES.txt"),
    "build/index.js contains code from the packages below. Each one is used under\n" +
      "its own licence, reproduced here in full.\n\n" +
      sections.join("\n"),
    "utf8",
  );
  console.error(`[build] third-party licences: ${sections.length} bundled packages`);
}

function copyRecipes() {
  const srcRecipes = path.resolve(serverDir, "..", "recipes");
  const dstRecipes = path.resolve(serverDir, "recipes");
  const srcIndex = path.join(srcRecipes, "_index.json");

  // Internal working sets and owner-specific world automation are not shipped.
  const EXCLUDED_TOP_DIRS = new Set(
    (process.env.UNITY_MCP_EXCLUDE_RECIPE_DIRS ?? "field,_quarantine")
      .split(",")
      .map((s) => s.trim())
      .filter(Boolean),
  );
  const EXCLUDED_FILES = new Set(["_report.md"]);

  if (!fs.existsSync(srcIndex)) {
    console.error(`[build] recipes source index not found at ${srcIndex}; skipping recipes copy`);
    return;
  }

  // SMB/NAS directory enumeration can briefly lag behind deletes and return
  // ENOTEMPTY even though every visible child was removed. Node only retries
  // recursive rm when maxRetries is explicit; keep the retry finite.
  fs.rmSync(dstRecipes, {
    recursive: true,
    force: true,
    maxRetries: 10,
    retryDelay: 250,
  });
  fs.cpSync(srcRecipes, dstRecipes, {
    recursive: true,
    filter: (src) => {
      const rel = path.relative(srcRecipes, src);
      if (rel === "") return true;
      const parts = rel.split(path.sep);
      if (EXCLUDED_TOP_DIRS.has(parts[0])) return false;
      if (EXCLUDED_FILES.has(parts[parts.length - 1])) return false;
      return true;
    },
  });

  // Regenerate the index restricted to entries whose files were copied.
  const rawIndex = JSON.parse(fs.readFileSync(srcIndex, "utf8"));
  const list = Array.isArray(rawIndex) ? rawIndex : [];
  const filtered = list.filter((entry) => {
    const p =
      entry !== null && typeof entry === "object" && typeof entry.path === "string"
        ? entry.path
        : "";
    const top = p.split("/")[0];
    return top !== "" && !EXCLUDED_TOP_DIRS.has(top);
  });
  fs.writeFileSync(path.join(dstRecipes, "_index.json"), JSON.stringify(filtered, null, 2), "utf8");
  // The excluded set is configurable and had grown past the names this line
  // used to hardcode, which made a "did everything ship?" audit come out
  // short with no explanation. Report what was actually applied.
  const excludedLabel = [...EXCLUDED_TOP_DIRS].map((d) => `${d}/`).concat([...EXCLUDED_FILES]).join(", ");
  console.error(
    `[build] recipes copied to ${dstRecipes}: ${filtered.length}/${list.length} index entries (excluded: ${excludedLabel})`,
  );
}

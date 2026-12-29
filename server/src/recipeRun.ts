// execute_editor_command {recipe, args}: which code that is, and whether the
// arguments fit it. Said before anything is compiled, with what would fit.

import { makeError, type UnityMcpError } from "./errors.js";
import type { RecipeEntry, RecipeLibrary } from "./recipes.js";

export type RecipeArgs = Record<string, unknown>;

export interface RecipeParam {
  name: string;
  type: string;
  required: boolean;
  /** "avatarName (string, required): the avatar's name or path" */
  text: string;
}

/** The parts of a recipe file (docs/RECIPE_FORMAT.md); a note has text instead of code. */
export interface RecipeFile {
  params: RecipeParam[];
  code: string | null;
  text: string | null;
}

export function parseRecipe(markdown: string): RecipeFile {
  const md = markdown.replaceAll("\r\n", "\n");
  const block = (language: string): string | null =>
    new RegExp("```" + language + "[ \\t]*\\n([^]*?)\\n```").exec(md)?.[1] ?? null;
  const params = [...md.matchAll(/^ *- \{name: ([\w.]+), type: ([^,]+), required: (true|false), desc: "?(.*?)"?\}$/gm)];
  return {
    params: params.map(([, name = "", type = "", required, desc = ""]) => ({
      name,
      type,
      required: required === "true",
      text: `${name} (${type}${required === "true" ? ", required" : ""}): ${desc}`,
    })),
    code: block("csharp"),
    text: block("text"),
  };
}

function refusal(message: string): UnityMcpError {
  return makeError("INVALID_PARAMS", `nothing ran: ${message}`);
}

/**
 * The recipe with that name, its code and what to hand to it; throws when there is none or
 * when the arguments do not fit. An argument that is null counts as not given.
 */
export function recipeToRun(
  lib: RecipeLibrary,
  name: string,
  args: RecipeArgs = {},
): { entry: RecipeEntry; code: string; args: RecipeArgs } {
  if (!lib.available) throw refusal(lib.unavailableMessage());
  const entry = lib.byName(name);
  if (entry === null) {
    const near = lib.search(name.replaceAll("_", " "), { topN: 5 }).hits.map((h) => h.entry.name);
    throw refusal(
      `no recipe is called '${name}'. ` +
        (near.length > 0 ? `Close to it: ${near.join(", ")}` : "find_recipe searches them by what they do"),
    );
  }
  const markdown = lib.readBody(entry);
  const { params, code, text } = parseRecipe(markdown);
  if (code === null) {
    throw refusal(`'${entry.name}' is a note without code to run. It says:\n${text ?? markdown}`);
  }
  const quoted = (names: string[]): string => names.map((n) => `'${n}'`).join(", ");
  // A recipe of the user's own that declares nothing is left to the plugin.
  const undeclared = params.length === 0 && /\bargs\b/.test(code);
  const unknown = undeclared ? [] : Object.keys(args).filter((n) => !params.some((p) => p.name === n));
  // Omission intentionally clears labels. Reject an explicit null before removing null arguments.
  if (entry.name === "asset_label_set" && Object.hasOwn(args, "labels")) {
    if (!Array.isArray(args.labels) || args.labels.some((label) => typeof label !== "string")) {
      throw refusal("'labels' must be an array of strings, for example [\"summer\"]");
    }
  }
  const given = Object.fromEntries(Object.entries(args).filter(([, value]) => (value ?? null) !== null));
  const missing = params.filter((p) => p.required && !(p.name in given)).map((p) => p.name);
  if (unknown.length > 0 || missing.length > 0) {
    throw refusal(
      [
        ...(unknown.length > 0 ? [`'${entry.name}' knows no ${quoted(unknown)}`] : []),
        ...(missing.length > 0 ? [`'${entry.name}' needs ${quoted(missing)}`] : []),
      ].join(", and ") +
        (params.length > 0 ? `. Its args:\n${params.map((p) => p.text).join("\n")}` : ". It takes no args"),
    );
  }
  // Json.NET casts non-zero numbers to true, including on destructive switches.
  for (const p of params) {
    if ((p.type !== "boolean" && p.type !== "bool") || !Object.hasOwn(given, p.name)) continue;
    const value = given[p.name];
    if (value === "true" || value === "false") given[p.name] = value === "true";
    else if (typeof value !== "boolean") {
      throw refusal(`'${entry.name}' needs '${p.name}' to be true or false`);
    }
  }
  return { entry, code, args: given };
}

/** How long the call for a recipe may take: longer than usual when it is told to wait. */
export function recipeTimeoutMs(args: RecipeArgs, usualMs: number): number {
  const wait = args.waitSeconds;
  return typeof wait === "number" ? Math.max(usualMs, wait * 1000 + 15_000) : usualMs;
}

/**
 * The answer of a recipe without what packages report of their work meanwhile; the warnings and
 * errors stay. (Recipes answer with their result, and get_logs has everything.)
 */
export function withoutChatter(answer: unknown): unknown {
  if (typeof answer !== "object" || answer === null) return answer;
  const rec = answer as Record<string, unknown>;
  // The record of a job has the answer in its result.
  if (!Array.isArray(rec.logs)) return "result" in rec ? { ...rec, result: withoutChatter(rec.result) } : answer;
  const logs = (rec.logs as Array<{ level?: unknown } | null>).filter((entry) => entry?.level !== "info");
  const infoLogsLeftOut = rec.logs.length - logs.length;
  return infoLogsLeftOut > 10 ? { ...rec, logs, infoLogsLeftOut } : answer;
}

/** What code of one's own reads from args and was not given: for the message, after it has failed. */
export function argsNotGiven(code: string, args: RecipeArgs): string | undefined {
  const read = [...code.matchAll(/\bargs\s*\[\s*"([^"\\]+)"\s*\]/g)].map(([, name = ""]) => name);
  const missing = [...new Set(read)].filter((name) => (args[name] ?? null) === null);
  return missing.length > 0
    ? `the code reads ${missing.map((n) => `args["${n}"]`).join(", ")}, which was not given`
    : undefined;
}

// What such a plugin reads only from lines of its own: directives and `// requires-using:`.
const LINE_OF_ITS_OWN = /^\s*(\/\/.*|using\s+(?!var\b)[^;(]+;\s*)?$/;

/**
 * For a plugin that knows no args (up to 2.6.10): the code with a statement in it that declares
 * them. It goes in front of the first line of code, so that compile errors keep their line
 * numbers. Null for a class of its own, whose method cannot get them that way.
 */
export function withArgsLine(code: string, args: RecipeArgs): string | null {
  if (/\b(class|struct)\s+EditorCommand\b/.test(code)) return null;
  const literal = JSON.stringify(JSON.stringify(args)).replace(
    /[\u007f-\uffff]/g,
    (c) => "\\u" + c.charCodeAt(0).toString(16).padStart(4, "0"),
  );
  const statement = `var args = Newtonsoft.Json.Linq.JObject.Parse(${literal});`;
  const lines = code.split("\n");
  const first = lines.findIndex((line) => !LINE_OF_ITS_OWN.test(line));
  const at = first < 0 ? 0 : first;
  // Nothing may stand in front of an #if.
  lines[at] = statement + (/^\s*#/.test(lines[at] ?? "") || first < 0 ? "\n" : " ") + lines[at];
  return lines.join("\n");
}

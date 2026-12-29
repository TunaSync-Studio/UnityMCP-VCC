// RecipeLibrary: index loading, exact-name hit, keyword scoring, names_only
// projection and the missing-index message.

import * as fs from "node:fs";
import * as os from "node:os";
import * as path from "node:path";
import { fileURLToPath } from "node:url";
import { afterEach, beforeEach, describe, expect, it } from "vitest";
import { parseRecipe, recipeToRun } from "../src/recipeRun.js";
import { RecipeLibrary } from "../src/recipes.js";

const BAKE_BODY = "# bake_lighting\n\nBake scene lighting with the progressive GPU lightmapper.\n";
const PHYS_BODY = "# physbone_setup\n\nSet up PhysBones on hair and skirt chains.\n";
const HAIR_BODY = "# hair_material\n\nAuthor a hair shader material.\n";

function writeFixture(dir: string): void {
  fs.mkdirSync(path.join(dir, "lighting"), { recursive: true });
  fs.mkdirSync(path.join(dir, "avatar"), { recursive: true });
  fs.mkdirSync(path.join(dir, "materials"), { recursive: true });
  const index = [
    {
      name: "bake_lighting",
      category: "lighting",
      tags: ["bake", "lightmap"],
      description: "Bake scene lighting with progressive GPU lightmapper",
      kind: "recipe",
      sync: "sync",
      requires: [],
      qa: "clean",
      path: "lighting/bake_lighting.md",
      sha1: "0000000000000000000000000000000000000001",
    },
    {
      name: "physbone_setup",
      category: "avatar",
      tags: ["physbone", "dynamics"],
      description: "Set up PhysBones on hair and skirt chains",
      kind: "recipe",
      sync: "sync",
      requires: [],
      qa: "clean",
      path: "avatar/physbone_setup.md",
      sha1: "0000000000000000000000000000000000000002",
    },
    {
      name: "hair_material",
      category: "materials",
      tags: ["material", "shader"],
      description: "Author a hair shader; mentions physbone only in the description",
      kind: "recipe",
      sync: "sync",
      requires: [],
      qa: "clean",
      path: "materials/hair_material.md",
      sha1: "0000000000000000000000000000000000000003",
    },
  ];
  fs.writeFileSync(path.join(dir, "_index.json"), JSON.stringify(index, null, 2), "utf8");
  fs.writeFileSync(path.join(dir, "lighting", "bake_lighting.md"), BAKE_BODY, "utf8");
  fs.writeFileSync(path.join(dir, "avatar", "physbone_setup.md"), PHYS_BODY, "utf8");
  fs.writeFileSync(path.join(dir, "materials", "hair_material.md"), HAIR_BODY, "utf8");
}

describe("RecipeLibrary", () => {
  let tmp: string;

  beforeEach(() => {
    tmp = fs.mkdtempSync(path.join(os.tmpdir(), "unitymcp-recipes-"));
  });

  afterEach(() => {
    fs.rmSync(tmp, { recursive: true, force: true });
  });

  it("loads the index lazily and reports availability", () => {
    writeFixture(tmp);
    const lib = new RecipeLibrary(tmp);
    expect(lib.available).toBe(true);
    expect(lib.count).toBe(3);
    expect(lib.baseDir).toBe(tmp);
  });

  it("exact name match returns that single recipe (full body readable)", () => {
    writeFixture(tmp);
    const lib = new RecipeLibrary(tmp);
    const res = lib.search("hair_material");
    expect(res.exact).toBe(true);
    expect(res.totalMatches).toBe(1);
    expect(res.hits).toHaveLength(1);
    const hit = res.hits[0];
    expect(hit?.entry.name).toBe("hair_material");
    expect(lib.readBody(hit!.entry)).toBe(HAIR_BODY);
  });

  it("finds a recipe by its name, with or without the category", () => {
    writeFixture(tmp);
    const lib = new RecipeLibrary(tmp);
    for (const name of ["hair_material", " Hair_Material ", "materials/hair_material", "recipe://materials/hair_material"]) {
      expect(lib.byName(name)?.name, name).toBe("hair_material");
    }
    for (const name of ["hair", "avatar/hair_material", ""]) expect(lib.byName(name), name).toBeNull();
  });

  // execute_editor_command {recipe, args} depends on the form of these files.
  it("every recipe of the library can be taken apart", () => {
    const dir = fileURLToPath(new URL("../../recipes", import.meta.url));
    const lib = new RecipeLibrary(dir);
    expect(lib.count).toBeGreaterThan(400);
    for (const entry of lib.list()) {
      const markdown = lib.readBody(entry);
      const { params, code, text } = parseRecipe(markdown);
      expect(entry.kind === "recipe" ? code : text, entry.name).toBeTruthy();
      expect(params, entry.name).toHaveLength(markdown.split("\n").filter((l) => /^\s*- \{name:/.test(l)).length);
      if (code !== null && params.length > 0) expect(code, entry.name).toMatch(/\bargs\b/);
    }
  });

  it("converts only true and false text to recipe switches and treats null as omitted", () => {
    const lib = new RecipeLibrary(fileURLToPath(new URL("../../recipes", import.meta.url)));
    const args = { clipPath: "Assets/Clip.anim", outputPath: "Assets/probe.json" };
    const run = (overwrite: unknown) => recipeToRun(lib, "anim_clip_curve_export", { ...args, overwrite });
    for (const wrong of [-1, 0, 1, "1", "yes", "True", "false ", [], {}]) {
      expect(() => run(wrong)).toThrow(/overwrite.*true or false/);
    }
    for (const valid of [true, false]) {
      expect(run(valid).args.overwrite).toBe(valid);
      expect(run(String(valid)).args.overwrite).toBe(valid);
    }
    expect(run(null).args).toEqual(args);
    expect(run(undefined).args).toEqual(args);
  });

  it("exact match is case-insensitive", () => {
    writeFixture(tmp);
    const lib = new RecipeLibrary(tmp);
    const res = lib.search("  Physbone_Setup ");
    expect(res.exact).toBe(true);
    expect(res.hits[0]?.entry.name).toBe("physbone_setup");
  });

  it("ranks a name/tag hit above a description-only hit", () => {
    writeFixture(tmp);
    const lib = new RecipeLibrary(tmp);
    const res = lib.search("physbone");
    expect(res.exact).toBe(false);
    expect(res.totalMatches).toBe(2); // physbone_setup + hair_material (desc)
    expect(res.hits[0]?.entry.name).toBe("physbone_setup");
    expect(res.hits[1]?.entry.name).toBe("hair_material");
    expect(res.hits[0]!.score).toBeGreaterThan(res.hits[1]!.score);
  });

  it("finds other forms of a word, words with the same meaning, and Japanese words", () => {
    writeFixture(tmp);
    const lib = new RecipeLibrary(tmp);
    const first = (query: string): string | undefined => lib.search(query).hits[0]?.entry.name;
    expect(first("baked lights")).toBe("bake_lighting");
    expect(first("phys bones")).toBe("physbone_setup");
    expect(first("materials of the hair")).toBe("hair_material");
    expect(first("揺れものを直して")).toBe("physbone_setup");
    expect(first("ライトベイク")).toBe("bake_lighting");
  });

  it("finds Japanese compounds in the shipped index and only reads イス at a word start", () => {
    const lib = new RecipeLibrary(fileURLToPath(new URL("../../recipes", import.meta.url)));
    const top = (query: string) => lib.search(query, { topN: 1 }).hits[0]?.entry.name;
    expect(top("ボイス")).toMatch(/audio|sound|voice/);
    expect(top("ボイスチャット")).toMatch(/audio|sound|voice/);
    expect(top("イスを作る")).toBe("vrc_world_chair_setup");
    expect(top("イスギミック")).toBe("vrc_world_chair_setup");
    expect(top("アバターイス")).toBe(top("アバター"));
    expect(top("スライドドア")).toBe("vrc_world_door_sync");
    expect(top("ログファイル")).toBe("console_log_filter");
    expect(top("セットアップログ")).toBe("console_log_filter");
    expect(top("ナビゲーション")).toBe("navmesh_bake");
    expect(top("ペン")).toBe("vrc_world_pen_setup");
    expect(top("ペンツール")).toBe("vrc_world_pen_setup");
    expect(top("ピンボケ")).toBe("depth_of_field_setup");
    expect(top("ファイルパス")).toBe("anim_missing_paths");
  });

  it("leaves unrelated katakana words unknown instead of proposing a recipe for part of one", () => {
    const lib = new RecipeLibrary(fileURLToPath(new URL("../../recipes", import.meta.url)));
    for (const word of [
      "デバイス", "フェイス", "ペンギン", "ペンダント", "サスペンド", "アウトドア", "ハナビ",
      "ログイン", "ログアウト", "プログラム", "プログラミング", "プログレス", "ダイアログ",
      "アナログ", "アナログスティック", "カタログ", "ブログ", "パスワード", "コンパス", "キャンパス", "パステル",
    ]) {
      const result = lib.search(word);
      expect(result.unknown).toContain(word);
      expect(result.hits, word).toHaveLength(0);
    }
    expect(lib.search("ペンギンとペン").hits[0]?.entry.name).toBe("vrc_world_pen_setup");
  });

  it("takes no word for a part of another one, and says which words are nowhere", () => {
    writeFixture(tmp);
    const lib = new RecipeLibrary(tmp);
    expect(lib.search("air").hits).toHaveLength(0); // hair, chains
    const res = lib.search("the occlusion of hair");
    expect(res.hits[0]?.entry.name).toBe("hair_material");
    expect(res.unknown).toEqual(["occlusion"]);
    expect(lib.search("階段").unknown).toEqual(["階段"]);
  });

  it("filters by required tags", () => {
    writeFixture(tmp);
    const lib = new RecipeLibrary(tmp);
    const res = lib.search("hair", { tags: ["dynamics"] });
    expect(res.totalMatches).toBe(1);
    expect(res.hits[0]?.entry.name).toBe("physbone_setup");
  });

  it("limits results to topN", () => {
    writeFixture(tmp);
    const lib = new RecipeLibrary(tmp);
    const res = lib.search("physbone hair bake", { topN: 1 });
    expect(res.hits).toHaveLength(1);
    expect(res.totalMatches).toBeGreaterThan(1);
  });

  it("reports a clear message when the index is missing (no throw)", () => {
    const lib = new RecipeLibrary(tmp); // dir exists but has no _index.json
    expect(lib.available).toBe(false);
    expect(lib.unavailableMessage()).toContain("not built yet");
    expect(lib.unavailableMessage()).toContain("_index.json");
    expect(lib.search("anything").hits).toHaveLength(0);
  });

  it("never reads outside the recipes dir", () => {
    writeFixture(tmp);
    const lib = new RecipeLibrary(tmp);
    const body = lib.readBody({
      name: "evil",
      category: "x",
      tags: [],
      description: "",
      path: "../../outside.md",
    });
    expect(body).toContain("escapes");
  });

  it("finds entries by category/name for resource reads", () => {
    writeFixture(tmp);
    const lib = new RecipeLibrary(tmp);
    expect(lib.find("lighting", "bake_lighting")?.path).toBe("lighting/bake_lighting.md");
    expect(lib.find("LIGHTING", "BAKE_LIGHTING")?.name).toBe("bake_lighting");
    expect(lib.find("lighting", "nope")).toBeNull();
  });
});

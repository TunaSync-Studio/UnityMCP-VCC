// Ranks the recipe library for the words of a person or an AI. Whole words
// count, in any grammatical form; rare words count more than common ones; and
// words that mean the same find each other ("photo" finds "screenshot").
//
// No imports: the search field of the landing page runs this same code.

export interface Searchable {
  name: string;
  category: string;
  tags: string[];
  description: string;
}

export interface Ranked<T> {
  entry: T;
  score: number;
  /** How much of the query it answers, 0..1; words that no entry has count too. */
  share: number;
}

export interface Ranking<T> {
  /** Best first; only entries that have something to do with the query. */
  ranked: Array<Ranked<T>>;
  /** Words of the query that no entry has in any form. */
  unknown: string[];
}

const list = (text: string): string[] => text.split(/\s+/).filter((w) => w.length > 0);

/** Words that say nothing about which recipe is meant. */
const NOISE = new Set(
  list(`a about all an and another any are as at be been by can could do does each every for from give
    has have how i if in into is it its just let me my need of on one or our out please recipe should so
    some than that the their them then there these they this those to too unity up use using via want was
    we what when where which who will with without would you your make makes making want wants
    very same more most not`),
);

/** Each line: words that find each other. */
const SAME = `
  shrink reduce smaller downscale resize compress
  size large big heavy bytes
  delete remove erase clear
  create new generate gen
  change edit modify adjust set
  copy duplicate clone transfer
  screenshot photo picture capture shot
  quest android mobile
  clothes clothing cloth outfit costume dress wardrobe
  toggle switch
  blendshape shapekey morph
  polygon poly triangle vertex
  sound audio music bgm
  face facial expression gesture
  sky skybox
  collider collision
  optimize optimise optimizer optimization
  rank rating poor
  fps lag slow profiler
  pickup grab hold carry
  save persistence persist persistent playerdata playerobject
  chair seat sit station
  pen draw qvpen
  portal warp
  navmesh navigation pathfinding
  error exception log console warning
  unused orphan unreferenced
  usage uses reference dependency
  missing broken lost
  pink magenta broken
  viewpoint viewposition viewball
  soft softer sway swing wobble
  backup export
  disable off
  video movie yamaplayer
  font tmp textmeshpro
  humanoid armature skeleton
  eye gaze eyelook
  lip mouth viseme lipsync
  fbt fullbody tracker calibration
  search find locate
  list show enumerate count
  check audit inspect verify validate
  fix repair
  merge combine attach
  simplify decimate
  blur bokeh depth
  hierarchy children child
  button click press
  webgl web
  text label sign
  overview summary
`
  .split("\n")
  .map((line) => list(line).map(stem))
  .filter((group) => group.length > 1);

/** Japanese words of the trade; the recipes are written in English. */
const JAPANESE: ReadonlyArray<readonly [string, string]> = Object.entries({
  テクスチャ: "texture", マテリアル: "material", シェーダ: "shader", メッシュ: "mesh", ポリゴン: "polygon",
  ボーン: "bone", 揺れ: "physbone", アバター: "avatar", ワールド: "world", ミラー: "mirror", 鏡: "mirror",
  ライトマップ: "lightmap", ライト: "light", 照明: "light", ベイク: "bake", 焼: "bake", 影: "shadow",
  スカイボックス: "skybox", フォグ: "fog", 霧: "fog", アニメーター: "animator", アニメーション: "animation", アニメ: "animation",
  クリップ: "clip", レイヤ: "layer", パラメ: "parameter", メニュー: "menu", 表情: "face expression",
  着せ替え: "clothes toggle", 服: "clothes", 衣装: "clothes", 切り替え: "toggle", 切替: "toggle", トグル: "toggle",
  サウンド: "audio", ボイス: "audio", 音: "audio", 動画: "video", ビデオ: "video", プレイヤー: "player", カメラ: "camera",
  スクショ: "screenshot", スクリーンショット: "screenshot", 写真: "screenshot", 撮影: "screenshot",
  サムネ: "thumbnail", 椅子: "chair", 座: "chair", ドア: "door", 扉: "door", ペン: "pen",
  ポータル: "portal", ピックアップ: "pickup", 保存: "save", セーブ: "save", 同期: "sync", 当たり判定: "collider",
  コライダ: "collider", 物理: "physics", 重力: "gravity", リネーム: "rename", 名前を変: "rename", 名前: "name",
  一括: "batch", まとめて: "batch", 削除: "delete", 消: "delete", 複製: "copy", コピー: "copy", 探: "find",
  検索: "find", 一覧: "list", リスト: "list", 数: "count", 小さく: "reduce size", 縮小: "reduce size",
  軽: "reduce size optimize", 圧縮: "compress", 最適化: "optimize", パッケージ: "package", ビルド: "build",
  アップロード: "upload", テスト: "test", 試験: "test", エラー: "error", ログ: "log", コンソール: "console",
  スクリプト: "script", プレハブ: "prefab", プレファブ: "prefab", シーン: "scene", フォルダ: "folder",
  使われていない: "unused", 未使用: "unused", 使ってい: "usage", ミッシング: "missing", 壊れ: "broken",
  フォント: "font", 文字: "text font", ボタン: "button", キャンバス: "canvas", 地形: "terrain", 木: "tree",
  ナビ: "navmesh", パーティクル: "particle", 視線: "eye", アイトラ: "eye tracking", 目: "eye",
  リップシンク: "lipsync", 口: "mouth", フルトラ: "fbt", 手: "hand", 指: "finger", クエスト: "quest",
  設定: "settings", 確認: "check", 点検: "check", チェック: "check", 直: "fix", 修復: "repair", 修正: "fix",
  エクスポート: "export", 書き出: "export", インポート: "import", 読み込: "import", 親: "parent", 子: "children",
  大きさ: "size", サイズ: "size", 容量: "size", 色: "color", 透明: "transparent", 反射: "reflection", プローブ: "probe",
  被写界深度: "depth field", ボケ: "blur", ポストプロセス: "postprocessing", ポスプロ: "postprocessing",
  録画: "recorder", ネットワーク: "network", 入力: "input", 翻訳: "localization", 道: "path", 作: "create",
  スポーン: "spawn", 看板: "sign", 全体: "overview", 概要: "overview", プレイモード: "playmode", 位置: "position",
  向き: "rotation", 衝突: "collision", パス: "path", 切れ: "missing", 外れ: "missing", 追加: "add", 削減: "reduce size",
  減ら: "reduce size", オンオフ: "toggle", 髪: "hair", 帽子: "hat accessory", アクセサリ: "accessory", 小物: "accessory",
  ピンク: "pink", マゼンタ: "magenta", 視点: "viewpoint", 目線: "viewpoint", 高さ: "height", 柔らか: "soft",
  やわらか: "soft", 揺ら: "physbone sway", 使っていない: "unused", 使わない: "unused", 消えた: "missing", コンパイル: "compile",
  外す: "remove", 外し: "remove", 無効: "disable", バックアップ: "backup", 揃え: "same", そろえ: "same",
  シェイプキー: "blendshape", ブレンドシェイプ: "blendshape", 変換: "convert", ランク: "rank", オブジェクト: "object",
}).sort((a, b) => b[0].length - a[0].length);

// Match unrelated words first and leave them intact. Other compounds such as
// スライドドア and ログファイル are searchable by their parts.
const SHORT_WORDS: Record<string, RegExp> = {
  ドア: /アウトドア|ドア/g,
  ペン: /ペンギン|ペンダント|サスペンド|ペン/g,
  ナビ: /ハナビ|ナビ/g,
  ログ: /ログイン|ログアウト|プログラム|プログラミング|プログレス|ダイアログ|アナログ|カタログ|ブログ|ログ/g,
  パス: /パスワード|コンパス|キャンパス|パステル|パス/g,
};

/** The part that the forms of a word share: bake, bakes, baked, baking -> bak. */
export function stem(word: string): string {
  let w = word;
  if (w.length > 4 && w.endsWith("ies")) w = w.slice(0, -3) + "y";
  else if (w.length > 4 && /(ss|sh|ch|x)es$/.test(w)) w = w.slice(0, -2);
  else if (w.length > 3 && w.endsWith("s") && !/(ss|us|is)$|^phys$/.test(w)) w = w.slice(0, -1);
  const bare = /^(.{3,})(?:ing|(?<!e)ed)$/.exec(w)?.[1];
  if (bare !== undefined) w = /([bdgmnprt])\1$/.test(bare) ? bare.slice(0, -1) : bare;
  return w.length > 3 && w.endsWith("e") ? w.slice(0, -1) : w;
}

/** Neighbours joined: phys_bone is found by "physbone" too. */
const joined = (parts: string[]): string[] => parts.slice(1).map((p, i) => parts[i]! + p);

/** f_b_x -> fbx, i_l2_c_p_p -> il2cpp, web_g_l -> web, gl. */
function nameParts(name: string): string[] {
  const out: string[] = [];
  let run = "";
  for (const part of name.toLowerCase().split(/[^a-z0-9]+/)) {
    if (part.length === 1 || (run !== "" && /^[a-z]\d$/.test(part))) {
      run += part;
      continue;
    }
    if (run !== "") out.push(run);
    run = "";
    if (part !== "") out.push(part);
  }
  if (run !== "") out.push(run);
  return out;
}

const plainWords = (text: string): string[] => text.toLowerCase().split(/[^a-z0-9]+/).filter((w) => w.length > 0);

/** How well a wanted word fits one that is there: 0..1. */
function fit(wanted: string, there: string): number {
  if (wanted === there) return 1;
  if (wanted.length >= 3 && there.startsWith(wanted)) return wanted.length >= 4 ? 0.6 : 0.4;
  if (there.length >= 4 && wanted.startsWith(there)) return 0.6;
  return wanted.length >= 5 && there.includes(wanted) ? 0.4 : 0;
}

const FIELD_WEIGHTS = [3, 2, 1, 1.5] as const; // name, tags, category, description

interface Prepared<T> {
  entry: T;
  fields: string[][];
  nameLength: number;
}

interface Wanted {
  word: string;
  alternatives: Array<{ stem: string; weight: number }>;
}

export class RecipeRanking<T extends Searchable> {
  private readonly prepared: Array<Prepared<T>>;
  private readonly known = new Set<string>();

  constructor(entries: readonly T[]) {
    this.prepared = entries.map((entry) => {
      const name = nameParts(entry.name);
      const tags = entry.tags.map(nameParts);
      const fields = [
        [...name, ...joined(name)],
        [...tags.flat(), ...tags.flatMap(joined)],
        nameParts(entry.category),
        plainWords(entry.description),
      ].map((words) => [...new Set(words.map(stem))]);
      for (const words of fields) for (const w of words) this.known.add(w);
      return { entry, fields, nameLength: name.length };
    });
  }

  private wanted(text: string): Wanted[] {
    const all = plainWords(text);
    const useful = all.filter((w) => !NOISE.has(w));
    const words = useful.length > 0 ? useful : all;
    const stems = words.map(stem);
    return stems
      .map((s, i) => {
        const alternatives = [{ stem: s, weight: 1 }];
        for (const pair of [(words[i - 1] ?? "") + words[i]!, words[i]! + (words[i + 1] ?? "")].map(stem)) {
          if (pair !== s && this.known.has(pair)) alternatives.push({ stem: pair, weight: 1 });
        }
        for (const group of SAME) {
          if (!group.includes(s)) continue;
          for (const other of group) if (other !== s) alternatives.push({ stem: other, weight: 0.7 });
        }
        return { word: words[i]!, alternatives };
      })
      .filter((w, i) => stems.indexOf(stems[i]!) === i);
  }

  rank(query: string, among: (entry: T) => boolean = () => true): Ranking<T> {
    // Check the start of イス before translating its neighbours (ボイス is audio).
    let text = query.toLowerCase().replace(/(?<![ァ-ヺー])イス/g, " chair ");
    for (const [japanese, english] of JAPANESE) {
      text = text.replaceAll(SHORT_WORDS[japanese] ?? japanese, (match) =>
        match === japanese ? ` ${english} ` : match);
    }
    text = text.replace(/\bcs\d{4}\b/g, "compile error"); // cs0246
    const wanted = this.wanted(text);
    const fits = this.prepared.map((p) =>
      wanted.map((w) =>
        p.fields.map((words) => {
          let best = 0;
          for (const alt of w.alternatives) {
            for (const there of words) best = Math.max(best, alt.weight * fit(alt.stem, there));
          }
          return best;
        }),
      ),
    );
    // A word that many recipes have says little about which one is meant.
    const having = wanted.map((_, t) => fits.filter((f) => Math.max(...f[t]!) >= 0.5).length);
    const rarity = having.map((n) => (n === 0 ? 0 : Math.log((this.prepared.length + 1) / (n + 0.5))));
    const total = rarity.reduce((a, b) => a + b, 0) || 1;
    const japaneseLeft = text.match(/[\u30a1-\u30ff\u4e00-\u9fff]{2,}/g) ?? [];
    const unknown = [...wanted.filter((_, t) => having[t] === 0).map((w) => w.word), ...japaneseLeft];
    const asked = total + unknown.length * Math.log((this.prepared.length + 1) / 0.5);

    const ranked: Array<Ranked<T>> = [];
    this.prepared.forEach((p, i) => {
      if (!among(p.entry)) return;
      let score = 0;
      let covered = 0;
      let inName = 0;
      wanted.forEach((_, t) => {
        const byField = fits[i]![t]!.map((f, field) => f * FIELD_WEIGHTS[field]!);
        const best = Math.max(...byField);
        const rest = byField.reduce((a, b) => a + b, 0) - best;
        score += rarity[t]! * (best + 0.25 * rest);
        covered += rarity[t]! * Math.max(...fits[i]![t]!);
        if (fits[i]![t]![0]! >= 0.6) inName++;
      });
      if (score <= 0) return;
      score *= 0.35 + 0.65 * (covered / total);
      score *= 1 + 0.2 * Math.min(1, inName / Math.max(1, p.nameLength));
      ranked.push({ entry: p.entry, score: Math.round(score * 100) / 100, share: covered / asked });
    });
    ranked.sort((a, b) => b.score - a.score || a.entry.name.localeCompare(b.entry.name));
    return { ranked, unknown };
  }
}

import type { FieldView, Kind, ObjectView } from "../bridge/index.ts";
import { t } from "../controls/index.ts";
import { type Piece, piecesOf } from "./markup.ts";
import { placeholderOf, shownAs } from "./placeholders.ts";
import { numberAt, type Source, sourceOf } from "./source.ts";

/** Which fields a box is made of: its title of one line, the text under it, and the key after the title. */
type BoxFields = { title: string; text: string; hotkey: string };
type CostFields = {
  name: string;
  /** The game's icon for it, which its tooltips show; a cooldown has none, and shows its name. */
  icon: string;
  /** The fields with the cost; the first the object has counts. */
  fields: string[];
  /** The field with what each level after the first adds. */
  more?: string;
};
type Recipe = {
  icon: string;
  main: BoxFields;
  /** The box while the ability is turned on, as an autocast is. */
  off?: BoxFields;
  /** The box where a hero learns the ability. */
  learn?: BoxFields;
  costs: CostFields[];
};

const cost = (name: string, icon: string, fields: string[], more?: string): CostFields => ({
  name,
  icon: icon && `UI\\Widgets\\ToolTips\\Human\\ToolTip${icon}Icon.blp`,
  fields,
  ...(more ? { more } : {}),
});
const gold = (fields: string[], more?: string) => cost(t("tooltip.gold"), "Gold", fields, more);
const lumber = (fields: string[], more?: string) =>
  cost(t("tooltip.lumber"), "Lumber", fields, more);

const recipes: Partial<Record<Kind, Recipe>> = {
  unit: {
    icon: "uico",
    main: { title: "utip", text: "utub", hotkey: "uhot" },
    costs: [gold(["ugol"]), lumber(["ulum"]), cost(t("tooltip.food"), "Supply", ["ufoo"])],
  },
  item: {
    icon: "iico",
    main: { title: "utip", text: "utub", hotkey: "uhot" },
    costs: [gold(["igol", "ugol"]), lumber(["ilum", "ulum"])],
  },
  ability: {
    icon: "aart",
    main: { title: "atp1", text: "aub1", hotkey: "ahky" },
    off: { title: "aut1", text: "auu1", hotkey: "" },
    learn: { title: "aret", text: "arut", hotkey: "arhk" },
    costs: [cost(t("tooltip.mana"), "Mana", ["amcs"]), cost(t("tooltip.cooldown"), "", ["acdn"])],
  },
  buff: { icon: "fart", main: { title: "ftip", text: "fube", hotkey: "" }, costs: [] },
  upgrade: {
    icon: "gar1",
    main: { title: "gtp1", text: "gub1", hotkey: "ghk1" },
    costs: [gold(["gglb"], "gglm"), lumber(["glmb"], "glmm")],
  },
};

/** Whether the game shows a tooltip for a kind of object. It shows none for destructables and doodads. */
export const hasTooltip = (kind: Kind): boolean => kind in recipes;

/** A field at a level, or the one it has for all levels. */
function fieldAt({ fields }: ObjectView, id: string, level: number): FieldView | undefined {
  return (
    fields.find((field) => field.id === id && field.level === level) ??
    fields.find((field) => field.id === id && field.level === 0)
  );
}

const valueAt = (object: ObjectView, id: string, level: number): string =>
  fieldAt(object, id, level)?.value ?? "";

/** A box of an object's tooltip, with the fields its texts are in. */
export type Box = {
  name: "main" | "off" | "learn";
  title: FieldView | undefined;
  text: FieldView | undefined;
  /** The letter after the title; "" for none. */
  hotkey: string;
};

/**
 * The boxes of an object at a level. An ability that is no hero's has none for learning it, and one that cannot be turned on
 * has none for that: its texts are empty.
 * @param before The object before its texts were edited. A box that it had stays while they are empty.
 */
export function boxesOf(object: ObjectView, level: number, before = object): Box[] {
  const recipe = recipes[object.kind];
  if (!recipe) return [];
  return (["main", "off", "learn"] as const).flatMap((name) => {
    const ids = recipe[name];
    if (!ids) return [];
    const [title, text] = [ids.title, ids.text].map((id) => fieldAt(object, id, level));
    const box: Box = {
      name,
      title,
      text,
      hotkey: valueAt(object, ids.hotkey, level).trim().charAt(0).toUpperCase(),
    };
    if (!title && !text) return [];
    if (name === "learn" && valueAt(object, "aher", level) === "0") return [];
    const written = [object, before].some((each) =>
      [ids.title, ids.text].some((id) => {
        const field = fieldAt(each, id, level);
        return field && (field.value || field.base);
      }),
    );
    return name === "off" && !written ? [] : [box];
  });
}

/** A cost that is not zero. */
export type Cost = { name: string; icon: string; amount: string };

/** What an object costs at a level, in the game's order. */
export function costsOf(object: ObjectView, level: number): Cost[] {
  return (recipes[object.kind]?.costs ?? []).flatMap(({ name, icon, fields, more }) => {
    const id = fields.find((id) => fieldAt(object, id, level));
    if (!id) return [];
    const added = more ? Number(valueAt(object, more, level)) * (level - 1) : 0;
    const amount = Number(valueAt(object, id, level)) + (added || 0);
    if (!Number.isFinite(amount) || amount === 0) return [];
    return [{ name, icon, amount: String(Math.round(amount * 1000) / 1000) }];
  });
}

/** The path of an object's icon; "" for none. */
export function iconOf(object: ObjectView, level: number): string {
  const own = fieldAt(object, recipes[object.kind]?.icon ?? "", level);
  return (own ?? object.fields.find((field) => field.asset === "icon"))?.value ?? "";
}

/**
 * Whether the game shows a buff's long text only up to its first comma: a custom buff's, be it the buff's own or its base's (game
 * facts, 2026-10-29). Its own buffs it shows whole; whether it does once the map changes one was not measured.
 */
export const isCut = ({ kind, baseId }: ObjectView): boolean => kind === "buff" && baseId !== null;

/** The lines of a box as the game shows them. */
export type ShownBox = { title: Piece[][]; text: Piece[][] };

/**
 * A box as the game shows it: with its key after the title in gold, `Train Footman (F)`, and the object's own values in the
 * place of their placeholders. The others stay as they are written.
 */
export function shownBox(object: ObjectView, box: Box, level: number): ShownBox {
  const source = sourceOf(object);
  const written = box.title?.value ?? "";
  // The game puts the level it can be learnt to in the place of %d.
  const title = box.name === "learn" ? written.replaceAll("%d", String(level)) : written;
  const text = box.text?.value ?? "";
  const key = box.hotkey && title ? ` (|cffffcc00${box.hotkey}|r)` : "";
  return {
    title: filledLines(title + key, source),
    text: filledLines(isCut(object) ? (text.split(",")[0] ?? "") : text, source),
  };
}

function filledLines(markup: string, source: Source): Piece[][] {
  const lines: Piece[][] = [[]];
  if (markup === "") return [];
  for (const piece of piecesOf(markup)) {
    if (piece.type === "break") lines.push([]);
    else lines.at(-1)?.push(piece.type === "placeholder" ? filled(piece, source) : piece);
  }
  return lines;
}

function filled(piece: Piece & { type: "placeholder" }, source: Source): Piece {
  const placeholder = placeholderOf(piece.code);
  if (!placeholder || !source.ids.includes(placeholder.id)) return piece;
  const number = numberAt(source, placeholder.key, placeholder.level);
  if (number === undefined) return piece;
  return { type: "text", text: shownAs(number, placeholder.form), color: piece.color };
}

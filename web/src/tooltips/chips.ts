import { t } from "../controls/index.ts";
import { placeholderOf, shownAs } from "./placeholders.ts";
import { numberAt, type Source, valueNamed } from "./source.ts";

/** What a placeholder says in the editor, where it is a small box in the text, and what its tooltip says. */
export type Chip = { label: string; title: string };

/** The value a placeholder stands for: whose it is when it is another object's, its name, its level and what it is. */
export function chipOf(code: string, own: Source, others: readonly Source[]): Chip {
  const placeholder = placeholderOf(code);
  if (!placeholder) return { label: code, title: code };
  const { id, key, level, form } = placeholder;
  // An object made from another has the id of that one too, so the one whose own id it is goes first.
  const all = [own, ...others];
  const source = all.find(({ ids }) => ids[0] === id) ?? all.find(({ ids }) => ids.includes(id));
  const isOwn = source === own;
  const named = source && valueNamed(source, placeholder);
  const name = named?.value.name ?? key;
  const number = source && numberAt(source, key, level);

  const owner = isOwn ? "" : `${source?.name ?? id}: `;
  const at = (named?.level ?? level) > 0 ? ` ${level}` : "";
  const what = number !== undefined ? ` = ${shownAs(number, form)}` : form === "%" ? " ×100" : "";
  return {
    label: `${owner}${name}${at}${what}`,
    title: t("tooltipEditor.chipTitle", { code, name }),
  };
}

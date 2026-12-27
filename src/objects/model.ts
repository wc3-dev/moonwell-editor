import type { ObjectView } from "../bridge/index.ts";
import { type ModelFile, modelFile } from "../fields/index.ts";

/** The fields with an object's own model first, then those with a buff's or an ability's art. */
const models = [
  "umdl",
  "ifil",
  "bfil",
  "dfil",
  "ftat",
  "fsat",
  "atat",
  "acat",
  "asat",
  "aeat",
  "amat",
];

/**
 * The model that stands for an object, the first of its variations, and the texture a destructable's takes; null when its
 * fields name none.
 */
export function modelOf({ fields }: ObjectView): (ModelFile & { texture: string }) | null {
  const named = fields.filter((field) => field.asset === "model" && field.value.trim() !== "");
  const [field] = named.toSorted((a, b) => rank(a.id) - rank(b.id));
  if (!field) return null;
  const [path = ""] = field.value.split(",");
  return {
    ...modelFile(path.trim(), field, fields),
    texture: fields.find(({ id }) => id === "btxf")?.value ?? "",
  };
}

function rank(id: string): number {
  const at = models.indexOf(id);
  return at < 0 ? models.length : at;
}

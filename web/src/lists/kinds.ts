import type { Kind } from "../bridge/index.ts";
import { type Icon, kindIcons, t } from "../controls/index.ts";

type KindLook = {
  /** What the objects of the kind are called together, as the name of a list. */
  name: string;
  /** The same in a sentence. */
  many: string;
  /** Each kind has an icon and a colour of its own (mdlsvensson, 2026-10-27). */
  icon: Icon;
  /** The class of its colour, for a text or an icon. */
  color: string;
};

/** How the page shows each kind of object. */
export const kindLooks: Record<Kind, KindLook> = {
  unit: {
    name: t("kind.unit"),
    many: t("kindMany.unit"),
    icon: kindIcons.unit,
    color: "text-kind-unit",
  },
  item: {
    name: t("kind.item"),
    many: t("kindMany.item"),
    icon: kindIcons.item,
    color: "text-kind-item",
  },
  destructable: {
    name: t("kind.destructable"),
    many: t("kindMany.destructable"),
    icon: kindIcons.destructable,
    color: "text-kind-destructable",
  },
  doodad: {
    name: t("kind.doodad"),
    many: t("kindMany.doodad"),
    icon: kindIcons.doodad,
    color: "text-kind-doodad",
  },
  ability: {
    name: t("kind.ability"),
    many: t("kindMany.ability"),
    icon: kindIcons.ability,
    color: "text-kind-ability",
  },
  buff: {
    name: t("kind.buff"),
    many: t("kindMany.buff"),
    icon: kindIcons.buff,
    color: "text-kind-buff",
  },
  upgrade: {
    name: t("kind.upgrade"),
    many: t("kindMany.upgrade"),
    icon: kindIcons.upgrade,
    color: "text-kind-upgrade",
  },
};

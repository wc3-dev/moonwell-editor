import Flame from "@lucide/svelte/icons/flame";
import HandFist from "@lucide/svelte/icons/hand-fist";
import Lamp from "@lucide/svelte/icons/lamp";
import LayersPlus from "@lucide/svelte/icons/layers-plus";
import Sword from "@lucide/svelte/icons/sword";
import Trees from "@lucide/svelte/icons/trees";
import User from "@lucide/svelte/icons/user";
import type { Kind } from "../bridge/index.ts";
import { type Icon, t } from "../controls/index.ts";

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
  unit: { name: t("kind.unit"), many: t("kindMany.unit"), icon: User, color: "text-kind-unit" },
  item: { name: t("kind.item"), many: t("kindMany.item"), icon: Sword, color: "text-kind-item" },
  destructable: {
    name: t("kind.destructable"),
    many: t("kindMany.destructable"),
    icon: Trees,
    color: "text-kind-destructable",
  },
  doodad: {
    name: t("kind.doodad"),
    many: t("kindMany.doodad"),
    icon: Lamp,
    color: "text-kind-doodad",
  },
  ability: {
    name: t("kind.ability"),
    many: t("kindMany.ability"),
    icon: HandFist,
    color: "text-kind-ability",
  },
  buff: { name: t("kind.buff"), many: t("kindMany.buff"), icon: Flame, color: "text-kind-buff" },
  upgrade: {
    name: t("kind.upgrade"),
    many: t("kindMany.upgrade"),
    icon: LayersPlus,
    color: "text-kind-upgrade",
  },
};

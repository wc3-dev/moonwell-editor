import type { MenuItem, Shell } from "../controls/index.ts";
import { t } from "../controls/index.ts";
import type { ObjectLists } from "../lists/index.ts";
import { objectKindOf } from "./looks.ts";
import type { TerrainEditor } from "./terrain.svelte.ts";

/**
 * The menu of a right click on the map, with what is under the mouse chosen; null where there is none. While something is
 * pasted, the click puts that away.
 */
export function menuOf(
  editor: TerrainEditor,
  shell: Pick<Shell, "keyOf" | "showObject">,
  lists: ObjectLists,
): MenuItem[] | null {
  const { chosen, clip, drawn, mouse, things } = editor;
  if (clip.pasting) {
    clip.stop();
    return null;
  }
  if (!editor.choosesThings) return null;
  const thing = mouse.over?.what === "thing" ? drawn.things.get(mouse.over.number) : undefined;
  if (thing && !chosen.numbers.includes(thing.number)) chosen.choose([thing.number]);

  const none = chosen.numbers.length === 0;
  const { showObject } = shell;
  const kind = thing && objectKindOf(thing.kind);
  // Until the list is there, it counts as one: a random unit is not, and what a map no longer has.
  const isObject = kind && (lists.of(kind) === null || lists.find(kind, thing.typeId));
  const about: MenuItem[] = thing
    ? [
        {
          name: t("terrain.properties"),
          note: shell.keyOf("thingProperties"),
          run: () => {
            editor.dialog = "properties";
          },
        },
        { name: t("terrain.placeMore"), run: () => things.placeMore(thing) },
        { name: t("terrain.chooseLike"), run: () => things.chooseLike(thing) },
        {
          name: t("terrain.showObject"),
          off: !isObject || !showObject,
          run: () => kind && showObject?.(kind, thing.typeId),
        },
        "line",
      ]
    : [];
  return [
    ...about,
    { name: t("menu.cut"), note: shell.keyOf("cutThings"), off: none, run: things.cut },
    { name: t("menu.copy"), note: shell.keyOf("copy"), off: none, run: things.copy },
    { name: t("menu.paste"), note: shell.keyOf("paste"), run: things.paste },
    "line",
    {
      name: t("terrain.remove"),
      note: shell.keyOf("deleteObject"),
      off: none,
      danger: true,
      run: things.remove,
    },
  ];
}

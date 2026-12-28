import type { Kind, PlacedThing } from "../bridge/index.ts";
import type { MenuItem, Shell } from "../controls/index.ts";
import { t } from "../controls/index.ts";
import type { ObjectLists } from "../lists/index.ts";
import { objectKindOf } from "./looks.ts";
import type { TerrainEditor } from "./terrain.svelte.ts";

/**
 * The kind of object that a thing on the map is one of; null for what is none: a start location, a random unit, or a type the
 * map no longer has. Until the list of the kind is there, it counts as one.
 */
export function objectOf({ kind, typeId }: PlacedThing, lists: ObjectLists): Kind | null {
  const objects = objectKindOf(kind);
  return objects && (lists.of(objects) === null || lists.find(objects, typeId)) ? objects : null;
}

/**
 * The menu of a right click on the map, with what is under the mouse chosen; null where there is none. While something is
 * pasted, the click puts that away.
 */
export function menuOf(
  editor: TerrainEditor,
  shell: Pick<Shell, "keyOf" | "showObject">,
  lists: ObjectLists,
): MenuItem[] | null {
  const { chosen, clip, drawn, mouse } = editor;
  if (clip.pasting) {
    clip.stop();
    return null;
  }
  if (!editor.choosesThings) return null;
  const thing = mouse.over?.what === "thing" ? drawn.things.get(mouse.over.number) : undefined;
  const mark = editor.markUnder;
  if (thing && !chosen.numbers.includes(thing.number)) chosen.choose([thing.number]);
  if (mark && !chosen.has(mark)) chosen.mark = mark;
  return menuOfThings(editor, shell, lists, thing);
}

/** Has a click on the map place more of what a thing is. */
const placesMore = ({ things }: TerrainEditor, thing: PlacedThing) => ({
  name: t("terrain.placeMore"),
  run: () => things.placeMore(thing),
});

/** Goes to the object that a thing is one of. */
function showsObject(
  { showObject }: Pick<Shell, "showObject">,
  lists: ObjectLists,
  thing: PlacedThing,
) {
  const objects = objectOf(thing, lists);
  return {
    name: t("terrain.showObject"),
    off: !objects || !showObject,
    run: () => objects && showObject?.(objects, thing.typeId),
  };
}

/**
 * The menu of a type of thing that is not chosen, or not all of it.
 * @param thing One of the type.
 * @param selectAll Chooses all of it.
 */
export function menuOfType(
  editor: TerrainEditor,
  shell: Pick<Shell, "showObject">,
  lists: ObjectLists,
  thing: PlacedThing | undefined,
  selectAll: () => void,
): MenuItem[] {
  return [
    { name: t("terrain.selectAll"), run: selectAll },
    ...(thing
      ? (["line", placesMore(editor, thing), showsObject(shell, lists, thing)] as const)
      : []),
  ];
}

/**
 * The menu of the things chosen.
 * @param thing The one that was clicked, for what is asked of one alone.
 */
export function menuOfThings(
  editor: TerrainEditor,
  shell: Pick<Shell, "keyOf" | "showObject">,
  lists: ObjectLists,
  thing: PlacedThing | undefined,
): MenuItem[] {
  const { chosen, things } = editor;
  const none = chosen.numbers.length === 0;
  const about: MenuItem[] = thing
    ? [
        { name: t("terrain.properties"), run: editor.editValues },
        { ...placesMore(editor, thing), note: shell.keyOf("placeMore") },
        { name: t("terrain.chooseLike"), run: () => things.chooseLike(thing) },
        { ...showsObject(shell, lists, thing), note: shell.keyOf("showThingObject") },
        "line",
      ]
    : [];
  return [
    ...about,
    { name: t("menu.cut"), note: shell.keyOf("cutThings"), off: none, run: things.cut },
    { name: t("menu.copy"), note: shell.keyOf("copy"), off: none, run: things.copy },
    { name: t("menu.paste"), note: shell.keyOf("paste"), run: things.paste },
    {
      name: t("terrain.duplicate"),
      note: shell.keyOf("duplicateThings"),
      off: !things.canDuplicate,
      run: things.duplicate,
    },
    "line",
    { name: t("terrain.hide"), note: shell.keyOf("hideThings"), off: none, run: things.hide },
    {
      name: t("terrain.remove"),
      note: shell.keyOf("deleteObject"),
      off: none && chosen.mark === null,
      danger: true,
      run: editor.remove,
    },
  ];
}

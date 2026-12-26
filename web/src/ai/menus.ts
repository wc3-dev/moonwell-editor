/** The menus of an AI, of a group and of the lines selected. */
import type { AiEntryView } from "../bridge/index.ts";
import { type MenuItem, t } from "../controls/index.ts";
import type { AiEditor } from "./editor.svelte.ts";
import { raceNames, races } from "./texts.ts";

/** A new AI of each race. */
export function newMenu(editor: AiEditor): MenuItem[] {
  return races.map((race) => ({ name: raceNames[race], run: () => editor.create(race) }));
}

export function aiMenu(editor: AiEditor, entry: AiEntryView): MenuItem[] {
  // What cannot be read has nothing to copy.
  const off = entry.name === "" && entry.problem !== null;
  const more: MenuItem[] = entry.inMap
    ? [
        "line",
        {
          name: t("ai.removeDo"),
          danger: true,
          run: () => editor.removeFromMap(entry),
        },
      ]
    : ["line", { name: t("ai.close"), run: () => editor.close(entry) }];
  const add: MenuItem[] = entry.inMap
    ? []
    : [
        { name: t("ai.add.map"), note: editor.keyOf("addAi"), run: () => editor.addToMap(entry) },
        "line",
      ];
  return [
    ...add,
    { name: t("ai.copy"), note: editor.keyOf("copyAi"), off, run: editor.copy },
    { name: t("ai.export"), note: editor.keyOf("exportAi"), off, run: editor.exportScript },
    ...more,
  ];
}

/** The menu of a group in the contents, by its number. */
export function groupMenu(editor: AiEditor, group: number): MenuItem[] {
  return [
    {
      name: t("ai.rename"),
      note: editor.keyOf("rename"),
      off: editor.readOnly,
      run: () => {
        editor.here.renaming = group;
      },
    },
    {
      name: t("ai.delete"),
      danger: true,
      off: editor.readOnly,
      run: () => editor.removeGroup(group),
    },
  ];
}

export function linesMenu(editor: AiEditor): MenuItem[] {
  const { place, line, lines, list } = editor;
  const off = !place || lines.length === 0;
  const open: MenuItem[] =
    list === "groups"
      ? [
          {
            name: t("ai.openGroup"),
            note: "Enter",
            off: line === null,
            run: () => line !== null && editor.openGroup(line),
          },
          "line",
        ]
      : list === "conditions"
        ? [
            {
              name: t("ai.rename"),
              note: editor.keyOf("rename"),
              off: off || line === null,
              run: () => editor.askName(),
            },
            "line",
          ]
        : [];
  return [
    ...open,
    {
      name: t("ai.moveUp"),
      note: editor.keyOf("lineUp"),
      off: !editor.canMove(-1),
      run: () => editor.moveBy(-1),
    },
    {
      name: t("ai.moveDown"),
      note: editor.keyOf("lineDown"),
      off: !editor.canMove(1),
      run: () => editor.moveBy(1),
    },
    {
      name: t("ai.duplicate"),
      note: editor.keyOf("duplicateLine"),
      off,
      run: editor.duplicate,
    },
    "line",
    {
      name: t("ai.delete"),
      note: editor.keyOf("deleteObject"),
      danger: true,
      off,
      run: () => editor.remove(),
    },
  ];
}

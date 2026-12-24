import Boxes from "@lucide/svelte/icons/boxes";
import { objectRules } from "../bridge/index.ts";
import { type Command, type Shell, type Subject, t, tCount, view } from "../controls/index.ts";
import { kindLooks, type ObjectLists } from "../lists/index.ts";
import { ObjectEditor } from "./editor.svelte.ts";
import KindsBar from "./KindsBar.svelte";
import ObjectsPage from "./ObjectsPage.svelte";

/** The map's objects as a subject: each kind's tree, and the fields of the object picked in it. */
export function objects(shell: Shell, lists: ObjectLists): Subject {
  const editor = new ObjectEditor(shell, lists);
  return {
    page: {
      id: "showObjects",
      keys: ["F6"],
      name: t("objects.page"),
      icon: Boxes,
      view: view(ObjectsPage, { editor, shell }),
      tools: view(KindsBar, { editor }),
    },
    commands: commandsOf(editor),
    showObject: (kind, id) => editor.open(kind, id),
    changed: ({ parts }) =>
      parts.objects?.changes ? tCount("objects.changed", parts.objects.changes) : "",
    facts: () => [{ name: t("objects.custom"), value: customOnes(lists) }],
  };
}

/** How many custom objects the map has of each kind, such as `Units: 12, Items: 3`. */
function customOnes(lists: ObjectLists): string {
  const all = objectRules.kinds.map((kind) => ({ kind, list: lists.of(kind) }));
  if (all.some(({ list }) => !list)) return t("objects.custom.counting");
  const counts = all.flatMap(({ kind, list }) => {
    const count = list?.filter((entry) => entry.baseId !== null).length ?? 0;
    return count > 0 ? [t("objects.custom.count", { kind: kindLooks[kind].name, count })] : [];
  });
  return counts.join(", ") || t("objects.custom.none");
}

function commandsOf(editor: ObjectEditor): Command[] {
  const { panel, actions } = editor;
  const shows = () => editor.object !== null;
  return [
    {
      id: "newObject",
      name: t("command.newObject"),
      keys: ["Ctrl+Shift+N"],
      run: actions.startNew,
    },
    {
      id: "copyObject",
      name: t("command.copyObject"),
      keys: ["Ctrl+Shift+D"],
      ready: shows,
      run: actions.copyNow,
    },
    {
      id: "copy",
      name: t("command.copy"),
      keys: ["Ctrl+C"],
      ready: shows,
      boxHasIt: true,
      panelHasIt: true,
      run: editor.copy,
    },
    {
      id: "paste",
      name: t("command.paste"),
      keys: ["Ctrl+V"],
      boxHasIt: true,
      panelHasIt: true,
      run: editor.paste,
    },
    { id: "rename", name: t("command.rename"), keys: ["F2"], ready: shows, run: editor.rename },
    {
      id: "deleteObject",
      name: t("command.delete"),
      keys: ["Delete"],
      ready: shows,
      boxHasIt: true,
      panelHasIt: true,
      run: actions.askDelete,
    },
    {
      id: "filterFields",
      name: t("command.filterFields"),
      keys: ["Ctrl+F"],
      ready: shows,
      run: panel.focusFilter,
    },
    {
      id: "fieldIds",
      name: t("command.fieldIds"),
      keys: ["Ctrl+D"],
      run: () => {
        panel.showIds = !panel.showIds;
      },
    },
    {
      id: "changedOnly",
      name: t("command.changedOnly"),
      keys: [],
      run: () => {
        panel.changedOnly = !panel.changedOnly;
      },
    },
    { id: "clearFilters", name: t("command.clearFilters"), keys: [], run: panel.clearFilters },
    { id: "collapseAll", name: t("command.collapseAll"), keys: [], run: panel.closeAll },
    { id: "expandAll", name: t("command.expandAll"), keys: [], run: panel.openAll },
    ...objectRules.kinds.map((kind) => ({
      id: `kind${kind.charAt(0).toUpperCase()}${kind.slice(1)}`,
      name: t("command.showKind", { kind: kindLooks[kind].many }),
      keys: [],
      run: () => editor.openKind(kind),
    })),
  ];
}

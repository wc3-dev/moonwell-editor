import Boxes from "@lucide/svelte/icons/boxes";
import { objectRules } from "../bridge/index.ts";
import { type Command, type Shell, type Subject, t, view } from "../controls/index.ts";
import { kindLooks, type ObjectLists } from "../lists/index.ts";
import { ObjectEditor } from "./editor.svelte.ts";
import ObjectsContents from "./ObjectsContents.svelte";
import ObjectsInspector from "./ObjectsInspector.svelte";
import ObjectsStage from "./ObjectsStage.svelte";
import ObjectsToolbar from "./ObjectsToolbar.svelte";

/** The map's objects as a subject: each kind's tree, and the fields of the object picked in it. */
export function objects(shell: Shell, lists: ObjectLists): Subject {
  const editor = new ObjectEditor(shell, lists);
  return {
    page: {
      id: "showObjects",
      keys: ["F6"],
      name: t("objects.page"),
      short: t("objects.pageShort"),
      icon: Boxes,
      toolbar: view(ObjectsToolbar, { editor, shell }),
      contents: view(ObjectsContents, { editor }),
      stage: view(ObjectsStage, { editor }),
      inspector: view(ObjectsInspector, { editor, shell }),
    },
    commands: commandsOf(editor),
    showObject: (kind, id) => editor.open(kind, id),
    changed: ({ parts }) => (parts.objects?.changes ? t("objects.changed") : ""),
  };
}

function commandsOf(editor: ObjectEditor): Command[] {
  const { panel, actions } = editor;
  const shows = () => editor.object !== null;
  return [
    {
      id: "newObject",
      menu: "edit.2",
      name: t("command.newObject"),
      keys: ["Ctrl+Shift+N"],
      run: actions.startNew,
    },
    {
      id: "copyObject",
      menu: "edit.2",
      name: t("command.copyObject"),
      keys: ["Ctrl+Shift+D"],
      ready: shows,
      run: actions.copyNow,
    },
    {
      id: "copy",
      menu: "edit.3",
      name: t("command.copy"),
      keys: ["Ctrl+C"],
      ready: shows,
      boxHasIt: true,
      panelHasIt: true,
      run: editor.copy,
    },
    {
      id: "paste",
      menu: "edit.3",
      name: t("command.paste"),
      keys: ["Ctrl+V"],
      boxHasIt: true,
      panelHasIt: true,
      run: editor.paste,
    },
    {
      id: "rename",
      menu: "edit.3",
      name: t("command.rename"),
      keys: ["F2"],
      ready: shows,
      run: editor.rename,
    },
    {
      id: "deleteObject",
      menu: "edit.3",
      name: t("command.delete"),
      keys: ["Delete"],
      ready: shows,
      boxHasIt: true,
      panelHasIt: true,
      run: actions.askDelete,
    },
    {
      id: "filterFields",
      menu: "view.3",
      name: t("command.filterFields"),
      keys: ["Ctrl+F"],
      ready: shows,
      run: panel.focusFilter,
    },
    {
      id: "fieldIds",
      menu: "view.3",
      name: t("command.fieldIds"),
      keys: ["Ctrl+D"],
      run: () => {
        panel.showIds = !panel.showIds;
      },
    },
    {
      id: "resetField",
      menu: "edit.4",
      name: t("command.resetField"),
      keys: ["Ctrl+R"],
      ready: () => panel.canReset,
      run: panel.resetSelected,
    },
    {
      id: "changedOnly",
      menu: "view.3",
      name: t("command.changedOnly"),
      keys: [],
      run: () => {
        panel.changedOnly = !panel.changedOnly;
      },
    },
    {
      id: "clearFilters",
      menu: "view.3",
      name: t("command.clearFilters"),
      keys: [],
      run: panel.clearFilters,
    },
    {
      id: "collapseAll",
      menu: "view.4",
      name: t("command.collapseAll"),
      keys: [],
      run: panel.closeAll,
    },
    { id: "expandAll", menu: "view.4", name: t("command.expandAll"), keys: [], run: panel.openAll },
    ...objectRules.kinds.map((kind) => ({
      id: `kind${kind.charAt(0).toUpperCase()}${kind.slice(1)}`,
      name: t("command.showKind", { kind: kindLooks[kind].many }),
      keys: [],
      menu: "view.5" as const,
      run: () => editor.openKind(kind),
    })),
  ];
}

/** The menus of the tree's items and of a trigger's functions. */
import type {
  FunctionKind,
  FunctionPlace,
  FunctionView,
  TreeItem,
  TriggerItemKind,
  TriggerView,
} from "../bridge/index.ts";
import { type Icon, icons, type MenuItem, t } from "../controls/index.ts";
import { isScript } from "../scripts/index.ts";
import type { TriggerEditor } from "./editor.svelte.ts";
import { placeBeside, spotOf } from "./functions.ts";

/** What the user can make: a button above the tree, an entry of the menus, and a command. */
export const newItems: {
  kind: TriggerItemKind;
  name: string;
  icon: Icon;
  command: string;
}[] = [
  {
    kind: "category",
    name: t("triggers.new.category"),
    icon: icons.folderPlus,
    command: "newCategory",
  },
  {
    kind: "trigger",
    name: t("triggers.new.trigger"),
    icon: icons.plus,
    command: "newTrigger",
  },
  {
    kind: "script",
    name: t("triggers.new.script"),
    icon: icons.fileCode,
    command: "newScript",
  },
  {
    kind: "comment",
    name: t("triggers.new.comment"),
    icon: icons.commentPlus,
    command: "newComment",
  },
  {
    kind: "variable",
    name: t("triggers.new.variable"),
    icon: icons.variable,
    command: "newVariable",
  },
];

/** The commands that add a function of a kind to the trigger selected. */
export const addCommands = { event: "newEvent", condition: "newCondition", action: "newAction" };

/** The name of the button that adds a function of a kind. */
export function addsName(kind: FunctionKind): string {
  if (kind === "event") return t("triggers.addEvent");
  return kind === "condition" ? t("triggers.addCondition") : t("triggers.addAction");
}

function making(editor: TriggerEditor): MenuItem[] {
  const off = editor.readOnly;
  return newItems.map(({ kind, name, command }) => ({
    name,
    note: editor.keyOf(command),
    off,
    run: () => editor.items.add(kind),
  }));
}

/** The menu of an item, in the tree or at the top of the stage. */
export function itemMenu(editor: TriggerEditor, item: TreeItem): MenuItem[] {
  const off = editor.readOnly;
  const inEditor = { name: t("triggers.openScript"), run: () => editor.openScript(item.id) };
  const open: MenuItem[] = isScript(item) ? [inEditor, "line"] : [];
  if (item.kind === "root") return [...open, ...making(editor)];
  return [
    ...open,
    ...making(editor),
    "line",
    {
      name: t("triggers.rename"),
      note: editor.keyOf("rename"),
      off,
      run: () => editor.items.startRename(item),
    },
    {
      name: t("triggers.delete"),
      note: editor.keyOf("deleteObject"),
      danger: true,
      off,
      run: () => void editor.items.askDelete(item),
    },
  ];
}

/** The menu of the key that makes something new. */
export function newMenu(editor: TriggerEditor): MenuItem[] {
  const [category, ...others] = making(editor);
  return category ? [...others, category] : others;
}

export function functionMenu(
  editor: TriggerEditor,
  trigger: TriggerView,
  function_: FunctionView,
): MenuItem[] {
  const off = editor.readOnly;
  const { functions, copied } = editor;
  const { id } = trigger;
  const { path, kind } = function_;
  const isOn = functions.isOn(id, function_);
  const pasteAfter = () => {
    // Others may have come or gone since the menu opened.
    const spot = spotOf(editor.triggerOf(id) ?? trigger, path);
    if (spot) void functions.paste(id, placeBeside(spot, true));
  };
  return [
    {
      name: t("triggers.changeFunction"),
      off,
      run: () => functions.askChange(id, function_),
    },
    "line",
    { name: t("triggers.copy"), run: () => functions.copy(id, function_) },
    { name: t("triggers.paste"), off: off || copied !== kind, run: pasteAfter },
    "line",
    {
      name: isOn ? t("triggers.disable") : t("triggers.enable"),
      off,
      run: () => functions.enable(id, function_, !isOn),
    },
    "line",
    {
      name: t("triggers.delete"),
      danger: true,
      off,
      run: () => functions.delete(id, path),
    },
  ];
}

/** The menu of the title of a list of functions: a trigger's own of a kind or, with its place, the block of a function. */
export function listMenu(
  editor: TriggerEditor,
  trigger: number,
  kind: FunctionKind,
  place: FunctionPlace = {},
): MenuItem[] {
  const off = editor.readOnly;
  const { functions, copied } = editor;
  return [
    { name: addsName(kind), off, run: () => functions.askNew(trigger, kind, place) },
    {
      name: t("triggers.paste"),
      off: off || copied !== kind,
      run: () => functions.paste(trigger, place),
    },
  ];
}

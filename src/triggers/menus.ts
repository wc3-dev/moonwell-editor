/** The menus of the tree's items, the cards, the grid, and the functions on the cards. */
import FileCode from "@lucide/svelte/icons/file-code";
import FolderPlus from "@lucide/svelte/icons/folder-plus";
import MessageSquarePlus from "@lucide/svelte/icons/message-square-plus";
import Plus from "@lucide/svelte/icons/plus";
import SquareFunction from "@lucide/svelte/icons/square-function";
import type {
  CardView,
  FunctionKind,
  FunctionPlace,
  FunctionView,
  TreeItem,
  TriggerItemKind,
  TriggerView,
} from "../bridge/index.ts";
import { type Icon, type MenuItem, t } from "../controls/index.ts";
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
    icon: FolderPlus,
    command: "newCategory",
  },
  {
    kind: "trigger",
    name: t("triggers.new.trigger"),
    icon: Plus,
    command: "newTrigger",
  },
  {
    kind: "script",
    name: t("triggers.new.script"),
    icon: FileCode,
    command: "newScript",
  },
  {
    kind: "comment",
    name: t("triggers.new.comment"),
    icon: MessageSquarePlus,
    command: "newComment",
  },
  {
    kind: "variable",
    name: t("triggers.new.variable"),
    icon: SquareFunction,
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

/** The menu of an item, in the tree or, with its card, on the grid. */
export function itemMenu(editor: TriggerEditor, item: TreeItem, card?: CardView): MenuItem[] {
  const off = editor.readOnly;
  const opens = isScript(item) || (item.kind === "trigger" && editor.opened?.id !== item.id);
  const name = t(isScript(item) ? "triggers.openScript" : "triggers.openTrigger");
  const open: MenuItem[] = opens ? [{ name, run: () => editor.open(item.id) }, "line"] : [];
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
    ...(card?.trigger ? ofTrigger(editor, card, card.trigger) : []),
    {
      name: t("triggers.delete"),
      note: editor.keyOf("deleteObject"),
      danger: true,
      off,
      run: () => void editor.items.askDelete(item),
    },
  ];
}

/** What only the card of a trigger offers. */
function ofTrigger(
  editor: TriggerEditor,
  { place }: CardView,
  { id, kind, runOnInit }: TriggerView,
): MenuItem[] {
  const off = editor.readOnly;
  const comment: MenuItem = {
    name: t("triggers.comment"),
    off,
    run: () => {
      const { here, places } = editor;
      here.commenting[id] = true;
      here.asksComment = id;
      if (place?.folded) void places.fold(id, false, [{ id, x: place.x, y: place.y }]);
    },
  };
  const atStart: MenuItem = {
    name: t("triggers.runOnInit"),
    note: runOnInit ? "✓" : "",
    off,
    run: () => editor.items.setOptions(id, { runOnInit: !runOnInit }),
  };
  if (kind === "custom") return [comment, atStart];
  return kind === "trigger" ? [comment] : [];
}

/** The menu of the grid beside its cards, and of the key that makes something new. */
export function gridMenu(editor: TriggerEditor): MenuItem[] {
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
  const { path, kind, enabled } = function_;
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
      name: enabled ? t("triggers.disable") : t("triggers.enable"),
      off,
      run: () => functions.enable(id, path, !enabled),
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

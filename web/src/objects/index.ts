import { editorIcons, type PageSubject, type Shell, t, view } from "../controls/index.ts";
import type { ObjectLists } from "../lists/index.ts";
import { commandsOf } from "./commands.ts";
import { ObjectEditor } from "./editor.svelte.ts";
import ObjectsContents from "./ObjectsContents.svelte";
import ObjectsInspector from "./ObjectsInspector.svelte";
import ObjectsStage from "./ObjectsStage.svelte";
import ObjectsToolbar from "./ObjectsToolbar.svelte";

/** The map's objects as a subject: each kind's tree, and the fields of the object picked in it. */
export function objects(shell: Shell, lists: ObjectLists): PageSubject {
  const editor = new ObjectEditor(shell, lists);
  return {
    page: {
      id: "showObjects",
      keys: ["Ctrl+3"],
      name: t("objects.page"),
      short: t("objects.pageShort"),
      icon: editorIcons.objects,
      place: editor.placeNow,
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

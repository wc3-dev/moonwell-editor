import Boxes from "@lucide/svelte/icons/boxes";
import { page, type Shell, type Subject, t } from "../controls/index.ts";
import type { ObjectLists } from "../lists/index.ts";
import ObjectsPage from "./ObjectsPage.svelte";
import { ObjectEditor } from "./objects.svelte.ts";

/** The map's objects as a subject: the tree of a kind, and the fields of the object picked in it. */
export function objects(shell: Shell, lists: ObjectLists): Subject {
  const editor = new ObjectEditor(shell, lists);
  return {
    page: page(t("objects.page"), Boxes, ObjectsPage, { editor }),
    commands: [
      {
        id: "fieldIds",
        name: t("command.fieldIds"),
        keys: ["Ctrl+D"],
        run: () => {
          editor.showIds = !editor.showIds;
        },
      },
    ],
  };
}

import { editorIcons, type PageSubject, type Shell, t, view } from "../controls/index.ts";
import type { ObjectLists } from "../lists/index.ts";
import type { SharedCode } from "../scripts/index.ts";
import AiContents from "./AiContents.svelte";
import AiInspector from "./AiInspector.svelte";
import AiShelf from "./AiShelf.svelte";
import AiStage from "./AiStage.svelte";
import AiToolbar from "./AiToolbar.svelte";
import { commandsOf } from "./commands.ts";
import { AiEditor } from "./editor.svelte.ts";

/**
 * The computer players' AIs as a subject: those in the map and in files of World Editor's AI Editor (.wai), and the map's scripts (.ai)
 * that were made of none.
 */
export function ai(shell: Shell, lists: ObjectLists, code: SharedCode): PageSubject {
  const editor = new AiEditor(shell, lists, code);
  const shelf = view(AiShelf, { editor });
  return {
    of: "map",
    page: {
      id: "showAi",
      keys: ["Ctrl+7"],
      name: t("ai.page"),
      short: t("ai.pageShort"),
      icon: editorIcons.ai,
      place: editor.placeNow,
      toolbar: view(AiToolbar, { editor }),
      contents: view(AiContents, { editor }),
      stage: view(AiStage, { editor }),
      // A part that is no list, or of an AI that is only looked at, has nothing to add.
      get shelf() {
        return editor.place ? shelf : undefined;
      },
      inspector: view(AiInspector, { editor }),
    },
    commands: commandsOf(editor, shell),
    changed: ({ parts }) => (parts.ai?.changes ? t("ai.changed") : ""),
  };
}

import {
  type Command,
  editorIcons,
  type Shell,
  type Subject,
  type TextKey,
  t,
  view,
} from "../controls/index.ts";
import type { ObjectLists } from "../lists/index.ts";
import AiContents from "./AiContents.svelte";
import AiInspector from "./AiInspector.svelte";
import AiShelf from "./AiShelf.svelte";
import AiStage from "./AiStage.svelte";
import AiToolbar from "./AiToolbar.svelte";
import { AiEditor } from "./editor.svelte.ts";

/** The computer players' AIs as a subject: those in the map and in files of World Editor's AI Editor (.wai). */
export function ai(shell: Shell, lists: ObjectLists): Subject {
  const editor = new AiEditor(shell, lists);
  const command = (
    id: string,
    menu: Command["menu"],
    name: TextKey,
    run: () => unknown,
    ready: () => boolean,
    keys: string[] = [],
  ): Command => ({
    id,
    ...(menu ? { menu } : {}),
    name: t(name),
    keys,
    ready,
    boxHasIt: true,
    panelHasIt: true,
    run,
  });
  const chosen = () => editor.place !== null && editor.lines.length > 0;
  const groupAt = () => {
    if (editor.readOnly) return null;
    if (editor.group) return editor.group.id;
    const line = editor.list === "groups" ? editor.line : null;
    return line === null ? null : (editor.ai?.groups[line]?.id ?? null);
  };
  const conditionAt = () => editor.place?.list === "conditions" && editor.line !== null;
  const shelf = view(AiShelf, { editor });
  return {
    page: {
      id: "showAi",
      keys: ["F8"],
      name: t("ai.page"),
      short: t("ai.pageShort"),
      icon: editorIcons.ai,
      toolbar: view(AiToolbar, { editor }),
      contents: view(AiContents, { editor }),
      stage: view(AiStage, { editor }),
      // A part that is no list, or of an AI that is only looked at, has nothing to add.
      get shelf() {
        return editor.place ? shelf : undefined;
      },
      inspector: view(AiInspector, { editor }),
    },
    commands: [
      command("openAi", "file.2", "command.openAi", editor.open, () => shell.map !== null),
      command(
        "addAi",
        "file.2",
        "command.addAi",
        () => editor.addToMap(),
        () => editor.canAdd,
      ),
      command("copyAi", "file.2", "command.copyAi", editor.copy, () => editor.ai !== null),
      command(
        "exportAi",
        "file.2",
        "command.exportAi",
        editor.exportScript,
        () => editor.ai !== null,
      ),
      command(
        "rename",
        "edit.3",
        "command.rename",
        () => {
          if (conditionAt()) editor.askName();
          else editor.here.renaming = groupAt();
        },
        () => conditionAt() || groupAt() !== null,
        ["F2"],
      ),
      command("deleteObject", "edit.3", "command.delete", () => editor.remove(), chosen, [
        "Delete",
      ]),
      command("duplicateLine", "edit.3", "command.duplicateLine", editor.duplicate, chosen, [
        "Ctrl+D",
      ]),
      command(
        "lineUp",
        "edit.4",
        "command.lineUp",
        () => editor.moveBy(-1),
        () => editor.canMove(-1),
        ["Alt+ArrowUp"],
      ),
      command(
        "lineDown",
        "edit.4",
        "command.lineDown",
        () => editor.moveBy(1),
        () => editor.canMove(1),
        ["Alt+ArrowDown"],
      ),
    ],
    changed: ({ parts }) => (parts.ai?.changes ? t("ai.changed") : ""),
  };
}

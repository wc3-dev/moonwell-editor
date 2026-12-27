import { type Command, type Shell, t } from "../controls/index.ts";
import type { AiEditor } from "./editor.svelte.ts";

/** The page's commands. */
export function commandsOf(editor: AiEditor, shell: Pick<Shell, "map">): Command[] {
  return [...fileCommands(editor, shell), ...lineCommands(editor)].map((command) => ({
    ...command,
    boxHasIt: true,
    panelHasIt: true,
  }));
}

/** What is done with an AI as a whole. */
function fileCommands(editor: AiEditor, shell: Pick<Shell, "map">): Command[] {
  const { files } = editor;
  const hasAi = () => editor.ai !== null;
  return [
    {
      id: "openAi",
      menu: "file.2",
      name: t("command.openAi"),
      keys: [],
      ready: () => shell.map !== null,
      run: files.open,
    },
    {
      id: "closeAi",
      menu: "file.2",
      name: t("command.closeAi"),
      keys: [],
      ready: () => files.isBeside,
      run: () => editor.entry && files.close(editor.entry),
    },
    {
      id: "addAi",
      menu: "file.2",
      name: t("command.addAi"),
      keys: [],
      ready: () => files.isBeside,
      run: () => files.addToMap(),
    },
    {
      id: "removeAi",
      menu: "file.2",
      name: t("command.removeAi"),
      keys: [],
      ready: () => editor.entry?.inMap === true,
      run: () => editor.entry && files.removeFromMap(editor.entry),
    },
    {
      id: "copyAi",
      menu: "file.2",
      name: t("command.copyAi"),
      keys: [],
      ready: hasAi,
      run: files.copy,
    },
    {
      id: "exportAi",
      menu: "file.2",
      name: t("command.exportAi"),
      keys: [],
      ready: hasAi,
      run: files.exportScript,
    },
  ];
}

/** What is done with the lines selected of the list on the stage. */
function lineCommands(editor: AiEditor): Command[] {
  const { lines } = editor;
  const hasLines = () => editor.place !== null && lines.chosen.length > 0;
  return [
    {
      id: "rename",
      menu: "edit.3",
      name: t("command.rename"),
      keys: ["F2"],
      ready: () => onCondition(editor) || groupAt(editor) !== null,
      run: () => {
        const group = groupAt(editor);
        if (onCondition(editor)) editor.condition.askName();
        else if (group !== null) editor.renameGroup(group);
      },
    },
    {
      id: "deleteObject",
      menu: "edit.3",
      name: t("command.delete"),
      keys: ["Delete"],
      ready: hasLines,
      run: () => lines.remove(),
    },
    {
      id: "duplicateLine",
      menu: "edit.3",
      name: t("command.duplicateLine"),
      keys: ["Ctrl+D"],
      ready: hasLines,
      run: lines.duplicate,
    },
    {
      id: "lineUp",
      menu: "edit.4",
      name: t("command.lineUp"),
      keys: ["Alt+ArrowUp"],
      ready: () => lines.canMove(-1),
      run: () => lines.moveBy(-1),
    },
    {
      id: "lineDown",
      menu: "edit.4",
      name: t("command.lineDown"),
      keys: ["Alt+ArrowDown"],
      ready: () => lines.canMove(1),
      run: () => lines.moveBy(1),
    },
  ];
}

/** Whether the line selected is a condition with a name, which can be given another. */
const onCondition = ({ lines, place }: AiEditor): boolean =>
  place?.list === "conditions" && lines.one !== null;

/** The group that can be given another name, by its number: the one opened, or the one selected in the list of them. */
function groupAt({ ai, group, lines, list, readOnly }: AiEditor): number | null {
  if (readOnly) return null;
  if (group) return group.id;
  const line = list === "groups" ? lines.one : null;
  return line === null ? null : (ai?.groups[line]?.id ?? null);
}

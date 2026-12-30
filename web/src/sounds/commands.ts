import { type Command, t } from "../controls/index.ts";
import type { SoundEditor } from "./editor.svelte.ts";

/** The page's commands. */
export function commandsOf(editor: SoundEditor): Command[] {
  const canUse = () => editor.editable && editor.paths.length > 0;
  const isChosen = () => editor.editable && editor.sounds.length > 0;
  return [
    {
      id: "useAsSound",
      menu: "edit.2",
      name: t("command.useAsSound"),
      keys: [],
      ready: canUse,
      run: () => editor.use(false),
    },
    {
      id: "useAsMusic",
      menu: "edit.2",
      name: t("command.useAsMusic"),
      keys: [],
      ready: canUse,
      run: () => editor.use(true),
    },
    {
      id: "importFiles",
      menu: "edit.2",
      name: t("command.importFiles"),
      keys: ["Ctrl+I"],
      ready: () => editor.canImport,
      run: editor.import,
    },
    {
      id: "replaceFile",
      menu: "edit.2",
      name: t("command.replaceFile"),
      keys: [],
      ready: () => editor.canReplace,
      run: editor.replace,
    },
    {
      id: "rename",
      menu: "edit.3",
      name: t("command.rename"),
      keys: ["F2"],
      ready: () => editor.editable && editor.singleChosen !== undefined,
      run: editor.startRename,
    },
    {
      id: "deleteObject",
      menu: "edit.3",
      name: t("command.delete"),
      keys: ["Delete"],
      ready: isChosen,
      boxHasIt: true,
      panelHasIt: true,
      run: editor.askDelete,
    },
    {
      id: "playSound",
      menu: "edit.4",
      name: t("command.playSound"),
      keys: ["Space"],
      ready: () => editor.playing.canPlay,
      boxHasIt: true,
      panelHasIt: true,
      once: true,
      run: editor.playing.play,
    },
    {
      id: "filterContents",
      menu: "view.3",
      name: t("command.filterContents"),
      keys: ["Ctrl+F"],
      run: editor.filterContents,
    },
  ];
}

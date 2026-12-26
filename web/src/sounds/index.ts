import { type Command, editorIcons, type Shell, type Subject, t, view } from "../controls/index.ts";
import { SoundEditor } from "./editor.svelte.ts";
import SoundsContents from "./SoundsContents.svelte";
import SoundsInspector from "./SoundsInspector.svelte";
import SoundsStage from "./SoundsStage.svelte";
import SoundsToolbar from "./SoundsToolbar.svelte";

/** The map's sounds and music as a subject, with the files of the game's and the map's that can become one. */
export function sounds(shell: Shell): Subject {
  const editor = new SoundEditor(shell);
  return {
    page: {
      id: "showSounds",
      keys: ["F5"],
      name: t("sounds.page"),
      short: t("sounds.pageShort"),
      icon: editorIcons.sound,
      toolbar: view(SoundsToolbar, { editor }),
      contents: view(SoundsContents, { editor }),
      stage: view(SoundsStage, { editor }),
      inspector: view(SoundsInspector, { editor }),
    },
    commands: commandsOf(editor),
    changed: ({ parts }) => (parts.sounds?.changes ? t("sounds.changed") : ""),
  };
}

function commandsOf(editor: SoundEditor): Command[] {
  const canUse = () => editor.editable && editor.paths.length > 0;
  const isChosen = () => editor.editable && editor.sounds.length > 0;
  return [
    {
      id: "useAsSound",
      menu: "edit.2",
      name: t("command.useAsSound"),
      keys: ["Ctrl+U"],
      ready: canUse,
      panelHasIt: true,
      run: () => editor.use(false),
    },
    {
      // World Editor's key.
      id: "useAsMusic",
      menu: "edit.2",
      name: t("command.useAsMusic"),
      keys: ["Ctrl+M"],
      ready: canUse,
      panelHasIt: true,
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
      ready: () => editor.editable && editor.sounds.length === 1,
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
      ready: () => editor.canPlay,
      boxHasIt: true,
      panelHasIt: true,
      run: editor.play,
    },
  ];
}

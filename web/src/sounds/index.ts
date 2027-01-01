import { editorIcons, type PageSubject, type Shell, t, view } from "../controls/index.ts";
import { commandsOf } from "./commands.ts";
import { SoundEditor } from "./editor.svelte.ts";
import SoundsContents from "./SoundsContents.svelte";
import SoundsInspector from "./SoundsInspector.svelte";
import SoundsStage from "./SoundsStage.svelte";
import SoundsToolbar from "./SoundsToolbar.svelte";

/** The map's sounds and music as a subject, with the files of the game's and the map's that can become one. */
export function sounds(shell: Shell): PageSubject {
  const editor = new SoundEditor(shell);
  return {
    of: "map",
    page: {
      id: "showSounds",
      keys: ["Ctrl+4"],
      name: t("sounds.page"),
      short: t("sounds.pageShort"),
      icon: editorIcons.sound,
      place: editor.placeNow,
      toolbar: view(SoundsToolbar, { editor }),
      contents: view(SoundsContents, { editor }),
      stage: view(SoundsStage, { editor }),
      inspector: view(SoundsInspector, { editor }),
    },
    commands: commandsOf(editor),
    showSound: editor.open,
    changed: ({ parts }) => (parts.sounds?.changes ? t("sounds.changed") : ""),
  };
}

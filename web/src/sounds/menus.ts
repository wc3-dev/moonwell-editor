/** The menus of the sounds chosen, and of the files. */
import { copyText, type MenuItem, t } from "../controls/index.ts";
import type { SoundEditor } from "./editor.svelte.ts";

const playItem = ({ playing, keyOf }: SoundEditor): MenuItem => ({
  name: playing.plays ? t("sounds.stop") : t("sounds.play"),
  note: keyOf("playSound"),
  run: playing.play,
});

const replaceItem = ({ canReplace, keyOf, replace }: SoundEditor): MenuItem => ({
  name: t("command.replaceFile"),
  note: keyOf("replaceFile"),
  off: !canReplace,
  run: replace,
});

export function soundsMenu(editor: SoundEditor): MenuItem[] {
  const { editable, keyOf, sounds } = editor;
  const [first] = sounds;
  const one = sounds.length === 1 ? first : undefined;
  return [
    playItem(editor),
    "line",
    {
      name: t("menu.rename"),
      note: keyOf("rename"),
      off: !one || !editable,
      run: editor.startRename,
    },
    {
      name: t("sounds.copyScriptName"),
      off: !one,
      run: () => copyText(one?.scriptName ?? ""),
    },
    replaceItem(editor),
    {
      name: t("sounds.reset"),
      off: !editable || !sounds.some(({ changed }) => changed),
      run: editor.reset,
    },
    "line",
    {
      name: t("sounds.delete"),
      note: keyOf("deleteObject"),
      off: !editable,
      danger: true,
      run: editor.askDelete,
    },
  ];
}

export function filesMenu(editor: SoundEditor): MenuItem[] {
  const { keyOf } = editor;
  const off = !editor.editable;
  return [
    playItem(editor),
    "line",
    {
      name: t("sounds.useAsSound"),
      note: keyOf("useAsSound"),
      off,
      run: () => editor.use(false),
    },
    {
      name: t("sounds.useAsMusic"),
      note: keyOf("useAsMusic"),
      off,
      run: () => editor.use(true),
    },
    "line",
    replaceItem(editor),
  ];
}

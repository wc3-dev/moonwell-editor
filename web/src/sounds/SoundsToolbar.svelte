<script lang="ts">
/**
 * The toolbar of the sound editor: what makes a sound of the files chosen, what brings the user's own files in, and which files the
 * stage shows.
 */
import AudioLines from "@lucide/svelte/icons/audio-lines";
import FileInput from "@lucide/svelte/icons/file-input";
import Music from "@lucide/svelte/icons/music";
import Replace from "@lucide/svelte/icons/replace";
import { boxLook, nameWithKey, t } from "../controls/index.ts";
import type { SoundEditor, Source } from "./editor.svelte.ts";

let { editor }: { editor: SoundEditor } = $props();

const { here } = $derived(editor);
const off = $derived(!editor.editable || editor.paths.length === 0);

const button =
  "flex h-[22px] shrink-0 items-center gap-1 rounded-ui px-1.5 text-soft hover:bg-hover hover:text-normal disabled:opacity-45 disabled:hover:bg-transparent disabled:hover:text-soft";
const actions = $derived([
  {
    id: "useAsSound",
    name: t("sounds.useAsSound"),
    icon: AudioLines,
    off,
    run: () => editor.use(false),
  },
  { id: "useAsMusic", name: t("sounds.useAsMusic"), icon: Music, off, run: () => editor.use(true) },
  {
    id: "importFiles",
    name: t("imports.import"),
    icon: FileInput,
    off: !editor.canImport,
    run: editor.import,
  },
  {
    id: "replaceFile",
    name: t("imports.replace"),
    icon: Replace,
    off: !editor.canReplace,
    run: editor.replace,
  },
]);
const sources: { of: Source; name: string }[] = [
  { of: "sounds", name: t("sounds.sounds") },
  { of: "music", name: t("sounds.music") },
  { of: "imported", name: t("sounds.imported") },
];
</script>

<!-- A press leaves the focus where it is, so that Space plays what is chosen and does not press the button again. -->
<div class="flex shrink-0 gap-0.5" role="group" aria-label={t("sounds.new")}>
  {#each actions as { id, name, icon: Icon, off, run } (id)}
    <button
      type="button"
      class={button}
      title={nameWithKey(editor, name, id)}
      disabled={off}
      onmousedown={(event) => event.preventDefault()}
      onclick={() => void run()}
    >
      <Icon size={14} />
      {name}
    </button>
  {/each}
</div>
<div class="ml-auto flex min-w-0 max-w-[520px] flex-1 items-center justify-end gap-1">
  <input
    class="h-[22px] min-w-0 flex-1 px-2 {boxLook()}"
    placeholder={t("sounds.filterFiles")}
    aria-label={t("sounds.filterFiles")}
    spellcheck="false"
    bind:value={here.fileFilter}
    onkeydown={(event) => {
      if (event.key !== "Escape" || !here.fileFilter) return;
      event.preventDefault();
      event.stopPropagation();
      here.fileFilter = "";
    }}
  />
  <div class="flex shrink-0 gap-0.5" role="group" aria-label={t("sounds.source")}>
    {#each sources as { of, name } (of)}
      <button
        type="button"
        class="h-[22px] rounded-ui px-1.5 {of === here.source
          ? 'bg-accent-background text-accent-text'
          : 'text-soft hover:bg-hover hover:text-normal'}"
        aria-pressed={of === here.source}
        onclick={() => editor.showSource(of)}
      >
        {name}
      </button>
    {/each}
  </div>
</div>

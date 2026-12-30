<script lang="ts">
/**
 * The toolbar of the sound editor: which files the stage shows, what makes a sound of those chosen, and what brings the user's own
 * files in.
 */
import { FilterBox, icons, nameWithKey, ToolbarButton, t } from "../controls/index.ts";
import type { SoundEditor } from "./editor.svelte.ts";
import type { Source } from "./here.svelte.ts";

let { editor }: { editor: SoundEditor } = $props();

const { here } = $derived(editor);
const off = $derived(!editor.editable || editor.paths.length === 0);

const actions = $derived([
  {
    id: "useAsSound",
    name: t("sounds.useAsSound"),
    icon: icons.sound,
    off,
    run: () => editor.use(false),
  },
  {
    id: "useAsMusic",
    name: t("sounds.useAsMusic"),
    icon: icons.music,
    off,
    run: () => editor.use(true),
  },
  {
    id: "importFiles",
    name: t("imports.import"),
    icon: icons.fileInput,
    off: !editor.canImport,
    run: editor.import,
  },
]);
const sources: { of: Source; name: string }[] = [
  { of: "sounds", name: t("sounds.sounds") },
  { of: "music", name: t("sounds.music") },
  { of: "imported", name: t("sounds.imported") },
];
</script>

<div class="flex shrink-0 gap-0.5" role="group" aria-label={t("sounds.source")}>
  {#each sources as { of, name } (of)}
    <button
      type="button"
      class="h-[22px] rounded-ui px-1.5 {of === here.source
        ? 'bg-accent-background text-accent-text'
        : 'text-soft hover:bg-hover hover:text-normal'}"
      aria-pressed={of === here.source}
      onclick={() => editor.files.showSource(of)}
    >
      {name}
    </button>
  {/each}
</div>
<span class="mx-0.5 h-4 w-px shrink-0 bg-line" aria-hidden="true"></span>
<!-- A press leaves the focus where it is, so that Space plays what is chosen and does not press the button again. -->
<div class="flex shrink-0 gap-0.5" role="group" aria-label={t("sounds.new")}>
  {#each actions as { id, name, icon, off, run } (id)}
    <ToolbarButton
      {name}
      {icon}
      named="@[620px]:inline"
      title={nameWithKey(editor, name, id)}
      disabled={off}
      onmousedown={(event) => event.preventDefault()}
      onclick={() => void run()}
    />
  {/each}
</div>
<div class="ml-auto flex min-w-0 max-w-[340px] flex-1 basis-[120px] items-center justify-end">
  <FilterBox class="h-[22px] min-w-0 flex-1 px-2" label={t("sounds.filterFiles")} bind:text={here.fileFilter} />
</div>

<script lang="ts">
import FileArchive from "@lucide/svelte/icons/file-archive";
import FolderOpen from "@lucide/svelte/icons/folder-open";
import Redo2 from "@lucide/svelte/icons/redo-2";
import Save from "@lucide/svelte/icons/save";
import Undo2 from "@lucide/svelte/icons/undo-2";
import { type Icon, t } from "../controls/index.ts";
import { shownKey } from "./keys.ts";
import type { EditorShell } from "./shell.svelte.ts";

let { shell }: { shell: EditorShell } = $props();

const map = $derived(shell.map);
</script>

{#snippet button(id: string, Icon: Icon, off: boolean = false)}
  {@const command = shell.command(id)}
  {@const key = command.keys[0]}
  <button
    type="button"
    class="tool-button text-muted hover:text-normal disabled:opacity-50 disabled:hover:text-muted"
    title={key ? t("header.withKey", { name: command.name, key: shownKey(key) }) : command.name}
    aria-label={command.name}
    disabled={off || command.ready?.() === false}
    onclick={() => command.run()}
  >
    <Icon size={16} />
  </button>
{/snippet}

<header class="toolbar flex min-w-0 items-center gap-1 px-1">
  <div class="flex shrink-0 gap-0.5" role="group" aria-label={t("header.pages")}>
    {#each shell.subjects as subject (subject.page.name)}
      {@const { name, icon: Icon } = subject.page}
      {@const shows = map !== null && shell.current === subject}
      <button
        type="button"
        class="tool-button disabled:opacity-50 {shows ? 'text-accent-text' : 'text-muted'}"
        title={name}
        aria-label={name}
        aria-pressed={shows}
        disabled={!map}
        onclick={() => (shell.current = subject)}
      >
        <Icon size={16} />
      </button>
    {/each}
  </div>
  <span class="toolbar-rule h-5 w-px shrink-0" aria-hidden="true"></span>
  <span class="flex min-w-0 flex-1 items-baseline gap-2 px-2">
    {#if map}
      <!-- The map's name without the game's colour codes (|cffffcc00 ... |r). -->
      <b class="shrink-0 font-semibold text-normal">
        {(map.info.title ?? "").replace(/\|c[0-9a-f]{8}|\|r/gi, "").trim() || map.info.name}
      </b>
      <span class="truncate text-faint">{map.info.path}</span>
    {/if}
  </span>
  {@render button("undo", Undo2, map?.state.canUndo === false)}
  {@render button("redo", Redo2, map?.state.canRedo === false)}
  {@render button("save", Save)}
  <span class="toolbar-rule h-5 w-px shrink-0" aria-hidden="true"></span>
  {@render button("openFolder", FolderOpen)}
  {@render button("openArchive", FileArchive)}
</header>

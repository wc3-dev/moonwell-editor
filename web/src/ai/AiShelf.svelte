<script lang="ts">
/**
 * The shelf of the AI editor: what can be added to the list on the stage. A click adds a line after the one selected, or at
 * the end.
 */
import { FilterBox, t } from "../controls/index.ts";
import type { AiEditor } from "./editor.svelte.ts";
import LookIcon from "./LookIcon.svelte";
import { offered } from "./shelfButtons.ts";

let { editor }: { editor: AiEditor } = $props();

const { here, list, place } = $derived(editor);
const finds = $derived(list === "builds" || list === "units");
const shown = $derived(offered(editor));
</script>

<section
  class="flex min-h-0 min-w-0 flex-col gap-1.5 overflow-hidden rounded-ui bg-panel px-2 py-2"
  aria-label={t("ai.shelf")}
>
  {#if finds && place}
    {@const label = t(list === "builds" ? "ai.find" : "ai.findUnit")}
    <FilterBox class="w-full max-w-[320px] shrink-0 px-1.5" {label} bind:text={here.finds} />
  {/if}
  <div class="flex min-h-0 flex-1 flex-col gap-2 overflow-auto">
    {#each shown as { name, buttons } (name)}
      <div class="flex flex-col gap-1">
        {#if name}<span class="text-small text-muted">{name}</span>{/if}
        <div class="flex flex-wrap gap-1">
          {#each buttons as { key, look, note, add } (key)}
            <button
              type="button"
              class="flex h-[24px] max-w-[260px] items-center gap-1.5 rounded-ui bg-field px-1.5 text-soft hover:bg-hover hover:text-normal"
              aria-label={t("ai.add", { name: look.name })}
              title={note ? `${look.name} (${note})` : look.name}
              onclick={() => editor.lines.add(add)}
            >
              <LookIcon {look} />
              <span class="truncate">{look.name}</span>
            </button>
          {/each}
        </div>
      </div>
    {:else}
      {#if finds && here.finds}<p class="m-0 text-muted">{t("ai.nothingFound")}</p>{/if}
    {/each}
  </div>
</section>

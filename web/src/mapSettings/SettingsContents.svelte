<script lang="ts">
/** The contents of the map's settings: their sections. */
import { goByKey, t } from "../controls/index.ts";
import type { MapSettingsEditor } from "./editor.svelte.ts";
import { groups, type Section, sectionLooks, sections } from "./sections.ts";

let { editor }: { editor: MapSettingsEditor } = $props();

let list: HTMLDivElement | undefined = $state();

function pick(section: Section): void {
  list?.focus({ preventScroll: true });
  editor.show(section);
}

function onkeydown(event: KeyboardEvent): void {
  const to = goByKey(event, { at: sections.indexOf(editor.section), count: sections.length });
  const section = to === null ? undefined : sections[to];
  if (!section) return;
  event.preventDefault();
  editor.show(section);
}
</script>

<aside class="flex min-h-0 flex-col overflow-hidden rounded-ui bg-panel" aria-label={t("mapSettings.contents")}>
  <div
    class="min-h-0 flex-1 overflow-auto pb-1 outline-none"
    role="listbox"
    aria-label={t("mapSettings.contents")}
    tabindex="0"
    bind:this={list}
    {onkeydown}
  >
    {#each groups as { name, sections } (name)}
      <div role="group" aria-label={name}>
        <div class="flex h-[22px] items-center px-2.5 pt-1 font-semibold" role="presentation">{name}</div>
        {#each sections as section (section)}
          {@const look = sectionLooks[section]}
          {@const on = section === editor.section}
          <!-- svelte-ignore a11y_click_events_have_key_events (the list has the keys) -->
          <div
            class="flex h-[22px] items-center gap-1.5 pr-2.5 pl-4 whitespace-nowrap {on
              ? 'bg-selection text-normal [&_*]:text-inherit'
              : 'text-soft hover:bg-hover'}"
            role="option"
            aria-selected={on}
            tabindex="-1"
            onclick={() => pick(section)}
            {@attach (row) => {
              if (on) row.scrollIntoView?.({ block: "nearest" });
            }}
          >
            <span class="shrink-0 text-muted"><look.icon size={14} /></span>
            <span class="truncate">{look.name}</span>
          </div>
        {/each}
      </div>
    {/each}
  </div>
</aside>

<script lang="ts">
/** The contents of the Campaign Editor: the campaign's maps, in their order. A double click opens one. */
import { goByKey, icons, Menu, type MenuPlace, RenameInput, t } from "../controls/index.ts";
import { RowDrag } from "./dragging.svelte.ts";
import type { CampaignEditor } from "./editor.svelte.ts";
import { mapMenu } from "./menus.ts";

let { editor }: { editor: CampaignEditor } = $props();

const { here, mapAt, maps } = $derived(editor);

let list: HTMLDivElement | undefined = $state();
let menu = $state.raw<MenuPlace | null>(null);
const drag = new RowDrag(
  () => maps.length,
  (to) => void editor.moveTo(to),
);

function pick(map: string): void {
  list?.focus({ preventScroll: true });
  editor.choose({ map });
}

function onkeydown(event: KeyboardEvent): void {
  if (event.target !== list) return;
  if (event.key === "Enter") {
    event.preventDefault();
    void editor.openMap();
    return;
  }
  const to = goByKey(event, { at: mapAt, count: maps.length });
  const map = to === null ? undefined : maps[to];
  if (!map) return;
  event.preventDefault();
  editor.choose({ map: map.name });
}
</script>

<aside class="flex min-h-0 flex-col overflow-hidden rounded-ui bg-panel" aria-label={t("campaign.maps")}>
  <div class="flex h-[22px] shrink-0 items-center px-2.5 pt-1 font-semibold" role="presentation">
    {t("campaign.maps")}
    {#if maps.length > 0}
      <span class="ml-auto font-mono text-mono font-normal text-faint">{maps.length}</span>
    {/if}
  </div>
  {#if editor.data.view && maps.length === 0}
    <p class="m-0 px-2.5 pt-1 text-muted">{t("campaign.noMaps")}</p>
  {/if}
  <div
    class="min-h-0 flex-1 overflow-auto pt-0.5 pb-1 outline-none"
    role="listbox"
    aria-label={t("campaign.maps")}
    tabindex="0"
    bind:this={list}
    {onkeydown}
    ondragover={drag.overList}
    ondragleave={drag.leave}
    ondrop={drag.drop}
  >
    {#each maps as { name, size, buttons }, at (name)}
      {@const on = at === mapAt}
      <!-- svelte-ignore a11y_click_events_have_key_events (the list has the keys) -->
      <div
        class="flex h-[22px] items-center gap-1.5 pr-2.5 pl-4 whitespace-nowrap {on
          ? 'bg-selection text-normal [&_*]:text-inherit'
          : size === null
            ? 'text-warning'
            : 'text-soft hover:bg-hover'} {drag.lineAt(at)}"
        role="option"
        aria-selected={on}
        tabindex="-1"
        title={size === null ? t("campaign.missing") : undefined}
        draggable={editor.editable && here.renaming !== name}
        ondragstart={(event) => {
          pick(name);
          drag.start(event, at);
        }}
        ondragover={(event) => drag.over(event, at)}
        ondragend={drag.end}
        onclick={() => pick(name)}
        ondblclick={editor.openMap}
        oncontextmenu={(event) => {
          event.preventDefault();
          pick(name);
          menu = { x: event.clientX, y: event.clientY };
        }}
        {@attach (row) => {
          if (on) row.scrollIntoView?.({ block: "nearest" });
        }}
      >
        <span class="shrink-0 {size === null ? '' : 'text-muted'}"><icons.mapFile size={14} /></span>
        {#if here.renaming === name}
          <RenameInput
            value={name}
            label={t("campaign.mapName")}
            onname={(typed) => editor.renamed(name, typed)}
            next={() => list}
          />
        {:else}
          <span class="truncate">{name}</span>
          {#if buttons === 0}
            <span class="ml-auto shrink-0 text-small text-faint">{t("campaign.noButton")}</span>
          {/if}
        {/if}
      </div>
    {/each}
  </div>
</aside>

{#if menu}
  {#key menu}
    <Menu label={t("campaign.mapMenu")} items={mapMenu(editor)} at={menu} onclose={() => (menu = null)} />
  {/key}
{/if}

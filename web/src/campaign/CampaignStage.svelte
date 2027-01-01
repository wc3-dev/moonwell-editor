<script lang="ts">
/** The stage of the Campaign Editor: the buttons of the campaign's screen, in the order the players see them. A double click opens a button's map. */
import { goByKey, icons, Menu, type MenuPlace, t, withoutColors } from "../controls/index.ts";
import { RowDrag } from "./dragging.svelte.ts";
import type { CampaignEditor } from "./editor.svelte.ts";
import { buttonMenu } from "./menus.ts";

let { editor }: { editor: CampaignEditor } = $props();

const { buttonAt, buttons, map, maps } = $derived(editor);

let list: HTMLDivElement | undefined = $state();
let menu = $state.raw<MenuPlace | null>(null);
const drag = new RowDrag(
  () => buttons.length,
  (to) => void editor.moveTo(to),
);

function pick(button: number): void {
  list?.focus({ preventScroll: true });
  editor.choose({ button });
}

function onkeydown(event: KeyboardEvent): void {
  if (event.key === "Enter") {
    event.preventDefault();
    void editor.openMap();
    return;
  }
  const button = goByKey(event, { at: buttonAt, count: buttons.length });
  if (button === null || buttons.length === 0) return;
  event.preventDefault();
  editor.choose({ button });
}

/** What the game does not show at first, or not as any other. */
const marksOf = ({ visible, cinematic }: { visible: boolean; cinematic: boolean }) => [
  ...(cinematic ? [t("campaign.cinematic")] : []),
  ...(visible ? [] : [t("campaign.hidden")]),
];
</script>

<section class="flex min-h-0 min-w-0 flex-col overflow-hidden rounded-ui bg-panel" aria-label={t("campaign.buttons")}>
  {#if editor.problem}
    <p class="m-0 flex items-center gap-1.5 px-3 pt-2 text-warning" role="alert">
      <icons.warning size={14} class="shrink-0" />
      {editor.problem}
    </p>
  {:else if !editor.data.view}
    <p class="m-0 px-3 pt-2 text-muted">{t("mapSettings.loading")}</p>
  {:else if buttons.length === 0}
    <p class="m-0 px-3 pt-2 text-muted">
      {maps.length === 0 ? t("campaign.empty") : t("campaign.noButtons")}
    </p>
  {/if}
  <div
    class="min-h-0 flex-1 overflow-auto outline-none"
    role="listbox"
    aria-label={t("campaign.buttons")}
    tabindex="0"
    bind:this={list}
    {onkeydown}
    ondragover={drag.overList}
    ondragleave={drag.leave}
    ondrop={drag.drop}
  >
    <!-- By their place, which is what a button goes by. -->
    {#each buttons as button, at (at)}
      {@const on = at === buttonAt}
      {@const title = withoutColors(button.title)}
      <!-- svelte-ignore a11y_click_events_have_key_events (the list has the keys) -->
      <div
        class="flex items-center gap-3 border-b border-line-faint px-3 py-1.5 {on
          ? 'bg-selection'
          : 'hover:bg-hover'} {drag.lineAt(at)}"
        role="option"
        aria-selected={on}
        aria-label={title}
        tabindex="-1"
        draggable={editor.editable}
        ondragstart={(event) => {
          pick(at);
          drag.start(event, at);
        }}
        ondragover={(event) => drag.over(event, at)}
        ondragend={drag.end}
        onclick={() => pick(at)}
        ondblclick={editor.openMap}
        oncontextmenu={(event) => {
          event.preventDefault();
          pick(at);
          menu = { x: event.clientX, y: event.clientY };
        }}
        {@attach (row) => {
          if (on) row.scrollIntoView?.({ block: "nearest" });
        }}
      >
        <span class="w-5 shrink-0 text-right font-mono text-mono text-faint">{at + 1}</span>
        <span class="min-w-0 flex-1 {button.visible ? '' : 'opacity-60'}">
          <span class="block min-h-[1lh] truncate text-muted">{withoutColors(button.chapter)}</span>
          <span class="block min-h-[1lh] truncate text-title text-normal">{title}</span>
        </span>
        {#each marksOf(button) as mark (mark)}
          <span class="shrink-0 rounded-ui border border-line px-1.5 text-small text-muted">{mark}</span>
        {/each}
        <span
          class="flex w-[32%] max-w-[220px] shrink-0 items-center gap-1.5 {button.missing
            ? 'text-warning'
            : map && editor.buttonsOf(map.name).includes(at)
              ? 'text-accent-text'
              : 'text-soft'}"
          title={button.missing && button.map ? t("campaign.missing") : undefined}
        >
          {#if button.missing}<icons.warning size={14} class="shrink-0" />{:else}<icons.mapFile size={14} class="shrink-0" />{/if}
          <span class="truncate">{button.map || t("campaign.opensNone")}</span>
        </span>
      </div>
    {/each}
  </div>
</section>

{#if menu}
  {#key menu}
    <Menu label={t("campaign.buttonMenu")} items={buttonMenu(editor)} at={menu} onclose={() => (menu = null)} />
  {/key}
{/if}

<script lang="ts">
/**
 * The areas between the top bar and the status bar: contents, the stage with its toolbar, the shelf under it, and the
 * inspector. A page says what it has for each. The console has the shelf's place while it is open, and stays on the page while
 * it is not, as shells run in it. The dialogs that can open over any page are here too.
 */
import { type AreaName, holdDialogs, t } from "../controls/index.ts";
import Edge from "./Edge.svelte";
import Folds from "./Folds.svelte";
import NoCampaign from "./NoCampaign.svelte";
import StartPage from "./StartPage.svelte";
import SubjectView from "./SubjectView.svelte";
import type { EditorShell } from "./shell.svelte.ts";

let { shell }: { shell: EditorShell } = $props();

const { areas, console, page } = $derived(shell);
const shows = (area: AreaName) => page?.[area] !== undefined && !areas.isFolded(area);
const consoleShows = $derived(console?.open === true);

// While another map opens the areas and the pages' dialogs take no key and no click (`Session.opening`). What has the focus loses it
// to that, and gets it back.
holdDialogs(() => shell.session.opening);
$effect(() => {
  if (!shell.session.opening) return;
  const before = document.activeElement;
  return () => {
    if (document.activeElement !== document.body || !before?.isConnected) return;
    if (before instanceof HTMLElement) before.focus({ preventScroll: true });
  };
});

// The stage has some room in every window. The areas beside it are as wide as they were made where there is room for it.
const columns = $derived(
  [
    shows("contents") && `minmax(150px, ${areas.size("contents")}px)`,
    "minmax(320px, 1fr)",
    shows("inspector") && `minmax(180px, ${areas.size("inspector")}px)`,
  ]
    .filter(Boolean)
    .join(" "),
);
const rows = $derived(
  [
    page && "minmax(28px, auto)",
    "minmax(120px, 1fr)",
    (consoleShows || shows("shelf")) && `minmax(90px, ${areas.size("shelf")}px)`,
  ]
    .filter(Boolean)
    .join(" "),
);
</script>

<main class="grid min-h-0 min-w-0" inert={shell.session.opening} style:grid-template-columns={columns} style:grid-template-rows="minmax(0, 1fr)">
  {#if page?.contents && shows("contents")}
    <div class="relative grid min-h-0 min-w-0" data-area="contents">
      {#key page}<SubjectView view={page.contents} />{/key}
      <Edge {areas} area="contents" />
    </div>
  {/if}
  <div class="grid min-h-0 min-w-0 grid-cols-1 gap-1" style:grid-template-rows={rows}>
    {#if page}
      <div class="tool-row flex min-w-0 items-center gap-1 rounded-ui bg-panel px-1" data-area="toolbar">
        {#if shell.opened === "campaign"}
          <!-- The switch at the top has the map's pages: those of the campaign are here. -->
          <div class="flex shrink-0 items-center gap-0.5" role="group" aria-label={t("campaign.pages")}>
            {#each shell.pages as subject (subject.page.id)}
              {@const { id, icon: Icon, name, short, inCampaign = short ?? name } = subject.page}
              {@const on = shell.current === subject}
              <button
                type="button"
                class="tool-button flex h-[22px] items-center gap-1 px-1.5 {on ? 'text-accent-text' : 'text-muted hover:text-normal'}"
                aria-pressed={on}
                onclick={() => shell.show(id)}
              >
                <Icon size={14} />
                {inCampaign}
              </button>
            {/each}
            <span class="mx-1 h-4 w-px bg-line" aria-hidden="true"></span>
          </div>
        {/if}
        <!-- A page's buttons go without their texts by the room that is left here, and on to a second row when that is too little. -->
        <div class="@container flex min-w-0 flex-1 flex-wrap items-center gap-1">
          {#if page.toolbar}{#key page}<SubjectView view={page.toolbar} />{/key}{/if}
        </div>
        <Folds {shell} {page} />
      </div>
      <div class="grid min-h-0 min-w-0" data-area="stage">
        {#key page}<SubjectView view={page.stage} />{/key}
      </div>
    {:else if shell.lacksCampaign}
      <NoCampaign {shell} />
    {:else}
      <StartPage {shell} />
    {/if}
    <div class="relative min-h-0 min-w-0 {consoleShows || shows('shelf') ? 'grid' : 'hidden'}">
      {#if page?.shelf && shows("shelf")}
        <div class="min-h-0 min-w-0 {consoleShows ? 'hidden' : 'grid'}" data-area="shelf">
          {#key page}<SubjectView view={page.shelf} />{/key}
        </div>
      {/if}
      {#if console}
        <div class="min-h-0 min-w-0 {consoleShows ? 'grid' : 'hidden'}">
          <SubjectView view={console.view} />
        </div>
      {/if}
      <Edge {areas} area="shelf" />
    </div>
  </div>
  {#if page?.inspector && shows("inspector")}
    <div class="relative grid min-h-0 min-w-0" data-area="inspector">
      {#key page}<SubjectView view={page.inspector} />{/key}
      <Edge {areas} area="inspector" />
    </div>
  {/if}
</main>
{#each shell.subjects as { dialogs }, at (at)}
  {#if dialogs}<SubjectView view={dialogs} />{/if}
{/each}

<script lang="ts">
/**
 * The bottom line: a dot that says whether the map has edits that are not saved, a short message or what the mouse does, how many
 * warnings and problems there are, which the console lists, and the game's data with the tables the map reads. In the middle a mark while something loads (mdlsvensson,
 * 2026-10-28).
 */
import LoaderCircle from "@lucide/svelte/icons/loader-circle";
import TriangleAlert from "@lucide/svelte/icons/triangle-alert";
import { untrack } from "svelte";
import { onWaiting } from "../bridge/index.ts";
import { t, tCount } from "../controls/index.ts";
import { placeOf, tablesOf } from "./names.ts";
import type { EditorShell } from "./shell.svelte.ts";

let { shell }: { shell: EditorShell } = $props();

const map = $derived(shell.map);
const dirty = $derived(map?.state.dirty === true);
const saved = $derived(dirty ? shell.changed || t("status.unsaved") : t("status.saved"));
const problems = $derived(shell.problems);
const folder = $derived(shell.game.state?.folder ?? "");
const folderName = $derived(placeOf(folder).name);

// The values come from the tables of the map's data set, as World Editor's do (mdlsvensson, 2026-10-27).
const options = $derived(map?.info.options ?? null);
const tables = $derived(
  !options || options.values === "base" ? t("status.tables.base") : options.values,
);
const gameTitle = $derived.by(() => {
  if (shell.game.view !== "ready") return folder;
  const read = options
    ? t("status.gameTables", {
        dataSet: options.dataSet,
        dataVersion: options.dataVersion,
        values: tablesOf(options.values),
        objects: tablesOf(options.objects),
      })
    : t("status.gameTablesUnknown");
  return `${folder}\n${read}`;
});

// The core works on something for more than a moment, so what is quick does not make the mark flash. While one of its
// dialogs waits for the user, the window has not got the focus.
let waiting = $state(false);
let working = $state(false);
// A box sends what is typed in it also while Svelte takes it away with its page, where a plain write would throw.
$effect(() =>
  onWaiting((now) =>
    untrack(() => {
      waiting = now;
    }),
  ),
);
$effect(() => {
  working = false;
  if (!waiting) return;
  const since = performance.now();
  const timer = setInterval(() => {
    working = performance.now() - since > 150 && document.hasFocus();
  }, 50);
  return () => clearInterval(timer);
});
const loading = $derived.by(() => {
  if (!shell.game.state || shell.game.view === "loading") return t("status.loadingGame");
  if (shell.session.saving) return t("status.saving");
  return working ? t("status.loading") : "";
});

const keys = $derived({ undo: shell.keyOf("undo"), redo: shell.keyOf("redo") });

const warnings = $derived(shell.warnings);
const hint = $derived(shell.page?.hint?.() ?? "");
</script>

{#snippet counted(name: string)}
  <button
    type="button"
    class="flex shrink-0 items-center gap-1 text-warning hover:underline"
    title={t("status.showProblems")}
    onclick={() => shell.console?.showProblems()}
  >
    <TriangleAlert size={13} />
    {name}
  </button>
{/snippet}

<footer class="relative flex min-w-0 items-center gap-4 px-2 text-muted">
  {#if shell.problem}
    <span class="shrink-0 text-warning" role="alert">{shell.problem}</span>
  {/if}
  {#if map}
    <!-- Only a dot: what is not saved is in its tooltip (mdlsvensson, 2026-12-25). -->
    <span class="-m-1 shrink-0 p-1" role="img" aria-label={saved} title={saved}>
      <span class="block size-2 rounded-full {dirty ? 'bg-changed' : 'bg-line'}"></span>
    </span>
  {/if}
  <span class="flex min-w-0">
    <span
      class="truncate {shell.notice?.warn ? 'text-warning' : 'text-accent-text'}"
      title={shell.notice ? [shell.notice.text, shell.notice.more].filter(Boolean).join("\n") : undefined}
      role="status"
    >
      {shell.notice?.text ?? ""}
    </span>
    {#if !shell.notice && hint}
      <span class="truncate" title={hint}>{hint}</span>
    {:else if map && !shell.notice && keys.undo && keys.redo}
      {t("status.undoRedo", keys)}
    {/if}
  </span>
  {#if warnings.length > 0}
    {@render counted(tCount("status.warnings", warnings.length))}
  {/if}
  {#if problems.length > 0}
    {@render counted(tCount("status.problems", problems.length))}
  {/if}
  <span class="ml-auto shrink-0" title={gameTitle}>
    {#if shell.game.view === "loading"}
      {t("status.gameLoading", { folder: folderName })}
    {:else if shell.game.view === "ready"}
      {t("status.gameReady", { folder: folderName, tables })}
    {:else if shell.game.view === "failed"}
      <span class="text-warning">{t("status.gameFailed")}</span>
    {:else if shell.game.view === "missing"}
      {t("status.gameMissing")}
    {/if}
  </span>

  {#if loading}
    <span
      class="pointer-events-none absolute left-1/2 flex -translate-x-1/2 items-center gap-1.5 bg-gutter px-2 text-normal"
    >
      <LoaderCircle size={13} class="animate-spin text-accent-text" />
      {loading}
    </span>
  {/if}
</footer>

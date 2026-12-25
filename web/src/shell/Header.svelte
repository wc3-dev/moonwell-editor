<script lang="ts">
/** The bar under the title: a button for each page, and the menu. */
import MenuIcon from "@lucide/svelte/icons/menu";
import { Menu, type MenuItem, nameWithKey, t } from "../controls/index.ts";
import SubjectView from "./SubjectView.svelte";
import type { EditorShell } from "./shell.svelte.ts";

let { shell }: { shell: EditorShell } = $props();

let menu = $state.raw<HTMLElement | null>(null);

const item = (id: string, name: string, on = true): MenuItem => {
  const { ready, run } = shell.command(id);
  return { name, note: shell.keyOf(id), off: !on || ready?.() === false, run };
};
const items = $derived<MenuItem[]>([
  item("openFolder", t("menu.openFolder")),
  item("openArchive", t("menu.openArchive")),
  item("reload", t("menu.reload")),
  "line",
  shell.session.saving
    ? item("save", t("status.saving"), false)
    : item("save", t("menu.save"), shell.map?.state.dirty),
  "line",
  item("settings", t("menu.settings")),
  item("commandPalette", t("menu.commandPalette")),
  ...(shell.panel ? [item(shell.panel.toggle.id, shell.panel.name)] : []),
  item("about", t("menu.about")),
]);
</script>

<header class="toolbar flex min-w-0 items-center gap-1 px-1">
  <div class="flex shrink-0 gap-0.5" role="group" aria-label={t("header.pages")}>
    {#each shell.subjects as subject (subject.page.id)}
      {@const { id, name, icon: Icon } = subject.page}
      {@const shows = shell.page === subject.page}
      {@const empty = subject.page.empty?.() ?? ""}
      <button
        type="button"
        class="tool-button {shows
          ? 'text-accent-text'
          : 'text-muted hover:text-normal disabled:opacity-50 disabled:hover:text-muted'}"
        title={empty || nameWithKey(shell, name, id)}
        aria-label={name}
        aria-pressed={shows}
        disabled={shell.page === null || empty !== ""}
        onclick={() => shell.show(id)}
      >
        <Icon size={16} />
      </button>
    {/each}
  </div>
  {#if shell.page?.tools}
    <span class="toolbar-rule h-5 w-px shrink-0" aria-hidden="true"></span>
    {#key shell.page.tools}<SubjectView view={shell.page.tools} />{/key}
  {/if}
  <button
    type="button"
    class="dropdown tool-button ml-auto shrink-0 text-muted hover:text-normal"
    title={t("header.menu")}
    aria-label={t("header.menu")}
    aria-haspopup="menu"
    aria-expanded={menu !== null}
    onclick={(event) => (menu = menu ? null : event.currentTarget)}
  >
    <MenuIcon size={16} />
  </button>
</header>

{#if menu}
  <Menu label={t("header.menu")} {items} at={menu} joined onclose={() => (menu = null)} />
{/if}

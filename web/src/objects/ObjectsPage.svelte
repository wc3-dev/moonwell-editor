<script lang="ts">
import { Menu, type MenuPlace, type Shell, t } from "../controls/index.ts";
import { TooltipEditor } from "../tooltips/index.ts";
import DeleteObject from "./DeleteObject.svelte";
import Details from "./Details.svelte";
import type { ObjectEditor } from "./editor.svelte.ts";
import NewObject from "./NewObject.svelte";
import SidePanel from "./SidePanel.svelte";
import Tree from "./Tree.svelte";

let { editor, shell }: { editor: ObjectEditor; shell: Shell } = $props();

const { actions, lists } = $derived(editor);
const { making, deleting, tooltip } = $derived(actions.dialog);

let menu = $state.raw<{ id: string; at: MenuPlace } | null>(null);

function openMenu(id: string, at: MenuPlace): void {
  editor.open(editor.kind, id);
  menu = { id, at };
}

const enter = (zone: ObjectEditor["zone"]) => () => {
  editor.zone = zone;
};

/** A name with the key of a command after it, `Copy (Ctrl C)`. */
function nameWithKey(name: string, command: string): string {
  const key = shell.keyOf(command);
  return key ? t("header.withKey", { name, key }) : name;
}
</script>

<main class="grid h-full min-h-0 grid-cols-[290px_1fr_300px] max-[1100px]:grid-cols-[230px_1fr_240px]">
  <aside
    class="min-h-0 overflow-hidden rounded-ui bg-panel"
    aria-label={t("objects.tree")}
    onpointerdown={enter("tree")}
    onfocusin={enter("tree")}
  >
    <Tree
      kind={editor.kind}
      entries={lists.shown(editor.kind)}
      problem={lists.problem(editor.kind)}
      selected={editor.id}
      active={editor.zone === "tree"}
      renaming={actions.renaming}
      bind:filter={editor.filter}
      onpick={(id) => editor.open(editor.kind, id)}
      onmenu={openMenu}
      onrename={(id, name) => actions.renamed(editor.kind, id, name)}
    />
  </aside>
  <section
    class="flex min-h-0 flex-col overflow-hidden rounded-ui bg-panel"
    aria-label={t("objects.details")}
    onpointerdown={enter("fields")}
    onfocusin={enter("fields")}
  >
    {#if editor.problem}
      <p class="mx-2 mt-1.5 text-warning">{editor.problem}</p>
    {:else if editor.object}
      <Details {editor} object={editor.object} {nameWithKey} />
    {:else}
      <p class="mx-2 mt-1.5 text-muted">{t("objects.pick")}</p>
    {/if}
  </section>
  <!-- The scroll bar has its room always: the model is as wide as the panel, and shook as the bar came and went. -->
  <aside
    class="min-h-0 overflow-auto rounded-ui bg-panel px-1.5 pb-1.5 [scrollbar-gutter:stable]"
    aria-label={t("objects.side")}
  >
    {#if editor.object}
      <SidePanel {editor} object={editor.object} />
    {/if}
  </aside>
</main>

{#if menu}
  {#key menu}
    <Menu
      label={t("objects.menu")}
      items={actions.menuOf(editor.kind, menu.id)}
      at={menu.at}
      onclose={() => (menu = null)}
    />
  {/key}
{/if}
{#if making}
  <NewObject {actions} {making} />
{:else if deleting}
  <DeleteObject {actions} object={deleting} />
{:else if tooltip && editor.object}
  <TooltipEditor
    object={editor.object}
    abilityOf={(id) => editor.seen("ability", id)}
    set={editor.set}
    onclose={actions.closeDialog}
  />
{/if}

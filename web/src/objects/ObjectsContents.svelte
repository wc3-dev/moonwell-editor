<script lang="ts">
/** The contents of the object editor: the kinds of object, and the tree of the one picked. */
import { Menu, type MenuPlace, t } from "../controls/index.ts";
import type { ObjectEditor } from "./editor.svelte.ts";
import KindsBar from "./KindsBar.svelte";
import Tree from "./Tree.svelte";

let { editor }: { editor: ObjectEditor } = $props();

const { actions, lists } = $derived(editor);

let menu = $state.raw<{ id: string; at: MenuPlace } | null>(null);

function openMenu(id: string, at: MenuPlace): void {
  editor.open(editor.kind, id);
  menu = { id, at };
}

const enter = () => {
  editor.zone = "tree";
};
</script>

<aside
  class="flex min-h-0 flex-col overflow-hidden rounded-ui bg-panel"
  aria-label={t("objects.tree")}
  onpointerdown={enter}
  onfocusin={enter}
>
  <KindsBar {editor} />
  <div class="min-h-0 flex-1">
    <Tree
      kind={editor.kind}
      entries={lists.shown(editor.kind)}
      problem={lists.problem(editor.kind)}
      selected={editor.id}
      active={editor.zone === "tree"}
      renaming={actions.renaming}
      bind:filter={editor.filter}
      bind:toggled={editor.toggled}
      onpick={(id) => editor.open(editor.kind, id)}
      onmenu={openMenu}
      onrename={(id, name) => actions.renamed(editor.kind, id, name)}
    />
  </div>
</aside>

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

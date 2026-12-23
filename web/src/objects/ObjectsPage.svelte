<script lang="ts">
import { t } from "../controls/index.ts";
import Details from "./Details.svelte";
import type { ObjectEditor } from "./objects.svelte.ts";
import Tree from "./Tree.svelte";

let { editor }: { editor: ObjectEditor } = $props();
</script>

<main class="grid h-full min-h-0 grid-cols-[290px_1fr] max-[1100px]:grid-cols-[230px_1fr]">
  <aside class="min-h-0 overflow-hidden rounded-ui bg-panel" aria-label={t("objects.tree")}>
    <Tree
      kind={editor.kind}
      entries={editor.lists.of(editor.kind)}
      problem={editor.lists.problem(editor.kind)}
      selected={editor.id}
      bind:filter={editor.filter}
      onpick={editor.pick}
    />
  </aside>
  <section class="flex min-h-0 flex-col overflow-hidden rounded-ui bg-panel" aria-label={t("objects.details")}>
    {#if editor.problem}
      <p class="mx-2 mt-1.5 text-warning">{editor.problem}</p>
    {:else if editor.shown}
      <Details view={editor.shown} showIds={editor.showIds} onset={editor.set} />
    {:else}
      <p class="mx-2 mt-1.5 text-muted">{t("objects.pick")}</p>
    {/if}
  </section>
</main>

<script lang="ts">
/**
 * The kinds of object, each with its icon and colour (mdlsvensson, 2026-10-27), first in the toolbar (mdlsvensson, 2026-12-28): the
 * contents show the tree of the one picked.
 */
import { type Kind, objectRules } from "../bridge/index.ts";
import { t } from "../controls/index.ts";
import { kindLooks } from "../lists/index.ts";
import type { ObjectEditor } from "./editor.svelte.ts";

let { editor }: { editor: ObjectEditor } = $props();

function pick(kind: Kind): void {
  editor.zone = "tree";
  editor.openKind(kind);
}
</script>

<div class="flex shrink-0 gap-0.5" role="group" aria-label={t("objects.kinds")}>
  {#each objectRules.kinds as kind (kind)}
    {@const { name, icon: Icon, color } = kindLooks[kind]}
    {@const shows = kind === editor.kind}
    <button
      type="button"
      class="tool-button {color} {shows ? '' : 'opacity-70 hover:opacity-100'}"
      title={name}
      aria-label={name}
      aria-pressed={shows}
      onclick={() => pick(kind)}
    >
      <Icon size={16} />
    </button>
  {/each}
</div>

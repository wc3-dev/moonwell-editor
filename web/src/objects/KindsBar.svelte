<script lang="ts">
/** The kinds of object at the head of the contents, each with its icon and colour (mdlsvensson, 2026-10-27). */
import { objectRules } from "../bridge/index.ts";
import { t } from "../controls/index.ts";
import { kindLooks } from "../lists/index.ts";
import type { ObjectEditor } from "./editor.svelte.ts";

let { editor }: { editor: ObjectEditor } = $props();
</script>

<div class="tool-row flex shrink-0 flex-wrap justify-center gap-0.5 px-1 pt-1" role="group" aria-label={t("objects.kinds")}>
  {#each objectRules.kinds as kind (kind)}
    {@const { name, icon: Icon, color } = kindLooks[kind]}
    {@const shows = kind === editor.kind}
    <button
      type="button"
      class="tool-button {color} {shows ? '' : 'opacity-70 hover:opacity-100'}"
      title={name}
      aria-label={name}
      aria-pressed={shows}
      onclick={() => editor.openKind(kind)}
    >
      <Icon size={16} />
    </button>
  {/each}
</div>

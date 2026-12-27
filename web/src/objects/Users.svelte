<script lang="ts">
/** Objects that name another or are named by it. A click opens one; its tooltip says by which fields. */
import type { ObjectUser } from "../bridge/index.ts";
import { t } from "../controls/index.ts";
import { fullName, kindLooks } from "../lists/index.ts";
import type { ObjectEditor } from "./editor.svelte.ts";

type Props = {
  editor: ObjectEditor;
  objects: ObjectUser[];
  /** What to say when there are none. */
  none: string;
};

let { editor, objects, none }: Props = $props();
</script>

{#each objects as { kind, id, name, suffix, fields } (`${kind}:${id}`)}
  <button
    type="button"
    class="mb-0.5 flex w-full items-center gap-2 rounded-ui border border-transparent bg-raised px-1.5 py-px text-left hover:border-accent"
    title="{kindLooks[kind].name} · {fields.join(', ')}"
    onclick={() => editor.open(kind, id)}
  >
    <span class="truncate {name ? kindLooks[kind].color : 'text-muted'}">{fullName({ name, suffix }) || t("inspector.unknown")}</span>
    <span class="ml-auto shrink-0 font-mono text-mono text-faint">{id}</span>
  </button>
{:else}
  <p class="m-0 text-faint">{none}</p>
{/each}

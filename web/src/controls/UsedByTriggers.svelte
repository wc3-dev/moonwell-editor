<script lang="ts">
/** The triggers and scripts that use something on the map. A click goes to one. */
import type { TriggerUses } from "../bridge/index.ts";
import { t } from "./text.ts";

type Props = {
  /** Null until they are found. */
  uses: TriggerUses | null;
  /** Why they cannot be found; "" when they can. */
  problem: string;
  onopen: (trigger: number) => void;
};

let { uses, problem, onopen }: Props = $props();
</script>

{#if problem}
  <p class="m-0 text-warning">{problem}</p>
{:else if uses}
  {#each uses.users as { id, name, inText } (id)}
    <button
      type="button"
      class="mb-0.5 flex w-full items-center gap-2 rounded-ui border border-transparent bg-raised px-1.5 py-px text-left hover:border-accent"
      title={inText ? t("usedBy.inTextHint") : name}
      onclick={() => onopen(id)}
    >
      <span class="truncate text-soft">{name}</span>
      {#if inText}<span class="ml-auto shrink-0 text-faint">{t("usedBy.inText")}</span>{/if}
    </button>
  {:else}
    <p class="m-0 text-faint">{t("usedBy.none")}</p>
  {/each}
{:else}
  <p class="m-0 text-faint">{t("inspector.looking")}</p>
{/if}

<script module lang="ts">
import type { Icon } from "./subject.ts";

/** A button of a toolbar, or a line between two. */
export type Tool =
  | {
      /** Its name, and its tooltip. */
      name: string;
      icon: Icon;
      /** Whether it is on, for one that stays on or off. */
      on?: boolean;
      run: () => unknown;
    }
  | "line";
</script>

<script lang="ts">
/** A row of buttons with an icon each, on Bits UI's toolbar: it takes one stop of the Tab key, and the arrows go along it. */
import { Toolbar } from "bits-ui";

type Props = {
  /** Its name for screen readers. */
  label: string;
  tools: Tool[];
  class?: string;
};

let { label, tools, class: more = "" }: Props = $props();
</script>

<Toolbar.Root aria-label={label} class="flex items-center gap-0.5 {more}">
  {#each tools as tool, at (at)}
    {#if tool === "line"}
      <span class="mx-0.5 h-4 w-px bg-line" aria-hidden="true"></span>
    {:else}
      {@const { name, icon: Icon, on, run } = tool}
      <!-- It is rounded only where it meets the corners of the bar (mdlsvensson, 2026-11-01). -->
      <Toolbar.Button
        class="p-1 first:rounded-l-[2px] last:rounded-r-[2px] {on
          ? 'bg-accent-background text-accent-text'
          : 'text-muted hover:bg-line hover:text-normal'}"
        title={name}
        aria-label={name}
        aria-pressed={on}
        onclick={() => void run()}
      >
        <Icon size={15} />
      </Toolbar.Button>
    {/if}
  {/each}
</Toolbar.Root>

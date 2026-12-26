<script lang="ts">
/** The map itself, while nothing on it is chosen. */
import { Section, type Shell, t } from "../../controls/index.ts";

let { shell }: { shell: Pick<Shell, "facts"> } = $props();
</script>

<Section title={t("terrain.theMap")}>
  <dl class="m-0 flex flex-col gap-1.5 select-text">
    {#each shell.facts as { name, value, mono } (name)}
      <div>
        <dt class="text-small text-faint">{name}</dt>
        <dd class="m-0 break-words text-normal {mono ? 'font-mono text-mono' : ''}">{value}</dd>
      </div>
    {/each}
  </dl>
</Section>

<script lang="ts">
/** The map itself, while nothing on it is chosen. */
import { type Shell, t } from "../../controls/index.ts";
import { type Folding, ShownValue, ValueSection } from "../../values/index.ts";

let { shell, folding }: { shell: Pick<Shell, "facts">; folding: Folding } = $props();
</script>

<ValueSection title={t("terrain.theMap")} {folding}>
  {#each shell.facts as { name, value, mono } (name)}
    <ShownValue label={name} {value} prose={!mono} />
  {/each}
</ValueSection>

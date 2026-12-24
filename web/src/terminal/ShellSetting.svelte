<script lang="ts">
/** The shell that a new terminal runs (mdlsvensson, 2026-11-01), which is the first one found until the user chooses. */
import { part, type TerminalShell } from "../bridge/index.ts";
import { Heading, Select, t } from "../controls/index.ts";
import { settings } from "../settings/index.ts";

let shells = $state.raw<TerminalShell[]>([]);
part("terminal")
  .shells()
  .then((found) => (shells = found))
  .catch(() => {});

const chosen = $derived(shells.find(({ id }) => id === settings.terminalShell) ?? shells[0]);
</script>

{#if chosen}
  <Heading text={t("terminal.label")} />
  <div class="w-72">
    <Select
      label={t("terminal.label")}
      options={shells.map(({ id, name }) => ({ value: id, label: name }))}
      value={chosen.id}
      onpick={(id) => (settings.terminalShell = id)}
    />
  </div>
{/if}

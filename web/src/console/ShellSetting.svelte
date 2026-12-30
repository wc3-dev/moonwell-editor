<script lang="ts">
/** The shell that a new terminal runs (mdlsvensson, 2026-11-01), which is the first one found until the user chooses. */
import { part, type TerminalShell } from "../bridge/index.ts";
import { Heading, Select, t } from "../controls/index.ts";
import { settings, standsIn } from "../settings/index.ts";

let shells = $state.raw<TerminalShell[]>([]);
part("terminal")
  .shells()
  .then((found) => (shells = found))
  .catch(() => {});

const { terminalShell } = $derived(settings);
const found = $derived(shells.find(({ id }) => id === terminalShell));
// The one that a terminal runs, also in the place of one that is not on the computer any more, or of what is no shell.
const runs = $derived(found ?? shells[0]);
const isChosen = $derived(
  !standsIn("terminalShell") && (terminalShell === null || found !== undefined),
);
</script>

{#if runs}
  <Heading text={t("terminal.label")} />
  <div class="w-72">
    <Select
      label={t("terminal.label")}
      options={shells.map(({ id, name }) => ({ value: id, label: name }))}
      value={isChosen ? runs.id : ""}
      missing={runs.name}
      onpick={(id) => (settings.terminalShell = id)}
    />
  </div>
{/if}

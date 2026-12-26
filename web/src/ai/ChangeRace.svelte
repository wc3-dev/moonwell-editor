<script lang="ts">
/** Asks whether to change the race of an AI, which starts most of it anew. */
import type { AiRace } from "../bridge/index.ts";
import { Dialog, DialogButton, t } from "../controls/index.ts";
import type { AiEditor } from "./editor.svelte.ts";
import { raceNames } from "./texts.ts";

let { editor, race }: { editor: AiEditor; race: AiRace } = $props();

const cancel = () => {
  editor.here.race = null;
};
const name = $derived(raceNames[race]);
</script>

<Dialog title={t("ai.changeRace", { race: name })} oncancel={cancel}>
  <p class="m-0">{t("ai.changeRaceText", { race: name })}</p>
  {#snippet actions()}
    <DialogButton onclick={cancel}>{t("dialog.cancel")}</DialogButton>
    <DialogButton look="danger" onclick={() => editor.setRace(race)}>{t("ai.changeRaceDo")}</DialogButton>
  {/snippet}
</Dialog>

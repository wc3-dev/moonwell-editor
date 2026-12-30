<script lang="ts">
/** Asks whether to change the race of an AI, which starts most of it anew. */
import type { AiRace } from "../bridge/index.ts";
import { Confirm, t } from "../controls/index.ts";
import type { AiEditor } from "./editor.svelte.ts";
import { raceNames } from "./texts.ts";

let { editor, race }: { editor: AiEditor; race: AiRace } = $props();

const cancel = () => {
  editor.here.race = null;
};
const name = $derived(raceNames[race]);
</script>

<Confirm
  title={t("ai.changeRace", { race: name })}
  action={t("ai.changeRaceDo")}
  onconfirm={() => editor.setRace(race)}
  oncancel={cancel}
>
  <p class="m-0">
    {race === "custom" ? t("ai.changeRaceTextCustom") : t("ai.changeRaceText", { race: name })}
  </p>
</Confirm>

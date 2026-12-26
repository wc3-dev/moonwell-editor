<script lang="ts">
/** Asks whether to change a variable in a way that takes it away from the triggers that use it. */
import { Dialog, DialogButton, t } from "../controls/index.ts";
import Emptied from "./Emptied.svelte";
import type { ChosenVariable } from "./variable.svelte.ts";

type Props = { variable: ChosenVariable; asks: NonNullable<ChosenVariable["asks"]> };

let { variable, asks }: Props = $props();

const { name, toArray, emptied } = $derived(asks);
const answer = (goOn: boolean) => () => void variable.answer(goOn);
</script>

<Dialog title={t("triggers.variable.change")} oncancel={answer(false)}>
  <p class="m-0">{t(toArray ? "triggers.variable.toArray" : "triggers.variable.toType", { name })}</p>
  <Emptied names={emptied} />
  {#snippet actions()}
    <DialogButton onclick={answer(false)}>{t("dialog.cancel")}</DialogButton>
    <DialogButton look="danger" onclick={answer(true)}>{t("triggers.variable.changeIt")}</DialogButton>
  {/snippet}
</Dialog>

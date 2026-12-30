<script lang="ts">
/** Asks whether to change a variable in a way that takes it away from the triggers that use it. */
import { Confirm, Emptied, t } from "../controls/index.ts";
import type { ChosenVariable } from "./variable.svelte.ts";

type Props = { variable: ChosenVariable; asks: NonNullable<ChosenVariable["asks"]> };

let { variable, asks }: Props = $props();

const { name, toArray, emptied } = $derived(asks);
const answer = (goOn: boolean) => () => void variable.answer(goOn);
</script>

<Confirm
  title={t("triggers.variable.change")}
  action={t("triggers.variable.changeIt")}
  onconfirm={answer(true)}
  oncancel={answer(false)}
>
  <p class="m-0">{t(toArray ? "triggers.variable.toArray" : "triggers.variable.toType", { name })}</p>
  <Emptied names={emptied} />
</Confirm>

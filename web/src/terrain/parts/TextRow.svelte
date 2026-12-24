<script lang="ts">
/** A row with a text to type. */
import { Draft } from "../../controls/index.ts";
import { boxLook } from "./box.ts";
import Row from "./Row.svelte";

type Props = {
  label: string;
  value: string;
  /** Takes another; gives false when it was refused. */
  onset: (value: string) => Promise<boolean>;
};

let { label, value, onset }: Props = $props();

let wrong = $state(false);
const draft = new Draft({
  value: () => value,
  send: async (typed) => {
    wrong = !(await onset(typed));
    return !wrong;
  },
  dropped: () => {
    wrong = false;
  },
});
</script>

<Row {label}>
  <input
    class="w-full min-w-0 px-1.5 {boxLook(wrong)}"
    aria-label={label}
    aria-invalid={wrong}
    spellcheck="false"
    autocomplete="off"
    value={draft.text ?? value}
    oninput={(event) => draft.type(event.currentTarget.value)}
    onkeydown={(event) => draft.key(event)}
    onblur={draft.send}
  />
</Row>

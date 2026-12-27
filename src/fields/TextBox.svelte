<script lang="ts">
/**
 * The box of a text. An extended tooltip, and a text with line ends, has several lines. A file shows by the names of the
 * objects that have it, as World Editor shows it, and by its path while it is edited (mdlsvensson, 2026-10-27).
 */
import type { FieldView } from "../bridge/index.ts";
import { Draft, t } from "../controls/index.ts";
import { typeLook } from "./looks.ts";
import { isLong } from "./rows.ts";

type Props = {
  field: FieldView;
  look: string;
  /** What World Editor shows for a field that holds nothing. */
  empty: string;
  inCell: boolean;
  set: (value: string) => Promise<boolean>;
  dropped: () => void;
  wrong: boolean;
};

let { field, look, empty, inCell, set, dropped, wrong }: Props = $props();

const draft = new Draft({
  value: () => field.value,
  send: (typed) => set(typed),
  dropped: () => dropped(),
});

let focused = $state(false);
// One with several lines stays while it has the cursor, though the text has one line by then: another box would not have it.
let kept = $state(false);
const long = $derived(kept || isLong(field));
const names = $derived(focused ? null : field.fileNames);
const shared = $derived({
  "aria-label": field.label,
  "aria-invalid": wrong,
  "data-field": `${field.id}:${field.level}`,
  placeholder: empty || t("field.empty"),
  maxlength: field.maxLength ?? undefined,
  spellcheck: field.asset === null,
  oninput: (event: { currentTarget: HTMLInputElement | HTMLTextAreaElement }) =>
    draft.type(event.currentTarget.value),
  onfocus: () => {
    focused = true;
    kept = long;
  },
  onblur: () => {
    focused = false;
    kept = false;
    void draft.send();
  },
});
</script>

{#if long}
  <!-- A box of one line would drop the line ends. -->
  <textarea
    {...shared}
    class="block min-h-[4.5em] w-full resize-none px-1.5 {look} {typeLook}"
    rows="3"
    title={t("field.lines")}
    value={draft.text ?? field.value}
    onkeydown={(event) => draft.key(event, true)}
  ></textarea>
{:else}
  <input
    {...shared}
    class="px-1.5 {inCell ? 'w-full min-w-[6em]' : 'min-w-[8ch] max-w-full'} field-sizing-content {look} {typeLook}"
    title={names === null ? undefined : field.value}
    value={draft.text ?? names ?? field.value}
    onkeydown={(event) => draft.key(event)}
  />
{/if}

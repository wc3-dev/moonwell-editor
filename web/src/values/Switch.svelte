<script lang="ts">
/** True or False as a word alone, which a click turns (mdlsvensson, 2026-10-29). The second of a double click does nothing. */
import { t, Underway } from "../controls/index.ts";

type Props = {
  label: string;
  /** Null when some of what it is for have it on, and others not. */
  on: boolean | null;
  /** Turns it. When it gives a promise, the page has that once it ends. */
  onset: (on: boolean) => unknown;
  /** What it says, where that is another word than True or False. */
  says?: string;
  /** Its border, background and text. */
  look: string;
  /** The button itself. */
  element?: HTMLButtonElement | undefined;
  "data-field"?: string;
};

let { label, on, onset, says, look, element = $bindable(), ...rest }: Props = $props();

const words = [t("value.true"), t("value.false")];
const underway = new Underway<boolean | null>();

function turn(): void {
  const turned = underway.last(on) !== true;
  void underway.send(turned, () => onset(turned));
}
</script>

<button
  type="button"
  class="inline-grid px-1.5 py-px text-left outline-none focus-visible:border-solid focus-visible:border-accent {look}"
  aria-label={label}
  aria-pressed={on ?? "mixed"}
  bind:this={element}
  onclick={({ detail }) => detail < 2 && turn()}
  {...rest}
>
  <!-- Both words are in it, so it is as wide for either. -->
  {#each words as word (word)}
    <span class="invisible col-start-1 row-start-1" aria-hidden="true">{word}</span>
  {/each}
  <span class="col-start-1 row-start-1">{says ?? words[on ? 0 : 1]}</span>
</button>

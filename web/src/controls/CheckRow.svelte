<script lang="ts">
/** Something to switch on, with its name after it. */
import { Underway } from "./underway.svelte.ts";

type Props = {
  name: string;
  /** Null when some of what it is for have it on, and others not. */
  on: boolean | null;
  /** Switches it. When it gives a promise, the page has that once it ends. */
  onchange: (on: boolean) => unknown;
};

let { name, on, onchange }: Props = $props();

const underway = new Underway<boolean | null>();

/** The browser has switched the box already, but it is on when `on` says so: the core may take a moment, or refuse. */
function change(event: Event & { currentTarget: HTMLInputElement }): void {
  const box = event.currentTarget;
  void underway.send(underway.last(on) !== true, (on) => onchange(on === true));
  box.checked = on === true;
  box.indeterminate = on === null;
}
</script>

<label class="flex w-fit cursor-pointer items-center gap-2 text-soft hover:text-normal">
  <input
    type="checkbox"
    checked={on === true}
    indeterminate={on === null}
    onchange={change}
  />
  {name}
</label>

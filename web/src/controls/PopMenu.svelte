<script module lang="ts">
import type { MenuItem, MenuPlace } from "./Menu.svelte";

/** A menu that is open, with its entries and where it is. */
export type OpenMenu = { items: MenuItem[]; at: MenuPlace };
</script>

<script lang="ts">
/** The menu that a right click opens where it was; null while there is none. One opened over another starts anew. */
import { onDestroy } from "svelte";
import Menu from "./Menu.svelte";

type Props = {
  /** The menu's name for screen readers. */
  label: string;
  menu: OpenMenu | null;
};

let { label, menu = $bindable() }: Props = $props();

// It goes with its page, also where that keeps the menu for longer than it shows.
onDestroy(() => {
  menu = null;
});
</script>

<!-- One menu or none: as a row of a list it keeps its place, which Bits UI may still ask for once it has closed. -->
{#each menu ? [menu] : [] as shown (shown)}
  <Menu {label} items={shown.items} at={shown.at} onclose={() => (menu = null)} />
{/each}

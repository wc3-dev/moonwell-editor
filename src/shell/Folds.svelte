<script lang="ts">
/** At the right end of the toolbar: a button for each area of the page that folds away, and for the console. */
import { type AreaName, type Icon, IconButton, icons, type Page } from "../controls/index.ts";
import type { EditorShell } from "./shell.svelte.ts";

let { shell, page }: { shell: EditorShell; page: Page } = $props();

const { areas, console } = $derived(shell);

const all: { area: AreaName; command: string; icon: Icon }[] = [
  { area: "contents", command: "contentsPanel", icon: icons.panelLeft },
  { area: "shelf", command: "shelfPanel", icon: icons.panelBottom },
  { area: "inspector", command: "inspectorPanel", icon: icons.panelRight },
];
const folds = $derived(all.filter(({ area }) => page[area] !== undefined));
/** Whether an area can be seen. The console lies over the shelf. */
const shows = (area: AreaName) => !areas.isFolded(area) && !(area === "shelf" && console?.open);
const look = { size: 15, class: "rounded-ui p-1" };
</script>

<div class="ml-auto flex shrink-0 items-center gap-0.5 pl-1" role="group">
  {#each folds as { area, command, icon } (area)}
    <IconButton
      {...look}
      name={shell.command(command).name}
      title={shell.nameWithKey(command)}
      {icon}
      pressed={shows(area)}
      onclick={() => shell.toggle(area)}
    />
  {/each}
  {#if console}
    <IconButton
      {...look}
      name={shell.command("console").name}
      title={shell.nameWithKey("console")}
      icon={icons.terminal}
      pressed={console.open}
      onclick={shell.command("console").run}
    />
  {/if}
</div>

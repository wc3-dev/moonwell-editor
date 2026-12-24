<script lang="ts">
/** The settings (mdlsvensson, 2026-10-27), in tabs. What is wrong with their file is above them. */
import { Tabs } from "bits-ui";
import { Dialog, t } from "../controls/index.ts";
import { folderProblem, settingsProblems } from "../settings/index.ts";
import GameTab from "./GameTab.svelte";
import GeneralTab from "./GeneralTab.svelte";
import HotkeysTab from "./HotkeysTab.svelte";
import MapTab from "./MapTab.svelte";
import { ofSettings } from "./problems.ts";
import type { EditorShell } from "./shell.svelte.ts";

let { shell }: { shell: EditorShell } = $props();

const tabs = {
  general: t("settings.tab.general"),
  hotkeys: t("settings.tab.hotkeys"),
  map: t("settings.tab.map"),
  game: t("settings.tab.data"),
};
let tab = $state("general");

const problems = $derived([...settingsProblems().map(ofSettings), folderProblem()].filter(Boolean));
</script>

<Dialog title={t("settings.title")} oncancel={() => (shell.dialog = null)} wide focus={false}>
  {#if problems.length > 0}
    <div class="mb-2 flex flex-col gap-0.5 rounded-ui bg-warning-background px-2.5 py-1.5 text-warning" role="alert">
      {#each problems as problem (problem)}<p class="m-0">{problem}</p>{/each}
    </div>
  {/if}

  <Tabs.Root bind:value={tab}>
    <Tabs.List class="mb-2 flex border-b border-line">
      {#each Object.entries(tabs) as [value, name] (value)}
        <Tabs.Trigger
          {value}
          class="-mb-px rounded-t-ui border-b border-line px-2.5 py-0.5 text-muted hover:text-normal data-[state=active]:border-transparent data-[state=active]:bg-raised data-[state=active]:text-normal"
        >
          {name}
        </Tabs.Trigger>
      {/each}
    </Tabs.List>
    <Tabs.Content value={tab} class="min-h-[300px] outline-none">
      {#if tab === "general"}<GeneralTab {shell} />
      {:else if tab === "hotkeys"}<HotkeysTab {shell} />
      {:else if tab === "map"}<MapTab {shell} />
      {:else}<GameTab {shell} />
      {/if}
    </Tabs.Content>
  </Tabs.Root>
</Dialog>

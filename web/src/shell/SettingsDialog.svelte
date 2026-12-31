<script lang="ts">
/** The settings (mdlsvensson, 2026-10-27), by a menu at the left (mdlsvensson, 2026-12-31). What is wrong with their file is above them. */
import { icons, SideDialog, type SideGroup, t } from "../controls/index.ts";
import { folderProblem, settingsProblems } from "../settings/index.ts";
import GameSettings from "./GameSettings.svelte";
import GeneralSettings from "./GeneralSettings.svelte";
import HotkeySettings from "./HotkeySettings.svelte";
import { ofSettings } from "./problems.ts";
import type { EditorShell } from "./shell.svelte.ts";

type Part = "general" | "hotkeys" | "game";

let { shell }: { shell: EditorShell } = $props();

const groups: SideGroup<Part>[] = [
  {
    entries: [
      { id: "general", name: t("settings.part.general"), icon: icons.sliders },
      { id: "hotkeys", name: t("settings.part.hotkeys"), icon: icons.keyboard },
      { id: "game", name: t("settings.part.data"), icon: icons.game },
    ],
  },
];
// svelte-ignore state_referenced_locally
let shown = $state<Part>(shell.dialog === "hotkeys" ? "hotkeys" : "general");

const problems = $derived([...settingsProblems().map(ofSettings), folderProblem()].filter(Boolean));
</script>

<SideDialog
  title={t("settings.title")}
  {groups}
  {shown}
  onshow={(part) => (shown = part)}
  oncancel={() => (shell.dialog = null)}
>
  {#if problems.length > 0}
    <div class="mb-2 flex flex-col gap-0.5 rounded-ui bg-warning-background px-2.5 py-1.5 text-warning" role="alert">
      {#each problems as problem (problem)}<p class="m-0">{problem}</p>{/each}
    </div>
  {/if}
  {#if shown === "general"}<GeneralSettings {shell} />
  {:else if shown === "hotkeys"}<HotkeySettings {shell} />
  {:else}<GameSettings {shell} />
  {/if}
</SideDialog>

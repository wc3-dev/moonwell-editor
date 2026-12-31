<script lang="ts">
/** The preferences (mdlsvensson, 2026-10-27), one part of them at a time. What is wrong with their file is above them. */
import { folderProblem, settingsProblems } from "../settings/index.ts";
import GameSettings from "./GameSettings.svelte";
import GeneralSettings from "./GeneralSettings.svelte";
import HotkeySettings from "./HotkeySettings.svelte";
import { ofSettings } from "./problems.ts";
import type { EditorShell } from "./shell.svelte.ts";

let { shell }: { shell: EditorShell } = $props();

const { shown } = $derived(shell.preferences);
const problems = $derived([...settingsProblems().map(ofSettings), folderProblem()].filter(Boolean));
</script>

{#if problems.length > 0}
  <div class="mb-2 flex flex-col gap-0.5 rounded-ui bg-warning-background px-2.5 py-1.5 text-warning" role="alert">
    {#each problems as problem (problem)}<p class="m-0">{problem}</p>{/each}
  </div>
{/if}
{#if shown === "general"}<GeneralSettings {shell} />
{:else if shown === "hotkeys"}<HotkeySettings {shell} />
{:else}<GameSettings {shell} />
{/if}

<script lang="ts">
/** The settings of the whole editor, which show at once. The switches are together at the bottom (mdlsvensson, 2026-10-29). */
import { settingsRules } from "../bridge/index.ts";
import { Choice, Heading, PlayerColors, playerColors, playerOf, t } from "../controls/index.ts";
import { cameraControls, graphicsModes, settings } from "../settings/index.ts";
import CodeThemeSetting from "./CodeThemeSetting.svelte";
import SubjectView from "./SubjectView.svelte";
import type { EditorShell } from "./shell.svelte.ts";
import ThemeSettings from "./ThemeSettings.svelte";

let { shell }: { shell: EditorShell } = $props();

const scales = settingsRules.scales.map((percent) => ({ of: percent, name: `${percent}%` }));
const switches = [
  { of: "worldEditorCircle", text: t("settings.worldEditorCircle") },
  { of: "showHidden", text: t("settings.showHidden") },
  { of: "confirm", text: t("settings.confirm") },
  { of: "alphaNotice", text: t("settings.alphaNotice") },
  { of: "reopenLastMap", text: t("settings.reopenLastMap") },
] as const;
</script>

<Heading text={t("settings.graphicsMode")} />
<Choice label={t("settings.graphicsMode")} options={graphicsModes} bind:value={settings.graphicsMode} />

<Heading text={t("settings.camera")} />
<Choice label={t("settings.camera")} options={cameraControls} bind:value={settings.cameraControls} />
<p class="m-0 mt-1 text-muted">
  {cameraControls.find(({ of }) => of === settings.cameraControls)?.does}
</p>

<Heading text={t("settings.scale")} />
<Choice label={t("settings.scale")} options={scales} bind:value={settings.scale} />

<Heading text={t("settings.theme")} />
<ThemeSettings />

<Heading text={t("settings.codeTheme")} />
<CodeThemeSetting />

{#if shell.console}<SubjectView view={shell.console.setting} />{/if}

<Heading text={t("settings.teamColor")} />
<PlayerColors
  label={t("settings.teamColor")}
  player={playerOf(settings.teamColor)}
  onpick={(player) => (settings.teamColor = playerColors[player]?.id ?? "")}
/>

<Heading text={t("settings.switches")} />
<div class="flex flex-col gap-1.5">
  {#each switches as { of, text } (of)}
    <label class="flex items-center gap-2">
      <input type="checkbox" bind:checked={settings[of]} />
      {text}
    </label>
  {/each}
</div>

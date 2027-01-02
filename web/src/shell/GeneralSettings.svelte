<script lang="ts">
/**
 * The settings of the whole editor, which show at once. The switches are together at the bottom (mdlsvensson, 2026-10-29). Where the
 * file has a value that cannot be used, none is chosen: to pick the default is a choice then, which takes that value out.
 */
import { settingsRules } from "../bridge/index.ts";
import { Choice, Heading, PlayerColors, playerColors, playerOf, t } from "../controls/index.ts";
import {
  cameraControls,
  graphicsModes,
  settings,
  standsIn,
  textureQualities,
} from "../settings/index.ts";
import CodeThemeSetting from "./CodeThemeSetting.svelte";
import SubjectView from "./SubjectView.svelte";
import type { EditorShell } from "./shell.svelte.ts";
import ThemeSettings from "./ThemeSettings.svelte";

let { shell }: { shell: EditorShell } = $props();

const scales = settingsRules.scales.map((percent) => ({ of: percent, name: `${percent}%` }));
/** What a control shows of a setting: its value, or null while that only stands in for another. */
const chosen = <Name extends keyof typeof settings>(name: Name) =>
  standsIn(name) ? null : settings[name];
const switches = [
  { of: "worldEditorCircle", text: t("settings.worldEditorCircle") },
  { of: "showHidden", text: t("settings.showHidden") },
  { of: "confirm", text: t("settings.confirm") },
  { of: "alphaNotice", text: t("settings.alphaNotice") },
  { of: "reopenLastMap", text: t("settings.reopenLastMap") },
  { of: "checkForUpdates", text: t("settings.checkForUpdates") },
] as const;
</script>

<Heading text={t("settings.graphicsMode")} />
<Choice label={t("settings.graphicsMode")} options={graphicsModes} bind:value={() => chosen("graphicsMode"), (mode) => mode && (settings.graphicsMode = mode)} />

<Heading text={t("settings.textureQuality")} />
<Choice label={t("settings.textureQuality")} options={textureQualities} bind:value={() => chosen("textureQuality"), (quality) => quality && (settings.textureQuality = quality)} />
<p class="m-0 mt-1 text-muted">{t("settings.textureQuality.note")}</p>

<Heading text={t("settings.camera")} />
<Choice label={t("settings.camera")} options={cameraControls} bind:value={() => chosen("cameraControls"), (way) => way && (settings.cameraControls = way)} />
<p class="m-0 mt-1 text-muted">
  {cameraControls.find(({ of }) => of === settings.cameraControls)?.does}
</p>

<Heading text={t("settings.scale")} />
<Choice label={t("settings.scale")} options={scales} bind:value={() => chosen("scale"), (scale) => scale && (settings.scale = scale)} />

<Heading text={t("settings.theme")} />
<ThemeSettings />

<Heading text={t("settings.codeTheme")} />
<CodeThemeSetting />

{#if shell.console}<SubjectView view={shell.console.setting} />{/if}

<Heading text={t("settings.teamColor")} />
<PlayerColors
  label={t("settings.teamColor")}
  player={standsIn("teamColor") ? null : playerOf(settings.teamColor)}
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

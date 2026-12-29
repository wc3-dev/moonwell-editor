<script lang="ts">
/** The theme to use, and what is wrong with the user's own themes (mdlsvensson, 2026-11-02). */
import { DialogButton, Select, t } from "../controls/index.ts";
import {
  allThemes,
  copyTheme,
  currentTheme,
  isSameId,
  replacesShipped,
  settings,
  showFolder,
  standsIn,
  type ThemeFile,
  themeFiles,
  themeWith,
} from "../settings/index.ts";
import { ofTheme } from "./problems.ts";

const theme = $derived(currentTheme());
const options = $derived(allThemes().map(({ id, name }) => ({ value: id, label: name })));

// Why the theme chosen does not show; "" when it does.
const gone = $derived.by(() => {
  if (themeWith(settings.theme)) return "";
  const { name } = theme;
  const file = themeFiles().find(
    ({ id, refused }) => isSameId(id, settings.theme) && refused,
  )?.file;
  return file
    ? t("theme.refused", { file, name })
    : t("theme.missing", { id: settings.theme, name });
});

const mistakes = ({ file, refused, theme }: ThemeFile) => {
  if (!refused) return t("theme.file.warnings", { file });
  return theme ? t("theme.file.kept", { file }) : t("theme.file.left", { file });
};

// The colours a theme is known by in the list.
const swatch = [
  "background.base",
  "background.panel",
  "accent.normal",
  "state.changed",
  "kind.unit",
  "kind.item",
  "kind.ability",
] as const;
const box = "rounded-ui bg-warning-background px-2.5 py-1.5 text-warning";
</script>

{#snippet colors(id: string)}
  <span class="mr-1 flex shrink-0 overflow-hidden rounded-ui border border-line">
    {#each swatch as key (key)}
      <span class="h-4 w-2.5" style:background={themeWith(id || theme.id)?.colors[key]}></span>
    {/each}
  </span>
{/snippet}

<div class="w-72">
  <!-- The default theme in the place of another is not the one chosen, and can be. -->
  <Select
    label={t("settings.theme")}
    {options}
    value={gone || standsIn("theme") ? "" : theme.id}
    missing={theme.name}
    onpick={(id) => (settings.theme = id)}
    leading={colors}
  />
</div>
{#if gone}<p class="m-0 mt-1.5 {box}">{gone}</p>{/if}
<div class="mt-1.5 flex gap-1">
  <DialogButton onclick={() => void showFolder("themes")}>{t("theme.folder")}</DialogButton>
  <DialogButton title={t("theme.copyMore")} onclick={() => void copyTheme(theme)}>{t("theme.copy")}</DialogButton>
</div>
{#each themeFiles() as each (each.file)}
  {#if replacesShipped(each)}
    <p class="m-0 mt-1.5 text-muted">{t("theme.file.replaces", { file: each.file })}</p>
  {/if}
  {#if each.problems.length > 0}
    <div class="mt-1.5 flex flex-col gap-0.5 {box}">
      <p class="m-0">{mistakes(each)}</p>
      {#each each.problems as problem, index (index)}<p class="m-0 pl-3">{ofTheme(problem)}</p>{/each}
    </div>
  {/if}
{/each}

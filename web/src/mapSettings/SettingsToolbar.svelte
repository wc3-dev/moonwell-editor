<script lang="ts">
/** The toolbar of the map's settings: what makes something new in the section that shows, and what narrows it. */
import {
  FilterBox,
  IconButton,
  icons,
  nameWithKey,
  type Shell,
  TextButton,
  type Tool,
  Toolbar,
  t,
} from "../controls/index.ts";
import { FilterBar } from "../fields/index.ts";
import type { MapSettingsEditor } from "./editor.svelte.ts";

let { editor, shell }: { editor: MapSettingsEditor; shell: Pick<Shell, "keyOf"> } = $props();

const { panel, players, section, sheet, technology } = $derived(editor);

const folds = $derived<Tool[]>([
  {
    name: t("details.collapseAll"),
    icon: icons.collapseAll,
    run: sheet ? panel.closeAll : technology.closeAll,
  },
  {
    name: t("details.expandAll"),
    icon: icons.expandAll,
    run: sheet ? panel.openAll : technology.openAll,
  },
]);
const views = $derived<Tool[]>([
  {
    name: nameWithKey(shell, t("details.fieldIds"), "fieldIds"),
    icon: icons.number,
    on: panel.showIds,
    run: () => {
      panel.showIds = !panel.showIds;
    },
  },
  "line",
  ...folds,
]);
</script>

{#if section === "forces"}
  <TextButton
    disabled={!players.editable || !players.view?.customForces}
    onclick={() => void players.addForce()}
  >
    <icons.plus size={13} />
    {t("mapSettings.addForce")}
  </TextButton>
{/if}
{#if sheet}
  <div class="flex min-w-0 max-w-[460px] flex-[3_1_300px] items-center gap-1">
    <FilterBar {panel} />
    <Toolbar label={t("details.tools")} tools={views} class="shrink-0" />
  </div>
{:else if technology.kind}
  <div class="flex min-w-0 max-w-[420px] flex-[3_1_260px] items-center gap-1">
    <FilterBox
      class="h-[22px] min-w-0 flex-1 px-2"
      label={t("tree.filterPlaceholder")}
      name={t("tree.filter")}
      bind:text={technology.filter}
      bind:asked={technology.asksFilter}
    />
    <IconButton
      name={t("fields.changedOnly")}
      icon={icons.pencil}
      pressed={technology.changedOnly}
      onclick={() => {
        technology.changedOnly = !technology.changedOnly;
      }}
    />
    <Toolbar label={t("mapSettings.rows")} tools={folds} class="shrink-0" />
  </div>
{/if}

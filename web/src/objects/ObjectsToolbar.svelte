<script lang="ts">
/** The toolbar of the object editor: the kinds of object, what makes a new object, and which of the fields show and how. */
import {
  icons,
  nameWithKey,
  type Shell,
  type Tool,
  Toolbar,
  ToolbarButton,
  t,
} from "../controls/index.ts";
import { FilterBar } from "../fields/index.ts";
import type { ObjectEditor } from "./editor.svelte.ts";
import KindsBar from "./KindsBar.svelte";

let { editor, shell }: { editor: ObjectEditor; shell: Pick<Shell, "keyOf"> } = $props();

const { actions, object, panel } = $derived(editor);
const editable = $derived(object !== null && object.readOnly === null);
const own = $derived(object !== null && object.baseId !== null);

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
  { name: t("details.collapseAll"), icon: icons.collapseAll, run: panel.closeAll },
  { name: t("details.expandAll"), icon: icons.expandAll, run: panel.openAll },
]);
</script>

<KindsBar {editor} />
{#if editable}
  <span class="mx-0.5 h-4 w-px shrink-0 bg-line" aria-hidden="true"></span>
  <div class="flex shrink-0 gap-0.5" role="group" aria-label={t("details.object")}>
    <ToolbarButton
      name={t("details.new")}
      icon={icons.plus}
      named="@[560px]:inline"
      title={nameWithKey(shell, own ? t("details.newOfBase") : t("details.newOfThis"), "newObject")}
      onclick={actions.startNew}
    />
    {#if own}
      <ToolbarButton
        name={t("details.copy")}
        icon={icons.duplicate}
        named="@[560px]:inline"
        title={nameWithKey(shell, t("details.copyMore"), "copyObject")}
        onclick={actions.copyNow}
      />
    {/if}
  </div>
{/if}
{#if object}
  <div class="ml-auto flex min-w-0 max-w-[520px] flex-[1_1_230px] items-center gap-1">
    <FilterBar {panel} />
    <Toolbar label={t("details.tools")} tools={views} class="shrink-0" />
  </div>
{/if}

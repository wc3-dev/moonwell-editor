<script lang="ts">
/** The toolbar of the object editor: the kinds of object, what makes a new object, and which of the fields show and how. */
import { icons, nameWithKey, type Shell, type Tool, Toolbar, t } from "../controls/index.ts";
import { FilterBar } from "../fields/index.ts";
import type { ObjectEditor } from "./editor.svelte.ts";
import KindsBar from "./KindsBar.svelte";

let { editor, shell }: { editor: ObjectEditor; shell: Pick<Shell, "keyOf"> } = $props();

const { actions, object, panel } = $derived(editor);
const editable = $derived(object !== null && object.readOnly === null);
const own = $derived(object !== null && object.baseId !== null);

const button =
  "flex h-[22px] shrink-0 items-center gap-1 rounded-ui px-1.5 text-soft hover:bg-hover hover:text-normal";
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
    <button
      type="button"
      class={button}
      title={nameWithKey(shell, own ? t("details.newOfBase") : t("details.newOfThis"), "newObject")}
      aria-label={t("details.new")}
      onclick={actions.startNew}
    >
      <icons.plus size={14} />
      <span class="hidden @[560px]:inline">{t("details.new")}</span>
    </button>
    {#if own}
      <button
        type="button"
        class={button}
        title={nameWithKey(shell, t("details.copyMore"), "copyObject")}
        aria-label={t("details.copy")}
        onclick={actions.copyNow}
      >
        <icons.duplicate size={14} />
        <span class="hidden @[560px]:inline">{t("details.copy")}</span>
      </button>
    {/if}
  </div>
{/if}
{#if object}
  <div class="ml-auto flex min-w-0 max-w-[520px] flex-[1_1_230px] items-center gap-1">
    <FilterBar {panel} />
    <Toolbar label={t("details.tools")} tools={views} class="shrink-0" />
  </div>
{/if}

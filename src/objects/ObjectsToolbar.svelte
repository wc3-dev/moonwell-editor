<script lang="ts">
/** The toolbar of the object editor: what makes a new object, and which of the fields show and how. */
import ChevronsDownUp from "@lucide/svelte/icons/chevrons-down-up";
import ChevronsUpDown from "@lucide/svelte/icons/chevrons-up-down";
import Copy from "@lucide/svelte/icons/copy";
import Hash from "@lucide/svelte/icons/hash";
import Plus from "@lucide/svelte/icons/plus";
import { nameWithKey, type Shell, type Tool, Toolbar, t } from "../controls/index.ts";
import { FilterBar } from "../fields/index.ts";
import type { ObjectEditor } from "./editor.svelte.ts";

let { editor, shell }: { editor: ObjectEditor; shell: Pick<Shell, "keyOf"> } = $props();

const { actions, object, panel } = $derived(editor);
const editable = $derived(object !== null && object.readOnly === null);
const own = $derived(object !== null && object.baseId !== null);

const button =
  "flex h-[22px] shrink-0 items-center gap-1 rounded-ui px-1.5 text-soft hover:bg-hover hover:text-normal";
const views = $derived<Tool[]>([
  {
    name: nameWithKey(shell, t("details.fieldIds"), "fieldIds"),
    icon: Hash,
    on: panel.showIds,
    run: () => {
      panel.showIds = !panel.showIds;
    },
  },
  "line",
  { name: t("details.collapseAll"), icon: ChevronsDownUp, run: panel.closeAll },
  { name: t("details.expandAll"), icon: ChevronsUpDown, run: panel.openAll },
]);
</script>

{#if editable}
  <div class="flex shrink-0 gap-0.5" role="group" aria-label={t("details.object")}>
    <button
      type="button"
      class={button}
      title={nameWithKey(shell, own ? t("details.newOfBase") : t("details.newOfThis"), "newObject")}
      onclick={actions.startNew}
    >
      <Plus size={14} />
      {t("details.new")}
    </button>
    {#if own}
      <button
        type="button"
        class={button}
        title={nameWithKey(shell, t("details.copyMore"), "copyObject")}
        onclick={actions.copyNow}
      >
        <Copy size={13} />
        {t("details.copy")}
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

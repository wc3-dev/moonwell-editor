<script lang="ts">
/** One object: its name, where it comes from, and its fields, which alone scroll. */
import ChevronsDownUp from "@lucide/svelte/icons/chevrons-down-up";
import ChevronsUpDown from "@lucide/svelte/icons/chevrons-up-down";
import Copy from "@lucide/svelte/icons/copy";
import Hash from "@lucide/svelte/icons/hash";
import Lock from "@lucide/svelte/icons/lock";
import Plus from "@lucide/svelte/icons/plus";
import Trash from "@lucide/svelte/icons/trash-2";
import type { ObjectView } from "../bridge/index.ts";
import { nameWithKey, type Shell, type Tool, Toolbar, t, tCount } from "../controls/index.ts";
import { Fields, FilterBar } from "../fields/index.ts";
import { kindLooks } from "../lists/index.ts";
import type { ObjectEditor } from "./editor.svelte.ts";

type Props = {
  editor: ObjectEditor;
  object: ObjectView;
  shell: Pick<Shell, "keyOf">;
};

let { editor, object, shell }: Props = $props();

const { panel, actions } = $derived(editor);
const editable = $derived(object.readOnly === null);
const own = $derived(object.baseId !== null);
// A field changed at three levels is one field changed.
const changed = $derived(
  new Set(object.fields.filter((field) => field.changed).map(({ id }) => id)).size,
);

const tools = $derived<Tool[]>([
  ...(editable
    ? ([
        {
          name: nameWithKey(
            shell,
            own ? t("details.newOfBase") : t("details.newOfThis"),
            "newObject",
          ),
          icon: Plus,
          run: actions.startNew,
        },
        "line",
      ] as const)
    : []),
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

const button =
  "flex h-5 items-center gap-1 rounded-ui border border-transparent bg-raised px-2 text-soft";
</script>

<div class="relative flex min-h-0 flex-1 flex-col">
  <div class="shrink-0 px-2 py-[5px]">
    <div class="flex items-start gap-2">
      <h1 class="m-0 flex min-w-0 flex-1 items-baseline gap-2 text-title font-semibold text-normal">
        <span class="truncate">{object.name}</span>
        <span class="font-mono text-mono font-normal text-muted">{object.id}</span>
      </h1>
      {#if editable && own}
        <div class="flex shrink-0 gap-1" role="group" aria-label={t("details.object")}>
          <button
            type="button"
            class="{button} hover:border-accent hover:text-normal"
            title={nameWithKey(shell, t("details.copyMore"), "copyObject")}
            onclick={actions.copyNow}
          >
            <Copy size={13} />
            {t("details.copy")}
          </button>
          <button
            type="button"
            class="{button} hover:border-warning hover:text-warning"
            title={nameWithKey(shell, t("details.deleteMore"), "deleteObject")}
            onclick={actions.askDelete}
          >
            <Trash size={13} />
            {t("details.delete")}
          </button>
        </div>
      {/if}
    </div>
    <div class="text-muted">
      {#each object.chain as { name, id }, at (at)}
        {#if at > 0}<span class="mx-1">›</span>{/if}
        {#if !id}
          <span>{name}</span>
        {:else if at === object.chain.length - 1}
          <b class="font-semibold {kindLooks[object.kind].color}">{name}</b>
        {:else}
          <button
            type="button"
            class="font-semibold text-soft hover:text-normal hover:underline"
            onclick={() => editor.open(object.kind, id)}
          >
            {name}
          </button>
          <span class="font-mono text-mono">{id}</span>
        {/if}
      {/each}
      · {changed === 0 ? t("details.unchanged") : tCount("details.changed", changed)}
    </div>
    {#if object.readOnly !== null}
      <p class="mt-2 mb-0 flex items-center gap-1.5 text-warning">
        <Lock size={14} class="shrink-0" />
        {t("details.readOnly", { reason: object.readOnly })}
      </p>
    {/if}
    <FilterBar {panel} />
  </div>

  <Fields {panel} />

  <!-- Over the fields at the bottom, where it stays (mdlsvensson, 2026-10-27). -->
  <Toolbar
    label={t("details.tools")}
    {tools}
    class="absolute bottom-1.5 left-1/2 -translate-x-1/2 rounded-ui bg-raised p-px"
  />
</div>

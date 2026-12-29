<script lang="ts">
/** The top of what the stage shows of an item of the tree: its name, and what a trigger or a script has to switch on and off. */
import type { TreeItem, TriggerOptions, TriggerView } from "../bridge/index.ts";
import { CheckRow, IconButton, icons, nameWithKey, RenameInput, t } from "../controls/index.ts";
import { isScript } from "../scripts/index.ts";
import type { TriggerEditor } from "./editor.svelte.ts";
import { itemMenu } from "./menus.ts";

type Props = {
  editor: TriggerEditor;
  item: TreeItem;
  /** What the core has of it when it is a trigger, a script or a comment. */
  trigger?: TriggerView | null;
};

let { editor, item, trigger = null }: Props = $props();

const { here, readOnly } = $derived(editor);
const { id, kind, name } = $derived(item);
const renaming = $derived(here.renaming?.id === id && here.renaming.zone === "stage");
const set = (options: TriggerOptions) => editor.items.setOptions(id, options);
</script>

<header
  class="mb-2 flex shrink-0 items-center gap-4"
  role="presentation"
  oncontextmenu={(event) => editor.openMenu(event, itemMenu(editor, item))}
>
  {#if renaming}
    <RenameInput
      value={editor.items.nameOf(item)}
      label={t("triggers.name")}
      onname={(name) => editor.items.renamed(id, name)}
      class="text-title font-semibold"
    />
  {:else}
    <h2 class="m-0 min-w-0 truncate text-title font-semibold text-normal">{name}</h2>
  {/if}
  {#if trigger && kind !== "comment"}
    {@const { enabled, initiallyOn, runOnInit } = trigger}
    <fieldset class="m-0 ml-auto flex shrink-0 gap-4 border-0 p-0" disabled={readOnly}>
      <span title={nameWithKey(editor, t("triggers.enabled"), "enableTrigger")}>
        <CheckRow
          name={t("triggers.enabled")}
          on={enabled}
          onchange={(enabled) => set({ enabled })}
        />
      </span>
      {#if kind !== "script"}
        <span title={nameWithKey(editor, t("triggers.initiallyOn"), "initiallyOn")}>
          <CheckRow
            name={t("triggers.initiallyOn")}
            on={initiallyOn}
            onchange={(initiallyOn) => set({ initiallyOn })}
          />
        </span>
      {/if}
      {#if kind === "custom"}
        <CheckRow
          name={t("triggers.runOnInit")}
          on={runOnInit}
          onchange={(runOnInit) => set({ runOnInit })}
        />
      {/if}
    </fieldset>
  {/if}
  {#if isScript(item)}
    <IconButton
      name={t("triggers.openScript")}
      icon={icons.openElsewhere}
      size={16}
      class="shrink-0 rounded-ui p-1.5"
      onclick={() => editor.openScript(id)}
    />
  {/if}
</header>

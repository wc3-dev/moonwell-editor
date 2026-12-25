<script lang="ts">
/** A variable: its name, its type, whether it is an array, and what it starts with, as World Editor's dialog has them. */
import type { CatalogView, VariableView } from "../bridge/index.ts";
import { Dialog, DialogButton, Select, t } from "../controls/index.ts";
import { fullName, iconPath, ObjectPicker, Picture } from "../lists/index.ts";
import type { TriggerEditor } from "./editor.svelte.ts";

type Props = { editor: TriggerEditor; catalog: CatalogView; variable: VariableView };

let { editor, catalog, variable }: Props = $props();

const { closeDialog, lists } = $derived(editor);
let { name, type, isArray, size, initial } = $derived(variable);
let problem = $state("");
let objectButton: HTMLButtonElement | undefined = $state();
let searching = $state(false);

const types = $derived(
  catalog.variableTypes.map(({ key, title }) => ({ value: key, label: title })),
);
const chosen = $derived(catalog.variableTypes.find(({ key }) => key === type));
const starts = $derived([
  { value: "", label: t("triggers.variable.default") },
  ...(chosen?.presets ?? []).map(({ value, text }) => ({ value, label: text })),
]);
const object = $derived(chosen?.object && initial ? lists.find(chosen.object, initial) : undefined);

// The game's arrays end at 32767 (JASS_MAX_ARRAY_SIZE), and World Editor's script fills one up to its size.
const mostSize = 32767;

const label = "mb-1 block text-muted";
const box =
  "w-full rounded-ui border border-transparent bg-field px-2 py-1 text-normal outline-none focus:border-accent";

/** Another type starts with what is its own. */
function setType(next: string): void {
  type = next;
  initial = "";
}

async function save(): Promise<void> {
  const input = { name: name.trim(), type, isArray, size: isArray ? size : 1, initial };
  const refused = await editor.setVariable(variable.id, input);
  if (refused === null) closeDialog();
  else problem = refused;
}
</script>

<Dialog title={variable.name} oncancel={closeDialog}>
  <form
    id="variable"
    class="flex flex-col gap-3"
    onsubmit={(event) => {
      event.preventDefault();
      void save();
    }}
  >
    <label>
      <span class={label}>{t("triggers.name")}</span>
      <input class={box} spellcheck="false" bind:value={name} />
    </label>
    <div>
      <span class={label}>{t("triggers.variable.type")}</span>
      <Select
        options={types}
        value={type}
        label={t("triggers.variable.type")}
        missing={variable.typeTitle}
        onpick={setType}
      />
    </div>
    <div class="flex h-[26px] items-center gap-4">
      <label class="flex items-center gap-1.5">
        <input type="checkbox" bind:checked={isArray} />
        {t("triggers.variable.array")}
      </label>
      {#if isArray}
        <label class="flex items-center gap-1.5">
          {t("triggers.variable.size")}
          <span class="w-[90px]">
            <input class={box} type="number" min="1" max={mostSize} required bind:value={size} />
          </span>
        </label>
      {/if}
    </div>
    {#if chosen?.object}
      {@const kind = chosen.object}
      <div>
        <span class={label}>{t("triggers.variable.initial")}</span>
        <div class="flex items-center gap-1">
          <button
            type="button"
            class="flex min-w-0 flex-1 items-center gap-1.5 rounded-ui border border-transparent bg-field px-2 py-1 text-left text-normal hover:border-muted"
            aria-label={t("triggers.variable.initial")}
            aria-haspopup="dialog"
            aria-expanded={searching}
            bind:this={objectButton}
            onclick={() => (searching = !searching)}
          >
            {#if object}<Picture path={iconPath(object)} class="size-4" />{/if}
            <span class="truncate">{object ? fullName(object) : initial || t("triggers.variable.default")}</span>
          </button>
          {#if initial}
            <DialogButton onclick={() => (initial = "")}>{t("triggers.variable.clear")}</DialogButton>
          {/if}
        </div>
        {#if searching && objectButton}
          <ObjectPicker
            {lists}
            kinds={[kind]}
            anchor={objectButton}
            onpick={({ entry }) => (initial = entry.id)}
            onclose={() => (searching = false)}
          />
        {/if}
      </div>
    {:else if chosen?.value}
      <label>
        <span class={label}>{t("triggers.variable.initial")}</span>
        <input
          class={box}
          spellcheck="false"
          placeholder={t("triggers.variable.default")}
          bind:value={initial}
        />
      </label>
    {:else if starts.length > 1}
      <div>
        <span class={label}>{t("triggers.variable.initial")}</span>
        <Select
          options={starts}
          value={initial}
          label={t("triggers.variable.initial")}
          onpick={(value) => (initial = value)}
        />
      </div>
    {/if}
    {#if problem}<p class="m-0 text-warning" role="alert">{problem}</p>{/if}
  </form>
  {#snippet actions()}
    <DialogButton onclick={closeDialog}>{t("dialog.cancel")}</DialogButton>
    <DialogButton look="primary" form="variable">{t("triggers.variable.save")}</DialogButton>
  {/snippet}
</Dialog>

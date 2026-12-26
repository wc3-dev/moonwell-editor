<script lang="ts">
/** The variable selected: its name, its type, whether it is an array, and what it starts with. Each change is sent at once. */
import type { CatalogView, VariableView } from "../bridge/index.ts";
import {
  boxLook,
  CheckRow,
  NumberRow,
  Row,
  Rows,
  Section,
  SelectRow,
  TextButton,
  TextRow,
  t,
} from "../controls/index.ts";
import { fullName, iconPath, ObjectPicker, Picture } from "../lists/index.ts";
import type { TriggerEditor } from "./editor.svelte.ts";

type Props = { editor: TriggerEditor; catalog: CatalogView; variable: VariableView };

let { editor, catalog, variable }: Props = $props();

const { lists } = $derived(editor);
const { set, refused } = $derived(editor.variable);
const { name, type, isArray, size, initial } = $derived(variable);

let objectButton: HTMLButtonElement | undefined = $state();
let searching = $state(false);

const types = $derived(catalog.variableTypes.map(({ key, title }) => ({ of: key, name: title })));
const chosen = $derived(catalog.variableTypes.find(({ key }) => key === type));
const starts = $derived([
  { of: "", name: t("triggers.variable.default") },
  ...(chosen?.presets ?? []).map(({ value, text }) => ({ of: value, name: text })),
]);
const object = $derived(chosen?.object && initial ? lists.find(chosen.object, initial) : undefined);

// The game's arrays end at 32767 (JASS_MAX_ARRAY_SIZE), and World Editor's script fills one up to its size.
const mostSize = 32767;

/** Puts the cursor in the name, once the user asks for the values. */
function firstValue(rows: HTMLElement): void {
  if (!editor.asksValue) return;
  editor.asksValue = false;
  const box = rows.querySelector("input");
  box?.focus();
  box?.select();
}
</script>

<Section title={t("triggers.variable")}>
  <div {@attach firstValue}>
    <Rows>
      <TextRow
        label={t("triggers.name")}
        value={name}
        onset={(typed) => set({ name: typed.trim() })}
      />
      <SelectRow
        label={t("triggers.variable.type")}
        options={types}
        value={type}
        missing={variable.typeTitle}
        onpick={(type) => set({ type, initial: "" })}
      />
      <Row label="">
        <CheckRow
          name={t("triggers.variable.array")}
          on={isArray}
          onchange={(isArray) => set({ isArray, size: 1 })}
        />
      </Row>
      {#if isArray}
        <NumberRow
          label={t("triggers.variable.size")}
          value={size}
          least={1}
          most={mostSize}
          whole
          onset={(size) => set({ size })}
        />
      {/if}
      {#if chosen?.object}
        {@const kind = chosen.object}
        <Row label={t("triggers.variable.initial")}>
          <div class="flex items-center gap-1">
            <button
              type="button"
              class="flex min-w-0 flex-1 items-center gap-1.5 px-1.5 text-left hover:border-muted {boxLook()}"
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
              <TextButton onclick={() => set({ initial: "" })}>{t("triggers.variable.clear")}</TextButton>
            {/if}
          </div>
          {#if searching && objectButton}
            <ObjectPicker
              {lists}
              kinds={[kind]}
              anchor={objectButton}
              onpick={({ entry }) => void set({ initial: entry.id })}
              onclose={() => (searching = false)}
            />
          {/if}
        </Row>
      {:else if chosen?.value}
        <TextRow
          label={t("triggers.variable.initial")}
          value={initial}
          placeholder={t("triggers.variable.default")}
          lines={chosen.lines}
          onset={(initial) => set({ initial })}
        />
      {:else if starts.length > 1}
        <SelectRow
          label={t("triggers.variable.initial")}
          options={starts}
          value={initial}
          onpick={(initial) => set({ initial })}
        />
      {/if}
    </Rows>
  </div>
  {#if refused}<p class="m-0 mt-2 text-warning" role="alert">{refused}</p>{/if}
</Section>

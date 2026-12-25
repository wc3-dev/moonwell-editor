<script lang="ts">
/**
 * Asks for a function of a kind, by its category and typed text. The one chosen, at first the first that is found, has its
 * sentence and World Editor's hint under the list. The arrow keys choose another from the box, and Enter picks it.
 */
import type { CatalogView, FunctionEntry, FunctionKind } from "../bridge/index.ts";
import { Dialog, DialogButton, Select, t } from "../controls/index.ts";
import { addsName } from "./menus.ts";

type Props = {
  catalog: CatalogView;
  kind: FunctionKind;
  /** The function that is changed, which is the one chosen at first; none when one is added. */
  current?: string;
  onpick: (name: string) => void;
  oncancel: () => void;
};

let { catalog, kind, current, onpick, oncancel }: Props = $props();

let category = $state("");
let text = $state("");
let name = $derived(current);

const title = $derived(current === undefined ? addsName(kind) : t("triggers.function.change"));
const ofKind = $derived(
  catalog.functions
    .filter((each) => each.kind === kind)
    .toSorted((one, other) => one.title.localeCompare(other.title)),
);
const options = $derived.by(() => {
  const used = new Set(ofKind.map((each) => each.category));
  return [
    { value: "", label: t("triggers.function.all") },
    ...catalog.categories
      .filter(({ key }) => used.has(key))
      .map(({ key, title }) => ({ value: key, label: title })),
  ];
});
const found = $derived.by(() => {
  const words = text.toLowerCase().split(/\s+/).filter(Boolean);
  return ofKind.filter((each) => {
    if (category !== "" && each.category !== category) return false;
    const title = each.title.toLowerCase();
    return words.every((word) => title.includes(word));
  });
});
const chosen = $derived<FunctionEntry | undefined>(
  found.find((each) => each.name === name) ?? found[0],
);
const sentence = $derived(
  chosen?.sentence.map(({ text, argument }) => (argument === null ? text : `[${text}]`)).join(""),
);

const pick = () => chosen && onpick(chosen.name);
const beside: Record<string, number> = { ArrowUp: -1, ArrowDown: 1 };

function onkeydown(event: KeyboardEvent): void {
  if (event.isComposing) return;
  const step = beside[event.key];
  if (step !== undefined && chosen) name = found[found.indexOf(chosen) + step]?.name ?? name;
  else if (event.key === "Enter") pick();
  else return;
  event.preventDefault();
}

function reveal(option: HTMLElement): void {
  option.scrollIntoView({ block: "nearest" });
}
</script>

<Dialog {title} {oncancel} large>
  <div class="flex flex-col gap-2">
    <div class="flex items-center gap-2">
      <Select
        {options}
        value={category}
        label={t("triggers.function.category")}
        onpick={(value) => (category = value)}
        snug
      />
      <input
        class="w-0 min-w-0 flex-1 rounded-ui border border-transparent bg-field px-2 py-1 text-normal outline-none focus:border-accent"
        placeholder={t("triggers.function.filter")}
        aria-label={t("triggers.function.filter")}
        bind:value={text}
        {onkeydown}
      />
    </div>
    <div class="h-[340px] overflow-auto rounded-ui border border-line" role="listbox" aria-label={title}>
      <!-- A click on one leaves the cursor in the box, for its keys. -->
      {#each found as each (each.name)}
        <button
          type="button"
          role="option"
          tabindex="-1"
          aria-selected={each === chosen}
          class="block w-full px-2 py-[3px] text-left {each === chosen
            ? 'bg-accent-background text-normal'
            : 'text-soft hover:bg-hover'}"
          onpointerdown={(event) => event.preventDefault()}
          onclick={() => (name = each.name)}
          ondblclick={pick}
          {@attach each === chosen && reveal}
        >
          {each.title}
        </button>
      {:else}
        <p class="m-0 p-2 text-muted">{t("triggers.function.none")}</p>
      {/each}
    </div>
    <div class="min-h-[52px]">
      <p class="m-0 text-normal">{sentence}</p>
      {#if chosen?.hint}<p class="m-0 mt-1 text-muted">{chosen.hint}</p>{/if}
    </div>
  </div>
  {#snippet actions()}
    <DialogButton onclick={oncancel}>{t("dialog.cancel")}</DialogButton>
    <DialogButton look="primary" onclick={() => void pick()}>
      {current === undefined ? t("triggers.function.add") : t("triggers.function.pick")}
    </DialogButton>
  {/snippet}
</Dialog>

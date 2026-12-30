<script lang="ts">
/** What is under a line that is written: what its words mean or, with none typed, the game's functions by their category. */
import type {
  CatalogView,
  FunctionEntry,
  FunctionKind,
  Meaning,
  MeaningPart,
} from "../bridge/index.ts";
import { t } from "../controls/index.ts";
import CategoryIcon from "./CategoryIcon.svelte";
import type { TriggerEditor } from "./editor.svelte.ts";
import { isOf } from "./functionActions.ts";
import type { ListKind } from "./here.svelte.ts";

type Props = {
  editor: TriggerEditor;
  catalog: CatalogView;
  /** Null for an event, a condition or an action, each of which then says what it is. */
  kind: ListKind | null;
  /** The list's id, which the box names it by. */
  list: string;
  /** Null while nothing is typed. */
  meanings: readonly Meaning[] | null;
  offered: readonly FunctionEntry[];
  /** The key of the category that shows; "" for the functions that are used most. */
  category: string;
  /** The place of the one that is lit. */
  at: number;
  refused: string;
  ontake: (index: number) => void;
};

let {
  editor,
  catalog,
  kind,
  list,
  meanings,
  offered,
  category = $bindable(),
  at = $bindable(),
  refused,
  ontake,
}: Props = $props();

const categories = $derived.by(() => {
  const used = new Set(
    catalog.functions.filter((each) => isOf(each, kind)).map((each) => each.category),
  );
  return catalog.categories.filter(({ key }) => used.has(key));
});

const hint = $derived.by(() => {
  const lit = (meanings ?? offered)[at];
  return catalog.functions.find((each) => each.kind === lit?.kind && each.name === lit.name)?.hint;
});

const kindNames: Partial<Record<FunctionKind, string>> = {
  event: t("triggers.function.event"),
  condition: t("triggers.function.condition"),
  action: t("triggers.function.action"),
};

/** A sentence with the names of what goes in it; the title for one without words of its own, as each comparison has the same. */
const readsOf = ({ sentence, title }: FunctionEntry): MeaningPart[] =>
  sentence.some(({ text, argument }) => argument === null && text.trim() !== "")
    ? sentence.map(({ text, argument }) => ({ text, said: argument === null ? null : false }))
    : [{ text: title, said: null }];

let scroller: HTMLElement | undefined = $state();
// Of other ones the first is lit again, and shows wherever the list was scrolled to.
$effect(() => {
  void meanings;
  void offered;
  if (at === 0 && scroller) scroller.scrollTop = 0;
  else scroller?.querySelector(`[id="${list}-${at}"]`)?.scrollIntoView?.({ block: "nearest" });
});
</script>

{#snippet row(index: number, of: FunctionKind, icon: string, parts: readonly MeaningPart[], title: string, note: string)}
  <button
    type="button"
    role="option"
    id="{list}-{index}"
    tabindex="-1"
    aria-selected={index === at}
    class="flex w-full items-start gap-1.5 rounded-ui px-1.5 py-[2px] text-left {index === at
      ? 'bg-selection text-normal'
      : 'text-soft hover:bg-hover'}"
    {title}
    onclick={() => ontake(index)}
  >
    <CategoryIcon path={editor.icons.get(icon) ?? ""} class="mt-0.5 size-4" />
    <span class="min-w-0 flex-1 wrap-anywhere">
      {#each parts as { text, said }, at (at)}{#if said === null}{text}{:else}<span
            class="font-medium text-accent-text {said ? 'rounded-[4px] bg-raised box-decoration-clone px-1' : ''}">{text}</span
          >{/if}{/each}
      {#if note}<span class="block text-small {index === at ? 'text-warning' : 'text-faint'}">{note}</span>{/if}
    </span>
    {#if !kind}<span class="shrink-0 text-small {index === at ? 'text-muted' : 'text-faint'}">{kindNames[of]}</span>{/if}
  </button>
{/snippet}

<!-- svelte-ignore a11y_no_static_element_interactions (a press in it leaves the cursor in the box) -->
<div class="flex w-[480px] max-w-[calc(100vw-24px)] flex-col" onpointerdown={(event) => event.preventDefault()}>
  {#if refused}<p class="m-0 px-1.5 py-1 text-warning" role="alert">{refused}</p>{/if}
  <div class="flex min-h-0">
    {#if !meanings}
      <div
        class="flex h-[290px] w-[150px] shrink-0 flex-col overflow-auto border-r border-line-faint pr-0.5"
        role="group"
        aria-label={t("triggers.write.categories")}
      >
        {#each [{ key: "", title: t("triggers.write.often"), icon: "" }, ...categories] as { key, title, icon } (key)}
          <button
            type="button"
            tabindex="-1"
            class="flex h-[22px] shrink-0 items-center gap-1.5 rounded-ui px-1.5 text-left {key === category
              ? 'bg-accent-background text-accent-text'
              : 'text-soft hover:bg-hover'}"
            {title}
            aria-pressed={key === category}
            onclick={() => {
              category = key;
              at = 0;
            }}
          >
            {#if icon}<CategoryIcon path={icon} />{/if}
            <span class="truncate">{title}</span>
          </button>
        {/each}
      </div>
    {/if}
    <div
      class="min-w-0 flex-1 overflow-auto {meanings ? 'max-h-[320px]' : 'h-[290px] pl-0.5'}"
      role="listbox"
      id={list}
      aria-label={t("triggers.write.found")}
      bind:this={scroller}
    >
      {#if meanings}
        {#each meanings as { kind, name, title, category, sentence, test, unused, changes }, index (`${changes} ${kind} ${name}`)}
          {@const parts = test ? [{ text: t("triggers.write.if"), said: null }, ...sentence] : sentence}
          {@const said = unused.map((word) => `“${word}”`).join(", ")}
          {@render row(index, kind, category, parts, title, unused.length > 0 ? t("triggers.write.unused", { words: said }) : "")}
        {/each}
        {#if meanings.length === 0}
          <p class="m-0 px-1.5 py-1 text-muted">{t("triggers.write.none")}</p>
        {/if}
      {:else}
        {#each offered as entry, index (`${entry.kind} ${entry.name}`)}
          {@render row(index, entry.kind, entry.category, readsOf(entry), entry.title, "")}
        {/each}
      {/if}
    </div>
  </div>
  {#if hint}<p class="m-0 border-t border-line-faint px-1.5 py-1 text-small text-muted">{hint}</p>{/if}
  <p class="m-0 border-t border-line-faint px-1.5 pt-1 pb-0.5 text-small text-faint">{t("triggers.write.keys")}</p>
</div>

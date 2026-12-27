<script lang="ts">
/**
 * The shelf of the trigger editor: the game's events, conditions and actions, by their category and typed text, one kind of them
 * or all, where the one picked goes to the list of its own kind. The one chosen has its sentence and World Editor's hint beside the list, and where it goes. Enter, a double click or the button puts it
 * there, and a drag puts it anywhere on the grid.
 */
import Asterisk from "@lucide/svelte/icons/asterisk";
import X from "@lucide/svelte/icons/x";
import type { FunctionEntry } from "../bridge/index.ts";
import { IconButton, nameWithKey, TextButton, t } from "../controls/index.ts";
import { FoundList } from "../functions/index.ts";
import { type Listing, PickList } from "../lists/index.ts";
import CategoryIcon from "./CategoryIcon.svelte";
import type { TriggerEditor } from "./editor.svelte.ts";
import { functionKey, type ListKind } from "./here.svelte.ts";
import { functionIcons, listNames } from "./looks.ts";

let { editor }: { editor: TriggerEditor } = $props();

const { catalog, functions, goal, here, readOnly } = $derived(editor);
const { offer } = $derived(here);
const { kind, category, text } = $derived(offer);

type Entry = FunctionEntry & { kind: ListKind };
type Shown = Listing & { entry: Entry };

const anyKind = t("triggers.function.any");
const kindNames: Record<ListKind, string> = {
  event: t("triggers.function.event"),
  condition: t("triggers.function.condition"),
  action: t("triggers.function.action"),
};

const ofKind = $derived<Shown[]>(
  (catalog?.functions ?? [])
    .filter((each): each is Entry => (kind ? each.kind === kind : each.kind !== "call"))
    .toSorted((one, other) => one.title.localeCompare(other.title))
    .map((entry) => ({
      key: functionKey(entry.kind, entry.name),
      name: entry.title,
      icon: editor.icons.get(entry.category) ?? "",
      note: kind ? "" : kindNames[entry.kind],
      entry,
    })),
);
const categories = $derived.by(() => {
  const used = new Set(ofKind.map(({ entry }) => entry.category));
  return [
    { key: "", name: t("triggers.function.all") },
    ...(catalog?.categories ?? [])
      .filter(({ key }) => used.has(key))
      .map(({ key, title, icon }) => ({ key, name: title, icon })),
  ];
});
const found = $derived.by(() => {
  const words = text.toLowerCase().split(/\s+/).filter(Boolean);
  return ofKind.filter(({ name, entry }) => {
    if (category !== "" && entry.category !== category) return false;
    const title = name.toLowerCase();
    return words.every((word) => title.includes(word));
  });
});
const chosen = $derived((found.find(({ key }) => key === offer.chosen) ?? found[0])?.entry);
const sentence = $derived(
  chosen?.sentence.map(({ text, argument }) => (argument === null ? text : `[${text}]`)).join(""),
);

let box: HTMLInputElement | undefined;

async function put(key: string): Promise<void> {
  const picked = found.find((each) => each.key === key);
  if (!picked) return;
  await functions.put(picked.entry);
  // What is typed next finds another.
  box?.select();
}

function atBox(input: HTMLInputElement): void {
  box = input;
  $effect(() => {
    if (!editor.asksFunction) return;
    editor.asksFunction = false;
    input.focus();
    input.select();
  });
}
</script>

{#snippet picture(path: string)}<CategoryIcon {path} />{/snippet}

<section
  class="flex min-h-0 min-w-0 overflow-hidden rounded-ui bg-panel"
  aria-label={t("triggers.functions")}
>
  <div class="flex w-[30%] min-w-[110px] max-w-[200px] shrink-0 flex-col gap-1.5 border-r border-line-faint px-2 py-2">
    <div class="flex gap-0.5" role="group" aria-label={t("triggers.function.kind")}>
      <IconButton
        name={anyKind}
        title={nameWithKey(editor, anyKind, "addFunction")}
        icon={Asterisk}
        size={16}
        class="rounded-ui p-1"
        pressed={kind === null}
        onclick={() => functions.show(null)}
      />
      {#each functionIcons as [each, icon] (each)}
        <IconButton
          name={listNames[each]}
          {icon}
          size={16}
          class="rounded-ui p-1"
          pressed={kind === each}
          onclick={() => functions.show(each)}
        />
      {/each}
    </div>
    <PickList
      label={t("triggers.function.category")}
      items={categories}
      picked={category}
      onpick={(picked) => (offer.category = picked)}
      {picture}
    />
  </div>
  <div class="flex min-h-0 min-w-0 flex-1 flex-col px-2 py-2">
    <FoundList
      label={kind ? listNames[kind] : anyKind}
      finds={t("triggers.function.filter")}
      bind:text={offer.text}
      items={found}
      bind:at={offer.chosen}
      ontake={(key) => void put(key)}
      onclick={(key) => (offer.chosen = key)}
      ondblclick={(key) => void put(key)}
      ondragstart={readOnly
        ? undefined
        : (event, { entry }) => editor.drag.startNew(event, entry)}
      ondragend={editor.drag.end}
      none={catalog ? t("triggers.function.none") : ""}
      box={atBox}
      {picture}
    />
  </div>
  <div class="flex w-[34%] min-w-[130px] max-w-[260px] shrink-0 flex-col gap-2 overflow-auto border-l border-line-faint px-2.5 py-2">
    {#if chosen}
      <p class="m-0 text-normal wrap-anywhere">{sentence}</p>
      {#if chosen.hint}<p class="m-0 text-muted">{chosen.hint}</p>{/if}
    {/if}
    <div class="mt-auto flex flex-col items-start gap-1">
      {#if goal}
        <p class="m-0 flex items-center gap-1 text-small text-muted">
          <span>{t(goal.changes ? "triggers.function.inPlaceOf" : "triggers.function.goesTo", { place: goal.name(chosen?.kind ?? kind) })}</span>
          {#if goal.changes || goal.place.parent}
            <IconButton
              name={t("triggers.function.elsewhere")}
              icon={X}
              size={12}
              onclick={() => (here.goal = null)}
            />
          {/if}
        </p>
      {:else if !readOnly}
        <p class="m-0 text-small text-muted">{t("triggers.function.nowhere")}</p>
      {/if}
      <TextButton disabled={!goal || !chosen} onclick={() => chosen && void put(functionKey(chosen.kind, chosen.name))}>
        {goal?.changes ? t("triggers.function.pick") : t("triggers.function.add")}
      </TextButton>
    </div>
  </div>
</section>

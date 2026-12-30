<script lang="ts">
/**
 * What is under the box of an open value: what the value is of, a control that suits it, such as the players' colours or a direction
 * to turn, and the list of everything it can be.
 */
import type { GivenValue, ParameterChoices } from "../bridge/index.ts";
import { icons, t } from "../controls/index.ts";
import { ListingLine } from "../lists/index.ts";
import type { OpenInTrigger, TriggerEditor } from "./editor.svelte.ts";
import { groupNames, type Offer, type Offers } from "./offers.ts";
import ValueControl from "./ValueControl.svelte";

type Props = Offers & {
  editor: TriggerEditor;
  open: OpenInTrigger;
  /** Null until the core has said. */
  choices: ParameterChoices | null;
  /** The place of the one that is lit. */
  at: number;
  /** The list's id, which the box names it by. */
  list: string;
  problem: string;
  /** What stands in the box. */
  text: string;
  isTyping: boolean;
  ontake: (value: GivenValue | null) => void;
  /** Puts something in the box, as if it were typed. By a key, that is still for what has the focus here, such as the dial. */
  ontype: (text: string, byKey: boolean) => void;
};

let {
  editor,
  open,
  choices,
  offers,
  more,
  at,
  list,
  problem,
  text,
  isTyping,
  ontake,
  ontype,
}: Props = $props();

const name = $derived(open.held.name || t("parameter.index"));
/** Whether a key was pressed here last, and not the mouse. */
let usesKeys = false;
const canPoint = $derived(Boolean(choices?.clicks.length) && editor.map.canShow);

let scroller: HTMLElement | undefined = $state();
$effect(() => {
  void offers;
  const row = scroller?.querySelector(`[id="${list}-${at}"]`);
  // The first shows with the heading over it.
  if (at === 0) scroller?.scrollTo?.({ top: 0 });
  else row?.scrollIntoView?.({ block: "nearest" });
});

/** The heading before one, where another group begins; none while the best comes first. */
const headingOf = (offer: Offer, before: Offer | undefined): string =>
  isTyping || offer.group === before?.group ? "" : t(groupNames[offer.group]);

/** How many more there are, after the last one of a group. */
const restOf = (offer: Offer, next: Offer | undefined): number =>
  offer.group === next?.group ? 0 : (more[offer.group] ?? 0);
</script>

<!-- svelte-ignore a11y_no_static_element_interactions (a press in it leaves the cursor in the box) -->
<div
  class="flex max-h-[clamp(240px,var(--bits-popover-content-available-height,420px)-8px,420px)] w-[350px] flex-col"
  onkeydowncapture={() => (usesKeys = true)}
  onpointerdowncapture={() => (usesKeys = false)}
  onpointerdown={(event) => {
    if (!(event.target as Element).closest("input, svg[role=slider]")) event.preventDefault();
  }}
>
  <div class="flex items-center gap-2 px-1.5 pt-1 pb-1.5 text-small text-muted">
    <span class="flex min-w-0 flex-wrap items-center gap-1">
      {#each open.around.slice(1) as { name, path } (path)}
        <button type="button" class="hover:text-normal" onclick={() => editor.functions.openBeside(path)}
          >{name}</button
        >
        <span aria-hidden="true">›</span>
      {/each}
      <span class="text-normal">{name}</span>
    </span>
    {#if canPoint}
      <span class="ml-auto flex shrink-0 items-center gap-1">
        <icons.pointer size={12} />
        {t("triggers.value.orMap")}
      </span>
    {/if}
  </div>

  {#if choices}
    <ValueControl {editor} held={open.held} {choices} {text} {isTyping} {ontake} ontype={(text) => ontype(text, usesKeys)} />
  {/if}
  {#if problem}<p class="m-0 px-1.5 pb-1 text-warning" role="alert">{problem}</p>{/if}

  <div
    class="min-h-0 flex-1 overflow-auto"
    role="listbox"
    id={list}
    aria-label={name}
    bind:this={scroller}
  >
    {#each offers as offer, index (offer.key)}
      {@const heading = headingOf(offer, offers[index - 1])}
      {@const rest = restOf(offer, offers[index + 1])}
      {#if heading}
        <p class="m-0 px-1.5 pt-1.5 pb-0.5 text-small text-faint" role="presentation">{heading}</p>
      {/if}
      <button
        type="button"
        role="option"
        id="{list}-{index}"
        tabindex="-1"
        aria-selected={index === at}
        class="flex min-h-[22px] w-full items-center gap-1.5 rounded-ui px-1.5 text-left {index === at
          ? 'bg-selection text-normal'
          : `${offer.group === 'empty' ? 'text-faint' : 'text-soft'} hover:bg-hover`}"
        title={offer.text}
        onclick={() => ontake(offer.value)}
        onpointerenter={() => editor.map.look(offer.value)}
        onpointerleave={() => editor.map.look(null)}
      >
        <ListingLine
          of={{
            key: offer.key,
            name: offer.text,
            note: isTyping && offer.group === "empty" ? t("triggers.value.isEmpty") : offer.note,
            icon: offer.icon,
          }}
        />
      </button>
      {#if rest > 0}
        <p class="m-0 px-1.5 pb-0.5 text-small text-faint">{t("triggers.value.more", { count: rest })}</p>
      {/if}
    {/each}
    {#if offers.length === 0 && choices}
      <p class="m-0 px-1.5 py-1 text-muted">
        {t(isTyping ? "parameter.noMatch" : "triggers.value.searchObjects")}
      </p>
    {/if}
  </div>
  <p class="m-0 border-t border-line-faint px-1.5 pt-1 pb-0.5 text-small text-faint">
    {t("triggers.value.keys")}
  </p>
</div>

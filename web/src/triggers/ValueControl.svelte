<script lang="ts">
/** The quick way to a value of some types: the players' colours, the icons of objects, a direction to turn, or a number to step. */
import Minus from "@lucide/svelte/icons/minus";
import Plus from "@lucide/svelte/icons/plus";
import {
  type GivenValue,
  type ParameterChoices,
  type ParameterView,
  playerRules,
} from "../bridge/index.ts";
import { IconButton, PlayerColors, t } from "../controls/index.ts";
import { fullName, iconPath, Picture } from "../lists/index.ts";
import Dial from "./Dial.svelte";
import type { TriggerEditor } from "./editor.svelte.ts";
import { typedIn, typedValue } from "./offers.ts";

type Props = {
  editor: TriggerEditor;
  held: ParameterView;
  choices: ParameterChoices;
  /** What stands in the box. */
  text: string;
  isTyping: boolean;
  ontake: (value: GivenValue) => void;
  ontype: (text: string) => void;
};

let { editor, held, choices, text, isTyping, ontake, ontype }: Props = $props();

const mostIcons = 45;

/** The presets that are players, by their number, such as `Player07`. */
const players = $derived(
  new Map(
    choices.presets.flatMap(({ value }) => {
      const number = /^Player(\d\d)$/.exec(value)?.[1];
      return number === undefined ? [] : [[Number(number), value] as const];
    }),
  ),
);
const player = $derived(
  held.kind === "preset" ? [...players].find(([, key]) => key === held.value)?.[0] : -1,
);

/** The map's own objects of the kind, then the game's, that have an icon. */
const objects = $derived.by(() => {
  if (!choices.object || isTyping) return [];
  const all = (editor.lists.shown(choices.object) ?? []).filter((entry) => iconPath(entry) !== "");
  const own = all.filter(({ baseId }) => baseId !== null);
  return [...own, ...all.filter(({ baseId }) => baseId === null)].slice(0, mostIcons);
});

const { number } = $derived(choices);
const least = $derived(number?.least ?? Number.NEGATIVE_INFINITY);
const most = $derived(number?.most ?? Number.POSITIVE_INFINITY);
const now = $derived(
  Number(typedIn(choices, text, held.typed) ?? (held.typed || (number?.least ?? 0))),
);
/** Where the dial stands. A named direction says its own: `Default building facing (270)`. */
const angle = $derived.by(() => {
  const named = text === "" ? /\((\d+)\)$/.exec(held.text)?.[1] : undefined;
  return Number(named ?? (Number.isFinite(now) ? now : 0));
});
/** The numbers beside the steps: the usual ones of the size that its limits have. */
const quick = $derived.by(() => {
  if (!number) return [];
  const isPart = number.least !== null && number.most !== null;
  const all = isPart
    ? [0, 10, 25, 50, 75, 100]
    : number.whole
      ? [1, 2, 3, 5, 10, 50, 100]
      : [0.5, 1, 2, 5, 10, 30];
  return all.filter((each) => each >= least && each <= most);
});

function step(by: number): void {
  const next = Math.min(Math.max(now + by, least), most);
  ontype(String(Math.round(next * 1000) / 1000));
}
</script>

{#if players.size > 0 && !isTyping}
  <div class="px-1.5 pb-1.5">
    <PlayerColors
      label={t("triggers.value.players")}
      player={player ?? -1}
      onpick={(picked) => {
        const key = players.get(picked);
        if (key && picked < playerRules.colors.length) ontake({ kind: "preset", value: key, inside: null });
      }}
    />
  </div>
{:else if objects.length > 0}
  <div class="mx-1 mb-1 flex max-h-[104px] flex-wrap gap-0.5 overflow-auto" role="group" aria-label={t("triggers.value.icons")}>
    {#each objects as entry (entry.id)}
      <button
        type="button"
        class="rounded-[4px] border p-px {held.value === entry.id ? 'border-accent' : 'border-transparent hover:border-muted'}"
        title="{fullName(entry)} · {entry.id}"
        aria-label={fullName(entry)}
        onclick={() => ontake(typedValue(entry.id))}
      >
        <Picture path={iconPath(entry)} class="size-7" />
      </button>
    {/each}
  </div>
{:else if number?.angle}
  <div class="px-1.5 pb-1.5">
    <Dial label={t("triggers.value.direction")} {angle} onturn={(angle) => ontype(String(angle))} />
  </div>
{:else if number}
  <div class="flex items-center gap-1 px-1.5 pb-1.5">
    <IconButton name={t("triggers.value.less")} icon={Minus} size={13} class="rounded-ui bg-raised p-1" onclick={() => step(-1)} />
    <IconButton name={t("triggers.value.moreOf")} icon={Plus} size={13} class="rounded-ui bg-raised p-1" onclick={() => step(1)} />
    {#if number.least !== null && number.most !== null}
      <input
        type="range"
        class="min-w-0 flex-1 accent-[var(--accent-normal)]"
        aria-label={held.name}
        min={number.least}
        max={number.most}
        step={number.whole ? 1 : (number.most - number.least) / 100}
        value={now}
        oninput={({ currentTarget }) => ontype(currentTarget.value)}
      />
    {/if}
    <span class="flex flex-wrap gap-0.5">
      {#each quick as each (each)}
        <button
          type="button"
          class="rounded-ui bg-raised px-1.5 py-0.5 font-mono text-mono text-soft hover:bg-hover hover:text-normal"
          onclick={() => ontake(typedValue(String(each)))}>{each}</button
        >
      {/each}
    </span>
  </div>
{/if}

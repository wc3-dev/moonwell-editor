<script lang="ts">
/**
 * An object's tooltip as the game shows it (mdlsvensson, 2026-10-27): its icon, its title with its key, what it costs, and its
 * text. A hero's ability has a second box, for learning it. What the game fills in and the editor cannot is dimmed.
 */
import type { ObjectView } from "../bridge/index.ts";
import { t } from "../controls/index.ts";
import { Picture } from "../lists/index.ts";
import Costs from "./Costs.svelte";
import LevelPicker from "./LevelPicker.svelte";
import { boxLook, iconLook } from "./look.ts";
import { cssColor, type Piece } from "./markup.ts";
import { boxesOf, costsOf, iconOf, type ShownBox, shownBox } from "./tooltip.ts";

type Props = {
  object: ObjectView;
  /** The level that shows, from 1. An object with fewer shows its last. */
  level?: number;
};

let { object, level = $bindable(1) }: Props = $props();

const at = $derived(Math.min(level, Math.max(1, object.levels)));
const shown = $derived.by(() => {
  const boxes = boxesOf(object, at).map((box) => ({
    name: box.name,
    ...shownBox(object, box, at),
  }));
  const written = boxes.filter(({ title, text }) => title.length + text.length > 0);
  return {
    main: written.find(({ name }) => name === "main"),
    learn: written.find(({ name }) => name === "learn"),
  };
});
</script>

{#snippet lines(all: Piece[][])}
  {#each all as line, at (at)}
    <div class="min-h-[1.35em]">
      {#each line as piece, at (at)}
        {#if piece.type !== "break"}
          <span
            class="whitespace-pre-wrap {piece.type === 'placeholder' ? 'opacity-45' : ''}"
            style:color={cssColor(piece.color)}>{piece.type === "text" ? piece.text : piece.code}</span
          >
        {/if}
      {/each}
    </div>
  {/each}
{/snippet}

{#snippet textOf({ text }: ShownBox)}
  {#if text.length > 0}<div class="mt-2 break-words">{@render lines(text)}</div>{/if}
{/snippet}

{#if object.levels > 1}
  <div class="mb-1">
    <LevelPicker bind:level={() => at, (next) => (level = next)} levels={object.levels} />
  </div>
{/if}
<div class={boxLook}>
  {#if shown.main}
    <div class="flex items-start gap-2">
      <div class={iconLook}><Picture path={iconOf(object, at)} class="size-full" /></div>
      <div class="min-w-0 flex-1 break-words">
        <div class="font-semibold">{@render lines(shown.main.title)}</div>
        <Costs costs={costsOf(object, at)} />
      </div>
    </div>
    {@render textOf(shown.main)}
  {:else}
    <p class="m-0 text-white/40">{t("tooltip.none")}</p>
  {/if}
</div>
{#if shown.learn}
  <div class="mt-1.5 {boxLook}">
    <div class="break-words font-semibold">{@render lines(shown.learn.title)}</div>
    {@render textOf(shown.learn)}
  </div>
{/if}

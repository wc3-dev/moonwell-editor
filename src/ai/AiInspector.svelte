<script lang="ts">
/**
 * The inspector of the AI editor: what is done with the lines selected, and the values of the one that is, or how the attacks go while
 * none of them is, or what a script is.
 */
import { IconButton, icons, nameWithKey, t } from "../controls/index.ts";
import { Inspector, InspectorHead, ShownValue, ValueSection } from "../values/index.ts";
import AttackValues from "./AttackValues.svelte";
import type { AiEditor } from "./editor.svelte.ts";
import LineValues from "./LineValues.svelte";

let { editor }: { editor: AiEditor } = $props();

const { ai, files, lines, list, names, place, scripts, spot } = $derived(editor);
const { chosen, one: line } = $derived(lines);

const title = $derived.by(() => {
  if (line === null) return t("ai.linesChosen", { count: chosen.length });
  const named = list === "groups" ? ai?.groups : list === "conditions" ? ai?.conditions : [];
  return named?.[line]?.name ?? t("ai.line", { number: line + 1 });
});
const actions = $derived([
  {
    id: "lineUp",
    name: t("ai.moveUp"),
    icon: icons.arrowUp,
    off: !lines.canMove(-1),
    run: () => lines.moveBy(-1),
  },
  {
    id: "lineDown",
    name: t("ai.moveDown"),
    icon: icons.arrowDown,
    off: !lines.canMove(1),
    run: () => lines.moveBy(1),
  },
  {
    id: "duplicateLine",
    name: t("ai.duplicate"),
    icon: icons.duplicate,
    off: false,
    run: lines.duplicate,
  },
  {
    id: "deleteObject",
    name: t("ai.delete"),
    icon: icons.trash,
    off: false,
    run: () => lines.remove(),
  },
]);
</script>

<Inspector label={t("ai.inspector")}>
  {#snippet head()}
    {#if chosen.length > 0}
      <InspectorHead {title}>
        {#if place}
          {#each actions as { id, name, icon, off, run } (id)}
            <IconButton
              {name}
              title={nameWithKey(editor, name, id)}
              {icon}
              disabled={off}
              onclick={() => void run()}
            />
          {/each}
        {/if}
      </InspectorHead>
    {/if}
  {/snippet}
  {#if scripts.shown !== null}
    <ValueSection title={t("ai.script")} folding={editor.folding}>
      <ShownValue label={t("ai.scriptFile")} value={scripts.shown} />
      {#if files.starters}
        <ShownValue label={t("ai.starters")} value={files.starters.join(", ") || t("ai.noStarters")} prose />
      {/if}
    </ValueSection>
  {:else if ai && names && list && line !== null}
    {#key `${spot} ${line}`}
      <LineValues {editor} {ai} {names} {list} {line} />
    {/key}
  {:else if ai && list === "waves" && chosen.length === 0}
    {#key spot}
      <AttackValues {editor} {ai} />
    {/key}
  {:else if chosen.length === 0}
    <p class="mx-2 mt-1.5 text-muted">{t("ai.nothingChosen")}</p>
  {/if}
</Inspector>

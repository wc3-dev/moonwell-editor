<script lang="ts">
/**
 * What the stage shows of a trigger (mdlsvensson, 2026-12-26): what it is, its comment, and its events, conditions and actions
 * below each other as World Editor has them. It can be written with the keys alone: the arrows go along the lines, Tab goes into
 * the values of one, Enter begins a line under it, and what is typed on one changes it or is a new one.
 */
import { tick } from "svelte";
import type { FunctionView, TreeItem, TriggerView } from "../bridge/index.ts";
import { icons, t } from "../controls/index.ts";
import { parametersOf } from "../functions/index.ts";
import CommentBox from "./CommentBox.svelte";
import type { TriggerEditor } from "./editor.svelte.ts";
import FunctionLine from "./FunctionLine.svelte";
import FunctionList from "./FunctionList.svelte";
import { holds, placeBeside, spotOf } from "./functions.ts";
import ItemHeader from "./ItemHeader.svelte";
import { isLetter, linesOf } from "./lines.ts";
import { functionIcons, listNames } from "./looks.ts";
import { addsName, listMenu } from "./menus.ts";

type Props = { item: TreeItem; trigger: TriggerView; editor: TriggerEditor };

let { item, trigger, editor }: Props = $props();

const { drag, functions, here, readOnly } = $derived(editor);
const { id, description } = $derived(trigger);
const lists = $derived({
  event: trigger.events,
  condition: trigger.conditions,
  action: trigger.actions,
});

let element: HTMLElement | undefined = $state();

// What was put in the trigger shows, which can be a long way down it.
$effect(() => {
  const { reveals } = here;
  if (reveals === null) return;
  here.reveals = null;
  // The line that is written comes into view by itself.
  if (reveals === "writing") return;
  void tick().then(() => {
    element?.querySelector(`[data-function="${reveals}"]`)?.scrollIntoView({ block: "nearest" });
  });
});

// An undo can take away what the open box was in.
$effect(() => functions.dropGone());

// The lines have the keys once a box in them is gone, unless the user has gone to something else, such as the comment.
$effect(() => {
  if (!here.rests) return;
  here.rests = false;
  if (isFree(document.activeElement)) element?.focus({ preventScroll: true });
});

/** Whether nothing has the focus but what goes with a box of the lines: the box itself, or the map that was clicked for it. */
const isFree = (focused: Element | null): boolean =>
  !focused ||
  focused === document.body ||
  focused.closest("[data-write-line], [data-value-box], [data-map-beside]") !== null;

/** The keys of the lines, while no box or button in them has the focus. */
function onlinekey(event: KeyboardEvent): void {
  if (event.target !== element || event.isComposing) return;
  if (!lineKey(event)) return;
  event.preventDefault();
  // Neither the window's commands nor the map get it.
  event.stopPropagation();
}

function lineKey(event: KeyboardEvent): boolean {
  const lines = linesOf(trigger, (function_, block) => editor.isClosed(function_, block));
  const at = lines.findIndex((each) => each.id === here.line);
  const line = lines[at];
  const { key, altKey, ctrlKey, metaKey } = event;
  const by = { ArrowUp: -1, ArrowDown: 1 }[key];
  if (by !== undefined && !ctrlKey && !metaKey) {
    if (altKey) return !readOnly && line !== undefined && move(line, by);
    light(line ? lines[at + by] : lines[by > 0 ? 0 : lines.length - 1]);
    return true;
  }
  if (readOnly || !line || altKey || ctrlKey || metaKey) return false;
  if (key === "Tab" && !event.shiftKey) {
    // An If has none itself: those of the next line that has some.
    const next = lines.slice(at).find((each) => parametersOf(each).length > 0);
    const [first] = next ? parametersOf(next) : [];
    if (!next || !first) return false;
    functions.openParameter(id, next, first.path);
  } else if (key === "Enter") functions.askUnder(id, line);
  else if (key === "Delete") {
    // What is in it goes too.
    light(lines.slice(at + 1).find((each) => !holds(line, each.path)) ?? lines[at - 1]);
    void functions.delete(id, line.path);
  } else if (isLetter(event) && !editor.hasKey(event)) functions.typeOn(id, line, key);
  else return false;
  return true;
}

function light(line: FunctionView | undefined): void {
  if (!line) return;
  here.line = line.id;
  here.reveals = line.id;
}

/** Moves a line one up or down in the list that it is in. */
function move(line: FunctionView, by: number): boolean {
  const spot = spotOf(trigger, line.path);
  const index = (spot?.index ?? 0) + by;
  if (!spot || index < 0 || index >= spot.list.length) return true;
  void functions.move(id, line.path, id, placeBeside({ ...spot, index }, by > 0));
  return true;
}
</script>

<!-- svelte-ignore a11y_no_noninteractive_tabindex, a11y_no_noninteractive_element_interactions (the arrow keys go along its lines) -->
<div
  bind:this={element}
  class="group/lines h-full overflow-auto bg-panel px-4 pt-3 pb-[55vh] text-soft outline-none"
  data-lines
  role="group"
  aria-label={t("triggers.lines")}
  tabindex="0"
  onkeydown={onlinekey}
  ondragover={(event) => drag.overStage(event)}
  ondrop={drag.drop}
  ondragend={drag.end}
>
  <ItemHeader {editor} {item} {trigger} />
  <CommentBox
    value={description}
    disabled={readOnly}
    class="max-h-[6lh] min-h-[2lh]"
    onsend={(description) => editor.items.setOptions(id, { description })}
  />

  {#each functionIcons as [kind, Icon] (kind)}
    <section class="mt-3" aria-label={listNames[kind]} ondragover={(event) => drag.overList(event, id, kind)}>
      <div
        class="mb-1 flex items-center gap-2 rounded-ui px-2 py-1 font-semibold text-normal {drag.goesTo(id, kind)
          ? 'bg-accent-background'
          : 'bg-raised'}"
        role="presentation"
        oncontextmenu={(event) => editor.openMenu(event, listMenu(editor, id, kind))}
      >
        <span class="shrink-0 text-muted"><Icon size={15} /></span>
        {listNames[kind]}
      </div>
      <div class="pl-4">
        <FunctionList {editor} trigger={id} {kind} functions={lists[kind]}>
          {#snippet row(each)}<FunctionLine {trigger} function={each} {editor} />{/snippet}
        </FunctionList>
        {#if !readOnly && !editor.writing}
          <button
            type="button"
            class="flex w-full items-center gap-2 rounded-ui px-2 py-[3px] text-left text-faint hover:bg-hover hover:text-normal"
            tabindex="-1"
            onclick={() => functions.askNew(id, kind)}
          >
            <icons.plus size={14} class="mx-px" />{addsName(kind)}
          </button>
        {/if}
      </div>
    </section>
  {/each}
</div>

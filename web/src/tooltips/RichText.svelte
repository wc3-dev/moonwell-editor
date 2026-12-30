<script lang="ts">
/** A text of a tooltip that is edited as it looks. A `/` lists the values it can show (mdlsvensson, 2026-10-29). */
import { Popover } from "bits-ui";
import { untrack } from "svelte";
import { panelOpens } from "../controls/index.ts";
import type { Chip } from "./chips.ts";
import type { Suggestion } from "./suggestions.ts";
import { TextEditor } from "./textEditor.svelte.ts";

type Props = {
  /** The text as markup. */
  markup: string;
  label: string;
  oneLine?: boolean;
  /** The most characters the markup may have; null for any number. */
  limit: number | null;
  /** What a placeholder says in the text. */
  chipOf: (code: string) => Chip;
  /** The values a `/` lists for what is typed after it. */
  suggest: (asked: string) => Suggestion[];
  onchange: (markup: string) => void;
  /** The cursor came into the text: what colours and puts in values is for this one now. */
  onfocus: () => void;
  /** Gets what edits the text, as it comes. What it gives is called when that goes. */
  onthere: (editor: TextEditor) => () => void;
};

let {
  markup,
  label,
  oneLine = false,
  limit,
  chipOf,
  suggest,
  onchange,
  onfocus,
  onthere,
}: Props = $props();

const editor = untrack(
  () =>
    new TextEditor(
      {
        label,
        oneLine,
        limit,
        suggest: (asked) => suggest(asked),
        changed: (markup) => onchange(markup),
        focused: () => onfocus(),
      },
      markup,
      chipOf,
    ),
);
$effect(() => untrack(() => onthere(editor)));
$effect(() => editor.show(markup));
$effect(() => editor.describe(chipOf));

const list = $derived(editor.list);
const hasList = $derived(list !== null);
$effect(() => (hasList ? panelOpens(() => editor.closeList()) : undefined));

/** Keeps the value chosen in sight. */
const inSight = (chosen: boolean) => (row: HTMLElement) => {
  if (chosen) row.scrollIntoView?.({ block: "nearest" });
};
</script>

<div class="contents" {@attach untrack(() => editor.attach)}></div>

{#if list}
  {@const { place, values, chosen } = list}
  <Popover.Root open onOpenChange={(open) => !open && editor.closeList()}>
    <Popover.Portal>
      <Popover.Content
        customAnchor={{ getBoundingClientRect: () => place }}
        side="bottom"
        align="start"
        sideOffset={4}
        collisionPadding={8}
        trapFocus={false}
        onOpenAutoFocus={(event) => event.preventDefault()}
        onCloseAutoFocus={(event) => event.preventDefault()}
        onmousedown={(event) => {
          // The text keeps the focus, also when the scroll bar is pressed: without it the list closes.
          event.preventDefault();
        }}
        data-popup
        class="z-40 max-h-[min(280px,max(200px,var(--bits-popover-content-available-height)))] w-[380px] overflow-auto rounded-ui border border-line bg-panel p-0.5 text-soft outline-none"
      >
        <div role="listbox" aria-label={label}>
          {#each values as { code, name, owner, shown }, at (code)}
            <!-- The arrow keys and Enter are the text's, which keeps the focus. -->
            <div
              role="option"
              tabindex="-1"
              aria-selected={at === chosen}
              class="flex cursor-default items-center gap-2 rounded-ui px-2 py-0.5 {at === chosen
                ? 'bg-selection text-normal'
                : ''}"
              title={owner ? `${owner}: ${name}` : name}
              onpointerdown={(event) => {
                event.preventDefault();
                editor.pick(at);
              }}
              onpointermove={() => at !== chosen && editor.choose(at)}
              {@attach inSight(at === chosen)}
            >
              <span class="min-w-0 flex-1 truncate">
                {#if owner}<span class="text-muted">{`${owner}: `}</span>{/if}{name}
              </span>
              <span class="shrink-0 font-mono text-mono text-faint">{code}</span>
              {#if shown !== undefined}
                <span class="shrink-0 font-mono text-mono text-muted">{shown}</span>
              {/if}
            </div>
          {/each}
        </div>
      </Popover.Content>
    </Popover.Portal>
  </Popover.Root>
{/if}

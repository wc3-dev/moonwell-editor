<script lang="ts">
/** What the stage shows of a script, a comment or a variable. A trigger that is made of functions has `OpenTrigger`. */
import type { CardView, CatalogView, TreeItem } from "../bridge/index.ts";
import { t } from "../controls/index.ts";
import { CodeArea } from "../scripts/index.ts";
import CommentBox from "./CommentBox.svelte";
import type { TriggerEditor } from "./editor.svelte.ts";
import ItemHeader from "./ItemHeader.svelte";
import VariableValues from "./VariableValues.svelte";

type Props = { editor: TriggerEditor; catalog: CatalogView; item: TreeItem; card: CardView };

let { editor, catalog, item, card }: Props = $props();

const { readOnly, scripts, variable } = $derived(editor);
const { id, kind, trigger } = $derived(card);
</script>

<div class="flex h-full flex-col overflow-auto bg-panel px-4 pt-3 pb-4 text-soft">
  <ItemHeader {editor} {item} {trigger} />
  {#if kind === "variable"}
    {#if variable.now?.id === id}
      <fieldset class="m-0 w-full max-w-[480px] min-w-0 border-0 p-0" disabled={readOnly}>
        <VariableValues {editor} {catalog} variable={variable.now} />
      </fieldset>
    {/if}
  {:else if trigger}
    <!-- World Editor has a comment on each of these but a script that is no trigger. -->
    {#if kind !== "script" || trigger.description}
      <CommentBox
        value={trigger.description}
        disabled={readOnly}
        class={kind === "comment" ? "min-h-[8lh] shrink-0" : "mb-2 max-h-[6lh] min-h-[2lh] shrink-0"}
        onsend={(description) => editor.items.setOptions(id, { description })}
      />
    {/if}
    {#if kind !== "comment"}
      <CodeArea
        label={t("triggers.code")}
        code={scripts.code}
        of="triggers"
        script={scripts.forMonaco(id, editor.codeOf(trigger))}
        awaited={scripts.awaited(id)}
        takesFocus={false}
        class="min-h-[320px] flex-1 border border-line focus-within:border-accent"
      />
    {/if}
  {/if}
</div>

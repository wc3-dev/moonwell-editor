<script lang="ts">
/** What an event, a condition or an action stands in: it has its menu, and shows where one that is dragged over it goes. */
import type { Snippet } from "svelte";
import type { FunctionView, TriggerView } from "../bridge/index.ts";
import type { TriggerEditor } from "./editor.svelte.ts";
import { functionMenu } from "./menus.ts";

type Props = {
  trigger: TriggerView;
  function: FunctionView;
  editor: TriggerEditor;
  class: string;
  /** How far it is from those beside it. That is its own too, so nothing is let go between two of them. */
  apart?: string;
  children: Snippet;
};

let { trigger, function: function_, editor, class: look, apart = "", children }: Props = $props();

const { drag } = $derived(editor);
const { path, title, enabled } = $derived(function_);
</script>

<div class={apart} role="presentation" ondragover={(event) => drag.overFunction(event, trigger, function_)}>
  <div
    class={look}
    class:opacity-50={!enabled}
    class:shadow-[0_-2px_0_var(--accent-normal)]={drag.goesTo(trigger.id, `${path} before`)}
    class:shadow-[0_2px_0_var(--accent-normal)]={drag.goesTo(trigger.id, `${path} after`)}
    role="group"
    aria-label={title}
    data-function={function_.id}
    oncontextmenu={(event) => editor.openMenu(event, functionMenu(editor, trigger, function_))}
  >
    {@render children()}
  </div>
</div>

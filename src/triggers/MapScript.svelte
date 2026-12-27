<script lang="ts">
/** The script of the map's own, which goes in its script before the triggers, and the comment on it. */
import SquareArrowOutUpRight from "@lucide/svelte/icons/square-arrow-out-up-right";
import type { TriggerTree } from "../bridge/index.ts";
import { IconButton, t } from "../controls/index.ts";
import CommentBox from "./CommentBox.svelte";
import type { TriggerEditor } from "./editor.svelte.ts";
import ScriptBox from "./ScriptBox.svelte";

let { editor, tree }: { editor: TriggerEditor; tree: TriggerTree } = $props();

const { scripts } = $derived(editor);
const openHere = () => editor.item && editor.openScript(editor.item.id);
</script>

<section
  class="flex min-h-0 flex-col overflow-auto rounded-ui bg-panel p-4"
  aria-label={t("triggers.mapScript")}
>
  {#if tree.problem}
    <p class="m-0 mb-3 text-warning">{tree.problem}</p>
  {/if}
  <div class="mb-1 flex items-center">
    <h2 class="m-0 text-title font-semibold text-normal">{t("triggers.mapScript")}</h2>
    <IconButton
      name={t("triggers.openScript")}
      icon={SquareArrowOutUpRight}
      size={16}
      class="ml-auto rounded-ui p-1.5"
      onclick={openHere}
    />
  </div>
  <p class="m-0 mb-2 text-muted">{t("triggers.mapScriptHint")}</p>
  <span class="mb-1 text-muted">{t("triggers.comment")}</span>
  <CommentBox
    value={tree.headerComment}
    disabled={editor.readOnly}
    class="mb-2 max-h-[12lh] min-h-[4lh] shrink-0"
    onsend={(comment) => editor.items.setComment(comment)}
  />
  <span class="mb-1 text-muted">{t("triggers.code")}</span>
  <ScriptBox
    value={scripts.mapScript ?? tree.headerCode}
    language={tree.language}
    readOnly={editor.readOnly}
    class="min-h-[320px] flex-1 text-[12.5px]"
    onsend={(code) => editor.item && scripts.send(editor.item.id, code)}
  />
</section>

<script lang="ts">
/** The script of the map's own, which goes in its script before the triggers, and the comment on it. */
import type { TriggerTree } from "../bridge/index.ts";
import { IconButton, icons, t } from "../controls/index.ts";
import { CodeArea } from "../scripts/index.ts";
import CommentBox from "./CommentBox.svelte";
import type { TriggerEditor } from "./editor.svelte.ts";

let { editor, tree }: { editor: TriggerEditor; tree: TriggerTree } = $props();

const { item, scripts } = $derived(editor);
const openHere = () => item && editor.openScript(item.id);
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
      icon={icons.openElsewhere}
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
  <CodeArea
    label={t("triggers.code")}
    code={scripts.code}
    of="triggers"
    script={item && scripts.forMonaco(item.id, scripts.mapScript)}
    awaited={scripts.awaited(item?.id)}
    takesFocus={false}
    class="min-h-[320px] flex-1 border border-line focus-within:border-accent"
  />
</section>

<script lang="ts">
/**
 * The sections of the inspector (mdlsvensson, 2026-10-27): the object's model turning, its tooltip as the game shows it, the
 * objects its fields name, and those whose fields name it.
 */
import PencilLine from "@lucide/svelte/icons/pencil-line";
import type { ObjectView } from "../bridge/index.ts";
import { t } from "../controls/index.ts";
import { ModelPreview } from "../modelPreview/index.ts";
import { hasTooltip, Tooltip } from "../tooltips/index.ts";
import type { ObjectEditor } from "./editor.svelte.ts";
import { modelOf } from "./model.ts";
import Section from "./Section.svelte";
import Users from "./Users.svelte";
import { usesOf } from "./uses.ts";

type Props = {
  editor: ObjectEditor;
  object: ObjectView;
  /** The level whose tooltip shows. */
  level?: number;
};

let { editor, object, level = $bindable(1) }: Props = $props();

const model = $derived(modelOf(object));
const uses = $derived(usesOf(object, editor.lists));
const users = $derived(editor.usersOf(object));

let width = $state(0);
// They stay from object to object. The last two start closed (mdlsvensson, 2026-10-29).
const open = $state({ model: true, tooltip: true, uses: false, users: false });
</script>

<div bind:clientWidth={width}>
  <Section title={t("inspector.model")} bind:open={open.model}>
    {#if !model}
      <p class="m-0 text-faint">{t("inspector.noModel")}</p>
    {:else if width > 0}
      <ModelPreview {...model} size={Math.max(160, width)} choices />
    {/if}
  </Section>
  <Section title={t("inspector.tooltip")} bind:open={open.tooltip}>
    {#snippet action()}
      {#if hasTooltip(object.kind) && object.readOnly === null}
        <!-- Up to the heading's end, with its square corners (mdlsvensson, 2026-11-01). -->
        <button
          type="button"
          class="flex shrink-0 items-center gap-1 px-1.5 text-muted hover:bg-line hover:text-normal"
          title={t("inspector.editTooltip")}
          onclick={() => editor.actions.editTooltip(object.kind, object.id)}
        >
          <PencilLine size={13} />
          {t("inspector.edit")}
        </button>
      {/if}
    {/snippet}
    <Tooltip {object} bind:level />
  </Section>
  <Section title={t("inspector.uses")} count={uses.length} bind:open={open.uses}>
    <Users {editor} objects={uses} none={t("inspector.usesNone")} />
  </Section>
  <Section title={t("inspector.usedBy")} count={users.found?.length ?? null} bind:open={open.users}>
    {#if users.problem}
      <p class="m-0 text-warning">{users.problem}</p>
    {:else if users.found}
      <Users {editor} objects={users.found} none={t("inspector.usedByNone")} />
    {:else}
      <p class="m-0 text-faint">{t("inspector.looking")}</p>
    {/if}
  </Section>
</div>

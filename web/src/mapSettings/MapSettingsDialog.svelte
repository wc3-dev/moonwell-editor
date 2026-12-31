<script lang="ts">
/** The dialog of the map's settings: their sections in a menu at the left, and the one that shows. */
import { type Shell, SideDialog, t } from "../controls/index.ts";
import { Folding } from "../values/index.ts";
import type { MapSettingsEditor } from "./editor.svelte.ts";
import SettingsSection from "./SettingsSection.svelte";
import { menu } from "./sections.ts";

let { editor, shell }: { editor: MapSettingsEditor; shell: Pick<Shell, "keyOf"> } = $props();

// What was closed stays closed when the dialog opens again.
const folding = new Folding();
</script>

{#if editor.isOpen}
  <SideDialog
    title={t("mapSettings.title")}
    groups={menu}
    shown={editor.section}
    onshow={editor.show}
    oncancel={editor.close}
    fills
    commands
  >
    <SettingsSection {editor} {folding} {shell} />
  </SideDialog>
{/if}

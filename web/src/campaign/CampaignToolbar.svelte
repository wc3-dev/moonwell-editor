<script lang="ts">
/** The toolbar of the Campaign Editor: what brings maps in, and what makes a button. */
import { icons, nameWithKey, ToolbarButton, t } from "../controls/index.ts";
import type { CampaignEditor } from "./editor.svelte.ts";

let { editor }: { editor: CampaignEditor } = $props();

const actions = $derived([
  { id: "addMaps", name: t("campaign.addMaps"), icon: icons.mapPlus, run: editor.addMaps },
  { id: "addButton", name: t("campaign.addButton"), icon: icons.plus, run: editor.addButton },
]);
</script>

<div class="flex shrink-0 gap-0.5" role="group" aria-label={t("campaign.new")}>
  {#each actions as { id, name, icon, run } (id)}
    <ToolbarButton
      {name}
      {icon}
      named="@[260px]:inline"
      title={nameWithKey(editor, name, id)}
      disabled={!editor.editable}
      onclick={() => void run()}
    />
  {/each}
</div>

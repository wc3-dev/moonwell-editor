<script lang="ts">
/** The piece of the ground chosen on the map. */
import type { CornerArea } from "../../bridge/index.ts";
import { TextButton, t } from "../../controls/index.ts";
import { ValueSection } from "../../values/index.ts";
import type { TerrainEditor } from "../terrain.svelte.ts";

let { editor, area }: { editor: TerrainEditor; area: CornerArea } = $props();

const size = $derived({ across: area.right - area.left + 1, up: area.top - area.bottom + 1 });
</script>

<ValueSection title={t("terrain.groundChosen")} folding={editor.folding} padded>
  <p class="m-0 mb-1.5 text-normal">{t("terrain.areaSize", size)}</p>
  <TextButton onclick={editor.things.copy}>{t("menu.copy")}</TextButton>
</ValueSection>

<script lang="ts">
/** What of a copy a paste puts down, and turning or mirroring it while it follows the mouse. */
import RotateCcw from "@lucide/svelte/icons/rotate-ccw";
import RotateCw from "@lucide/svelte/icons/rotate-cw";
import TrianglesV from "@lucide/svelte/icons/triangles-centerline-dashed-horizontal";
import TrianglesH from "@lucide/svelte/icons/triangles-centerline-dashed-vertical";
import type { Component } from "svelte";
import type { Arrangement, PasteParts } from "../bridge.gen.ts";
import { type TextKey, t } from "../text.ts";
import { headingClass, iconClass } from "./dock.ts";
import { mapActions, terrainTools } from "./terrainTools.svelte.ts";

const parts: { part: keyof PasteParts; key: TextKey }[] = [
  { part: "tiles", key: "terrain.part.tiles" },
  { part: "heights", key: "terrain.part.heights" },
  { part: "cliffs", key: "terrain.part.cliffs" },
  { part: "water", key: "terrain.part.water" },
  { part: "things", key: "terrain.part.things" },
];
const turns: { how: Arrangement; key: TextKey; Icon: Component<{ size?: number }> }[] = [
  { how: "Left", key: "terrain.turnLeft", Icon: RotateCcw },
  { how: "Right", key: "terrain.turnRight", Icon: RotateCw },
  { how: "MirrorX", key: "terrain.mirrorX", Icon: TrianglesH },
  { how: "MirrorY", key: "terrain.mirrorY", Icon: TrianglesV },
];
</script>

<section>
  <h3 class={headingClass}>{t("terrain.pasteParts")}</h3>
  {#each parts as { part, key } (part)}
    <label class="flex cursor-pointer items-center gap-2 text-soft">
      <input type="checkbox" bind:checked={terrainTools.parts[part]} />{t(key)}
    </label>
  {/each}
  {#if terrainTools.pasting}
    <div class="mt-2 flex gap-0.5">
      {#each turns as { how, key, Icon } (how)}
        <button
          type="button"
          class={iconClass(false)}
          title={t(key)}
          aria-label={t(key)}
          onclick={() => mapActions.now?.arrange(how)}><Icon size={14} /></button
        >
      {/each}
    </div>
  {/if}
</section>

<script lang="ts">
/** What changes the whole ground: its cliff levels, its heights, its tiles' variations, and how the doodads stand on it. */
import { part } from "../../bridge/index.ts";
import { t, tCount } from "../../controls/index.ts";
import { thingsOn } from "../choosing.ts";
import CheckRow from "../parts/CheckRow.svelte";
import NumberRow from "../parts/NumberRow.svelte";
import Rows from "../parts/Rows.svelte";
import Section from "../parts/Section.svelte";
import TextButton from "../parts/TextButton.svelte";
import type { TerrainEditor } from "../terrain.svelte.ts";
import { Asking } from "./asking.svelte.ts";
import EditDialog from "./EditDialog.svelte";

let { editor, onclose }: { editor: TerrainEditor; onclose: () => void } = $props();

const messages = part("terrain");
/** As many levels as there are. */
const mostLevels = 14;

const { chosen, drawn } = $derived(editor);
// svelte-ignore state_referenced_locally
const asking = new Asking(drawn);

let by = $state(1);
let height = $state(0);
let noise = $state(0);
let inArea = $state(true);
const area = $derived(inArea ? chosen.area : null);
/** The things on the area; null for all of the map's. */
const numbers = $derived(
  area && drawn.scene ? thingsOn(drawn.things.values(), drawn.scene, area) : null,
);

const changed = (corners: number) => tCount("terrain.changedCorners", corners);
</script>

<EditDialog title={t("terrain.heights.title")} {asking} {onclose}>
  <div class="flex flex-col gap-3">
    <Section title={t("terrain.heights.cliffs")}>
      <Rows wide>
        <NumberRow
          label={t("terrain.heights.levels")}
          value={by}
          least={-mostLevels}
          most={mostLevels}
          whole
          onset={(levels) => (by = levels)}
        />
      </Rows>
      <div class="mt-1.5">
        <TextButton
          disabled={asking.busy || by === 0 || area !== null}
          onclick={() =>
            asking.send(
              () => messages.moveCliffs({ by }),
              (levels) => tCount("terrain.heights.moved", levels),
            )}
        >
          {t("terrain.heights.move")}
        </TextButton>
      </div>
    </Section>
    <Section title={t("terrain.heights.whole")}>
      <Rows wide>
        <NumberRow
          label={t("terrain.heights.height")}
          value={height}
          step={16}
          onset={(to) => (height = to)}
        />
        <NumberRow
          label={t("terrain.heights.noise")}
          value={noise}
          least={0}
          most={512}
          step={8}
          onset={(to) => (noise = to)}
        />
      </Rows>
      <div class="mt-1.5">
        <TextButton
          disabled={asking.busy}
          onclick={() => asking.send(() => messages.resetHeights({ height, noise, area }), changed)}
        >
          {t("terrain.heights.reset")}
        </TextButton>
      </div>
    </Section>
    <Section title={t("terrain.heights.wholeGround")}>
      <div class="flex flex-wrap gap-1">
        <TextButton
          disabled={asking.busy}
          onclick={() => asking.send(() => messages.resetVariations({ area }), changed)}
        >
          {t("terrain.heights.pickAnew")}
        </TextButton>
        <TextButton
          disabled={asking.busy}
          onclick={() =>
            asking.send(
              () => messages.settle({ numbers }),
              () => t("terrain.heights.settled"),
            )}
        >
          {t("terrain.heights.settle")}
        </TextButton>
      </div>
    </Section>
    {#if chosen.area}
      <CheckRow name={t("terrain.inArea")} on={inArea} onchange={(on) => (inArea = on)} />
    {/if}
  </div>
</EditDialog>

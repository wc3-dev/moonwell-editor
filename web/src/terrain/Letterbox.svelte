<script lang="ts">
/**
 * The bars that the game lays over its view in a cinematic. They are as high as the borders in the game's CinematicPanel.fdf
 * (3.0.1), where the screen is 0.6 high.
 */
const screen = 0.6;
const bars = [
  { edge: "top-0", height: 0.0275 },
  { edge: "bottom-0", height: 0.14 },
];
</script>

{#each bars as { edge, height } (edge)}
  <div
    class="pointer-events-none absolute inset-x-0 bg-black {edge}"
    style:height="{(height / screen) * 100}%"
    aria-hidden="true"
  ></div>
{/each}

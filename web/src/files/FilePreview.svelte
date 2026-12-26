<script lang="ts">
/** A file as it is: the picture, the turning model, the sound to play, or the start of the text. */
import { address, type ImportedFile, readings } from "../bridge/index.ts";
import { t } from "../controls/index.ts";
import { iconAddress } from "../lists/index.ts";
import { ModelPreview } from "../modelPreview/index.ts";
import { settings } from "../settings/index.ts";

let { file, size }: { file: ImportedFile; size: number } = $props();

/** How much of a text shows. */
const most = 20_000;
const texts = ["text", "aiScript", "preload"];

// Each a value of its own, so that nothing is loaded anew while another file is edited. By its whole path a file is found
// whatever graphics mode is chosen.
const path = $derived(file.path);
const kind = $derived(file.kind);
const source = $derived(
  `${address("assets", "file", { path, mode: settings.graphicsMode, tileset: null })}&read=${readings()}`,
);
const picture = $derived(kind === "picture" ? iconAddress(path) : "");

let pixels = $state("");
let failed = $state("");
let text = $state<string | null>(null);
let sound = $state("");
let problem = $state("");

$effect(() => {
  text = null;
  sound = "";
  problem = "";
  if (kind !== "sound" && !texts.includes(kind)) return;
  const stop = new AbortController();
  void read(source, kind === "sound", stop.signal);
  return () => stop.abort();
});

async function read(from: string, isSound: boolean, signal: AbortSignal): Promise<void> {
  try {
    const answer = await fetch(from, { signal });
    if (!answer.ok) throw new Error(answer.statusText);
    if (isSound) {
      // The core gives a file only whole. The player can go to another place in it once the page has all of it.
      const bytes = await answer.blob();
      if (signal.aborted) return;
      const url = URL.createObjectURL(bytes);
      signal.addEventListener("abort", () => URL.revokeObjectURL(url));
      sound = url;
      return;
    }
    const all = await answer.text();
    if (!signal.aborted) text = all.length > most ? `${all.slice(0, most)}…` : all;
  } catch {
    if (!signal.aborted) problem = t("imports.notRead");
  }
}
</script>

{#if file.size === null}
  <p class="m-0 text-warning">{t("imports.missing")}</p>
{:else if kind === "model"}
  <ModelPreview {path} {size} choices />
{:else if kind === "picture"}
  {#if failed === picture}
    <p class="m-0 text-warning">{t("imports.notRead")}</p>
  {:else}
    <div class="flex items-center justify-center overflow-hidden rounded-ui border border-line bg-field" style:min-height="96px">
      <img
        src={picture}
        alt={t("imports.preview")}
        class="block max-w-full object-contain"
        style:max-height="{size}px"
        draggable="false"
        onload={({ currentTarget }) => (pixels = `${(currentTarget as HTMLImageElement).naturalWidth} × ${(currentTarget as HTMLImageElement).naturalHeight}`)}
        onerror={() => (failed = picture)}
      />
    </div>
    <p class="m-0 mt-1 text-center font-mono text-mono text-faint">{pixels}</p>
  {/if}
{:else if problem}
  <p class="m-0 text-warning">{problem}</p>
{:else if kind === "sound"}
  <!-- It has no words that could be written under it. -->
  <!-- svelte-ignore a11y_media_has_caption -->
  <audio class="block h-8 w-full" controls src={sound || undefined}></audio>
{:else if texts.includes(kind)}
  {#if text !== null}
    <pre class="m-0 max-h-80 overflow-auto rounded-ui bg-field p-1.5 font-mono text-mono text-soft">{text}</pre>
  {/if}
{:else}
  <p class="m-0 text-faint">{t("imports.noPreview")}</p>
{/if}

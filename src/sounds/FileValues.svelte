<script lang="ts">
/** What a sound's file is, and playing it. */
import Play from "@lucide/svelte/icons/play";
import Square from "@lucide/svelte/icons/square";
import { IconButton, nameWithKey, t } from "../controls/index.ts";
import { ValueSection } from "../values/index.ts";
import type { SoundEditor } from "./editor.svelte.ts";

let { editor, path }: { editor: SoundEditor; path: string } = $props();

const file = $derived(editor.files.of(path));
const ofGame = $derived(editor.files.ofGame(path));
const { plays, player } = $derived(editor.playing);

/** Such as `0:04.830`. */
function lengthOf(milliseconds: number): string {
  const seconds = (milliseconds % 60_000) / 1000;
  return `${Math.floor(milliseconds / 60_000)}:${seconds.toFixed(3).padStart(6, "0")}`;
}
</script>

<ValueSection title={t("sounds.file")} folding={editor.folding} padded>
  <p class="m-0 font-mono text-mono break-all text-soft select-text">{path}</p>
  <div class="mt-1 flex items-center gap-2">
    <IconButton
      name={plays ? t("sounds.stop") : t("sounds.play")}
      title={nameWithKey(editor, plays ? t("sounds.stop") : t("sounds.play"), "playSound")}
      icon={plays ? Square : Play}
      pressed={plays}
      class="rounded-ui p-1"
      onclick={() => void editor.playing.play()}
    />
    <span class="h-1 min-w-0 flex-1 overflow-hidden rounded-ui bg-field" aria-hidden="true">
      <span class="block h-full bg-accent" style:width="{plays ? player.done * 100 : 0}%"></span>
    </span>
    {#if file && file.format !== "unknown"}
      <span class="font-mono text-mono text-muted">{lengthOf(file.milliseconds)}</span>
      <span class="font-mono text-mono text-faint uppercase">{file.format}</span>
    {/if}
  </div>
  {#if file?.format === "unknown"}
    <p class="m-0 mt-1 text-warning">{t("sounds.noFile")}</p>
  {:else if file?.imported}
    <p class="m-0 mt-1 text-muted">{ofGame ? t("imports.ofGame") : t("sounds.isImported")}</p>
  {:else if ofGame?.label}
    <p class="m-0 mt-1 text-muted">{t("sounds.label", { label: ofGame.label })}</p>
  {/if}
</ValueSection>

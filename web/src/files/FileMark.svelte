<script lang="ts">
/** What stands before a file's name: a picture shows itself, and others an icon of their type. */
import Bot from "@lucide/svelte/icons/bot";
import Box from "@lucide/svelte/icons/box";
import File from "@lucide/svelte/icons/file";
import FileText from "@lucide/svelte/icons/file-text";
import Image from "@lucide/svelte/icons/image";
import Music from "@lucide/svelte/icons/music";
import type { ImportedFile, ImportKind } from "../bridge/index.ts";
import type { Icon as AnyIcon } from "../controls/index.ts";
import { iconAddress } from "../lists/index.ts";

let { file }: { file: ImportedFile } = $props();

const icons: Record<ImportKind, AnyIcon> = {
  model: Box,
  picture: Image,
  sound: Music,
  aiScript: Bot,
  aiData: Bot,
  text: FileText,
  preload: FileText,
  other: File,
};

const Icon = $derived(icons[file.kind]);
// By its whole path, which is this one's alone whatever graphics mode is chosen.
const source = $derived(
  file.kind === "picture" && file.size !== null ? iconAddress(file.path) : "",
);
let failed = $state("");
</script>

<span class="flex size-4 shrink-0 items-center justify-center text-faint">
  {#if source && failed !== source}
    <img
      src={source}
      alt=""
      class="block max-h-4 max-w-4 rounded-[2px]"
      loading="lazy"
      draggable="false"
      onerror={() => (failed = source)}
    />
  {:else}
    <Icon size={14} />
  {/if}
</span>

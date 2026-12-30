<script lang="ts">
/** What stands before a file's name: a picture shows itself, and others an icon of their type. */
import type { ImportedFile, ImportKind } from "../bridge/index.ts";
import { type Icon as AnyIcon, editorIcons, icons } from "../controls/index.ts";
import { pictureAddress } from "./pictures.ts";

let { file }: { file: ImportedFile } = $props();

const marks: Record<ImportKind, AnyIcon> = {
  model: editorIcons.objectManager,
  picture: icons.image,
  sound: icons.sound,
  aiScript: editorIcons.ai,
  aiData: editorIcons.ai,
  text: icons.fileText,
  preload: icons.fileText,
  other: icons.file,
};

const Icon = $derived(marks[file.kind]);
const source = $derived(
  file.kind === "picture" && file.size !== null ? pictureAddress(file.path) : "",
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

<script lang="ts" module>
const files = import.meta.glob<string>("./icons/*.svg", {
  query: "?raw",
  import: "default",
  eager: true,
});

/** The name of a file without its folder and ending. The game does not tell upper and lower case apart. */
const nameOf = (path: string): string => /([^\\/]*)\.\w+$/.exec(path)?.[1]?.toLowerCase() ?? "";

/** The drawings by their files' names, which are those of World Editor's pictures. */
const drawings = new Map(Object.entries(files).map(([path, svg]) => [nameOf(path), svg]));
</script>

<script lang="ts">
/**
 * The icon of a category of functions: World Editor's picture drawn anew, in the theme's colours. One that the game has and
 * `icons/` does not shows as it is in the game.
 */
import { Picture } from "../lists/index.ts";

type Props = {
  /** The path of World Editor's picture in the game; "" for none. */
  path: string;
  /** Whether it has the colour of the text beside it, for a place that is coloured itself. */
  plain?: boolean;
  class?: string;
};

let { path, plain = false, class: size = "size-4" }: Props = $props();

const drawing = $derived(drawings.get(nameOf(path)));
</script>

{#if drawing}
  <span class="block shrink-0 {size} {plain ? '[&_*]:text-inherit' : ''}">{@html drawing}</span>
{:else}
  <Picture {path} class={size} />
{/if}

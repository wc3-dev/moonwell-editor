<script lang="ts">
/** A drawing of ours, by the text of its SVG file, in the theme's colours. */
type Props = {
  svg: string;
  /** Whether it has the colour of the text beside it, for a place that is coloured itself. */
  plain?: boolean;
  /** Its width and height in pixels, where the class does not say them. */
  size?: number;
  class?: string;
};

let { svg, plain = false, size, class: look = "size-4" }: Props = $props();

const length = $derived(size && `${size}px`);
</script>

<span
  class="block shrink-0 {look} {plain ? '[&_*]:text-inherit' : ''}"
  style:width={length}
  style:height={length}
>
  {@html svg}
</span>

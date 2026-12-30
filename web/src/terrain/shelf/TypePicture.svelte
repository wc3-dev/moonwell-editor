<script lang="ts">
/** The picture of a type of doodad or destructable: its model, or its name until that is drawn and where it cannot be. */
import type { Attachment } from "svelte/attachments";
import type { ThingKind } from "../../bridge/index.ts";
import type { TypePictures } from "../typePictures.svelte.ts";

type Props = { pictures: TypePictures; kind: ThingKind; typeId: string; name: string };

let { pictures, kind, typeId, name }: Props = $props();

const source = $derived(pictures.get(kind, typeId));

/**
 * Has it drawn on the colour of its place while that is in view: the list has more rows than show. The browser says whether it is as it
 * begins to watch and once that changes, so when another picture is right the place is watched anew.
 */
const wanted: Attachment<HTMLElement> = (place) => {
  void pictures.rightFor;
  let forget = () => {};
  const watch = new IntersectionObserver((told) => {
    forget();
    // It can tell of a row that went and came back at once.
    const inView = told.at(-1)?.isIntersecting;
    forget = inView ? pictures.want(kind, typeId, place) : () => {};
  });
  watch.observe(place);
  return () => {
    watch.disconnect();
    forget();
  };
};

/** On a screen of another scale the place has another size in the screen's pixels alone. */
const sized: Attachment = (place) => {
  const watch = new ResizeObserver(pictures.rescale);
  watch.observe(place, { box: "device-pixel-content-box" });
  return () => watch.disconnect();
};
</script>

<span class="grid size-14 place-items-center overflow-hidden rounded-[2px] bg-field" {@attach wanted} {@attach sized}>
  {#if source}
    <img src={source} alt="" class="block size-full" draggable="false" />
  {:else}
    <span class="px-0.5 text-center text-[9px] leading-tight break-words text-faint">{name}</span>
  {/if}
</span>

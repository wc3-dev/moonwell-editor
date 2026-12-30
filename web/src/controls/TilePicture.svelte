<script lang="ts">
/**
 * A ground tile as a picture. Its texture has four rows of pieces, the whole tile first and pieces with cut edges beside and under
 * it. The outermost of the piece's 64 texels is left out on every side, as the game does in Classic, so none of those shows at
 * the edge (mdlsvensson, 2026-12-25).
 */
type Props = {
  /** The texture's address; "" for none. */
  address: string;
  /** Its size, and what lies around it. */
  class: string;
};

let { address, class: look }: Props = $props();

const rim = `${-100 / 62}%`;
</script>

<span class="relative block overflow-hidden rounded-ui bg-field bg-clip-padding {look}">
  {#if address}
    <span class="absolute" style:inset={rim} style:background="url('{address}') 0 0 / auto 400% no-repeat"></span>
  {/if}
</span>

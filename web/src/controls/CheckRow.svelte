<script lang="ts">
/** Something to switch on, with its name after it. */
type Props = {
  name: string;
  /** Null when some of what it is for have it on, and others not. */
  on: boolean | null;
  onchange: (on: boolean) => void;
};

let { name, on, onchange }: Props = $props();
</script>

<label class="flex w-fit cursor-pointer items-center gap-2 text-soft hover:text-normal">
  <input
    type="checkbox"
    checked={on === true}
    indeterminate={on === null}
    onchange={(event) => onchange(event.currentTarget.checked)}
  />
  {name}
</label>

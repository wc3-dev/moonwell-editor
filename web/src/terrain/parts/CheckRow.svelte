<script lang="ts">
/** Something to switch on, with its name after it. */
type Props = {
  name: string;
  on: boolean;
  onchange: (on: boolean) => void;
};

let { name, on, onchange }: Props = $props();
</script>

<label class="flex w-fit cursor-pointer items-center gap-2 text-soft hover:text-normal">
  <input type="checkbox" checked={on} onchange={(event) => onchange(event.currentTarget.checked)} />
  {name}
</label>

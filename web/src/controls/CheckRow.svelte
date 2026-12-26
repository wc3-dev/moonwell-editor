<script lang="ts">
/** Something to switch on, with its name after it. */
type Props = {
  name: string;
  /** Null when some of what it is for have it on, and others not. */
  on: boolean | null;
  onchange: (on: boolean) => void;
};

let { name, on, onchange }: Props = $props();

/** The browser has switched the box already, but it is on when `on` says so: the core may take a moment, or refuse. */
function change(event: Event & { currentTarget: HTMLInputElement }): void {
  const box = event.currentTarget;
  onchange(box.checked);
  box.checked = on === true;
  box.indeterminate = on === null;
}
</script>

<label class="flex w-fit cursor-pointer items-center gap-2 text-soft hover:text-normal">
  <input
    type="checkbox"
    checked={on === true}
    indeterminate={on === null}
    onchange={change}
  />
  {name}
</label>

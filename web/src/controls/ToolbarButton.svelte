<script lang="ts">
/** A button of a toolbar with its name beside its icon, for as long as the toolbar is wide enough. */
import type { HTMLButtonAttributes } from "svelte/elements";
import type { Icon as AnyIcon } from "./subject.ts";

type Props = {
  name: string;
  icon: AnyIcon;
  /** The class that shows the name once the toolbar is wide enough for the names of all its buttons, such as `@[480px]:inline`. */
  named: string;
} & Pick<HTMLButtonAttributes, "title" | "disabled" | "onclick" | "onmousedown">;

let { name, icon: Icon, named, title = name, ...rest }: Props = $props();
</script>

<button
  type="button"
  class="flex h-[22px] shrink-0 items-center gap-1 rounded-ui px-1.5 text-soft hover:bg-hover hover:text-normal disabled:opacity-45 disabled:hover:bg-transparent disabled:hover:text-soft"
  {title}
  aria-label={name}
  {...rest}
>
  <Icon size={14} />
  <span class="hidden {named}">{name}</span>
</button>

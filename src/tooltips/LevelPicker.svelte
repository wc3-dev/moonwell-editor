<script lang="ts">
/** Which level of an object shows, with a button to the one before and to the next. */
import { IconButton, icons, t } from "../controls/index.ts";

let { level = $bindable(), levels }: { level: number; levels: number } = $props();
</script>

<div class="flex items-center gap-1 text-muted">
  <IconButton
    name={t("tooltip.previousLevel")}
    icon={icons.chevronLeft}
    disabled={level <= 1}
    onclick={() => level--}
  />
  <span class="min-w-16 text-center">{t("tooltip.level", { level, levels })}</span>
  <IconButton
    name={t("tooltip.nextLevel")}
    icon={icons.chevronRight}
    disabled={level >= levels}
    onclick={() => level++}
  />
</div>

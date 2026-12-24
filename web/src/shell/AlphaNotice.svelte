<script lang="ts">
/** The notice the editor opens with (mdlsvensson, 2026-10-27). Only the settings stop it (mdlsvensson, 2026-10-28). */
import TriangleAlert from "@lucide/svelte/icons/triangle-alert";
import { Dialog, t } from "../controls/index.ts";

let { onclose }: { onclose: () => void } = $props();
</script>

<Dialog title={t("alpha.title")} icon={TriangleAlert} oncancel={onclose}>
  <div class="flex flex-col gap-2">
    <p class="m-0">{t("alpha.backup")}</p>
    <p class="m-0">{t("alpha.closeFirst")}</p>
  </div>
</Dialog>

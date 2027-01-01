import { editorIcons, type Shell, type Subject, t, view } from "../controls/index.ts";
import CampaignContents from "./CampaignContents.svelte";
import CampaignDialogs from "./CampaignDialogs.svelte";
import CampaignInspector from "./CampaignInspector.svelte";
import CampaignStage from "./CampaignStage.svelte";
import CampaignToolbar from "./CampaignToolbar.svelte";
import { commandsOf } from "./commands.ts";
import type { CampaignData } from "./data.svelte.ts";
import { CampaignEditor } from "./editor.svelte.ts";

export { CampaignData } from "./data.svelte.ts";

/** A campaign as a subject: its maps and the buttons of its screen, as World Editor's Campaign Editor has them. Its settings have the tab that a map's have. */
export function campaign(shell: Shell, data: CampaignData): Subject {
  const editor = new CampaignEditor(shell, data);
  return {
    of: "campaign",
    page: {
      id: "showCampaign",
      keys: ["Ctrl+8"],
      name: t("campaign.page"),
      short: t("campaign.pageShort"),
      inCampaign: t("campaign.maps"),
      icon: editorIcons.campaign,
      toolbar: view(CampaignToolbar, { editor }),
      contents: view(CampaignContents, { editor }),
      stage: view(CampaignStage, { editor }),
      inspector: view(CampaignInspector, { editor }),
    },
    dialogs: view(CampaignDialogs, { editor }),
    commands: commandsOf(editor),
    changed: ({ parts }) => (parts.campaign?.changes ? t("campaign.changed") : ""),
  };
}

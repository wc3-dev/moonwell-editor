import { t } from "../controls/index.ts";

/** What World Editor calls the channels, by their numbers from 0 on. */
export const channels: { of: number; name: string }[] = [
  t("sounds.channel.general"),
  t("sounds.channel.selection"),
  t("sounds.channel.acknowledgement"),
  t("sounds.channel.movement"),
  t("sounds.channel.ready"),
  t("sounds.channel.combat"),
  t("sounds.channel.error"),
  t("sounds.channel.music"),
  t("sounds.channel.interface"),
  t("sounds.channel.loopingMovement"),
  t("sounds.channel.loopingAmbient"),
  t("sounds.channel.animations"),
  t("sounds.channel.construction"),
  t("sounds.channel.birth"),
  t("sounds.channel.fire"),
  t("sounds.channel.midi"),
  t("sounds.channel.cinematic"),
  t("sounds.channel.cinematicAmbient"),
  t("sounds.channel.cinematicMusic"),
  t("sounds.channel.dialogue"),
  t("sounds.channel.effectsOne"),
  t("sounds.channel.effectsTwo"),
  t("sounds.channel.effectsThree"),
].map((name, of) => ({ of, name }));

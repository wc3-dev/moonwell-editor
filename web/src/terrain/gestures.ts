import { type Gesture, t } from "../controls/index.ts";
import { settings } from "../settings/index.ts";

/** What a touchpad has no way for: it tells two fingers that spread as Ctrl with the wheel. */
const withCtrlAndWheel = (): Gesture[] => [
  { does: t("terrain.gesture.brushStrength"), how: t("terrain.gesture.brushStrength.how") },
  { does: t("terrain.gesture.turnNext"), how: t("terrain.gesture.turnNext.how") },
  { does: t("terrain.gesture.turnPasted"), how: t("terrain.gesture.turnPasted.how") },
];

/** What the mouse and the number pad do on the map, for the list of all hotkeys. `mapView/steering.ts` and `hands/` do it. */
export function gestures(): Gesture[] {
  const touchpad = settings.cameraControls === "touchpad";
  return [
    { does: t("terrain.gesture.look"), how: t("terrain.gesture.look.how") },
    { does: t("terrain.gesture.fly"), how: t("terrain.gesture.fly.how") },
    { does: t("terrain.gesture.rise"), how: t("terrain.gesture.rise.how") },
    { does: t("terrain.gesture.fast"), how: t("terrain.gesture.fast.how") },
    { does: t("terrain.gesture.speed"), how: t("terrain.gesture.speed.how") },
    {
      does: t("terrain.gesture.pan"),
      how: touchpad ? t("terrain.gesture.pan.touchpad") : t("terrain.gesture.pan.how"),
    },
    {
      does: t("terrain.gesture.zoom"),
      how: touchpad ? t("terrain.gesture.zoom.touchpad") : t("terrain.gesture.zoom.how"),
    },
    { does: t("terrain.gesture.orbit"), how: t("terrain.gesture.orbit.how") },
    { does: t("terrain.gesture.sides"), how: t("terrain.gesture.sides.how") },
    { does: t("terrain.gesture.turn"), how: t("terrain.gesture.turn.how") },
    { does: t("terrain.gesture.menu"), how: t("terrain.gesture.menu.how") },
    { does: t("terrain.gesture.choose"), how: t("terrain.gesture.choose.how") },
    { does: t("terrain.gesture.mark"), how: t("terrain.gesture.mark.how") },
    { does: t("terrain.gesture.add"), how: t("terrain.gesture.add.how") },
    { does: t("terrain.gesture.values"), how: t("terrain.gesture.values.how") },
    { does: t("terrain.gesture.move"), how: t("terrain.gesture.move.how") },
    { does: t("terrain.gesture.steps"), how: t("terrain.gesture.steps.how") },
    { does: t("terrain.gesture.copy"), how: t("terrain.gesture.copy.how") },
    { does: t("terrain.gesture.opposite"), how: t("terrain.gesture.opposite.how") },
    { does: t("terrain.gesture.smooth"), how: t("terrain.gesture.smooth.how") },
    { does: t("terrain.gesture.brushSize"), how: t("terrain.gesture.brushSize.how") },
    { does: t("terrain.gesture.take"), how: t("terrain.gesture.take.how") },
    ...(touchpad ? [] : withCtrlAndWheel()),
    { does: t("terrain.gesture.pasteMore"), how: t("terrain.gesture.pasteMore.how") },
  ];
}

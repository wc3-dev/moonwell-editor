/** A camera of the map's as the view's, and back: the game turns it from east, and tilts it down from 360 degrees. */
import type { CameraMark, SetCameraArgs } from "../bridge/index.ts";
import type { MapView, View } from "../mapView/index.ts";

const degrees = (radians: number) => (radians * 180) / Math.PI;
const radians = (degrees: number) => (degrees * Math.PI) / 180;

/** Short of straight up and straight down, where the view has no way up. */
const steepest = Math.PI / 2 - 0.001;

/** How far away a new camera of the core's stops drawing. */
const usualFarZ = 5000;

/**
 * What a camera has to look at and from where to see what the view does. Where that is too far away for it, it draws further too: as
 * far again behind what it looks at.
 * @param farZ How far away it stops drawing by now.
 */
export function aimOf(view: Pick<MapView, "camera" | "over">, farZ = usualFarZ): SetCameraArgs {
  const { x, y, distance, yaw, pitch } = view.camera;
  const [rotation, angleOfAttack] = [90 - degrees(yaw), 360 - degrees(pitch)];
  const aim = { x, y, z: view.over, distance, rotation, angleOfAttack };
  const least = Math.ceil((distance * 2) / 100) * 100;
  return farZ < least ? { ...aim, farZ: least } : aim;
}

/** The view through a camera, but for how high over the ground it looks (`MapView.look`). */
export function viewThrough(camera: CameraMark): View {
  const { x, y, distance, rotation, angleOfAttack } = camera;
  // The core has 5 for 365, which looks 5 degrees up.
  const turned = 360 - angleOfAttack;
  const down = radians(turned - 360 * Math.round(turned / 360));
  const pitch = Math.min(Math.max(down, -steepest), steepest);
  return { x, y, z: 0, distance, yaw: radians(90 - rotation), pitch };
}

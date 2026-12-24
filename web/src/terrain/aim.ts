/** A camera of the map's as the view's, and back: the game turns it from east, and tilts it down from 360 degrees. */
import type { CameraMark, SetCameraArgs } from "../bridge/index.ts";
import type { View } from "../mapView/index.ts";

const degrees = (radians: number) => (radians * 180) / Math.PI;
const radians = (degrees: number) => (degrees * Math.PI) / 180;

/** Short of straight up and straight down, where the view has no way up. */
const steepest = Math.PI / 2 - 0.001;

/** What a camera has to look at and from where to see what the view does. */
export function aimOf({ x, y, distance, yaw, pitch }: View): SetCameraArgs {
  const [rotation, angleOfAttack] = [90 - degrees(yaw), 360 - degrees(pitch)];
  return { x, y, distance, rotation, angleOfAttack };
}

/** The view through a camera. */
export function viewThrough(camera: CameraMark): View {
  const { x, y, distance, rotation, angleOfAttack } = camera;
  const pitch = Math.min(Math.max(radians(360 - angleOfAttack), -steepest), steepest);
  return { x, y, z: 0, distance, yaw: radians(90 - rotation), pitch };
}

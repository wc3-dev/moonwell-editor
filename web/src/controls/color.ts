/** A colour as the picker has it: its hue from 0 to 360, and its saturation and brightness from 0 to 1. */
export type Hsv = { hue: number; saturation: number; value: number };

/** A colour typed with or without its `#`, as `#rrggbb` in lower case; null for anything else. */
export function readColor(text: string): string | null {
  const [, digits] = /^#?([0-9a-f]{6})$/i.exec(text.trim()) ?? [];
  return digits ? `#${digits.toLowerCase()}` : null;
}

/** The `#rrggbb` of a colour. */
export function hexOf({ hue, saturation, value }: Hsv): string {
  const part = (from: number): string => {
    const at = (from + hue / 60) % 6;
    const light = value - value * saturation * Math.max(0, Math.min(at, 4 - at, 1));
    return Math.round(light * 255)
      .toString(16)
      .padStart(2, "0");
  };
  return `#${part(5)}${part(3)}${part(1)}`;
}

/** The colour of a `#rrggbb`. A grey has no hue of its own, and gets the one given. */
export function hsvOf(hex: string, hue = 0): Hsv {
  const [red = 0, green = 0, blue = 0] = [1, 3, 5].map(
    (at) => Number.parseInt(hex.slice(at, at + 2), 16) / 255,
  );
  const most = Math.max(red, green, blue);
  const spread = most - Math.min(red, green, blue);
  const turned = () => {
    if (spread === 0) return hue;
    if (most === red) return 60 * (((green - blue) / spread + 6) % 6);
    if (most === green) return 60 * ((blue - red) / spread + 2);
    return 60 * ((red - green) / spread + 4);
  };
  return { hue: turned(), saturation: most === 0 ? 0 : spread / most, value: most };
}

/** A colour 0xRRGGBB as `#rrggbb`, and back. */
export const hexText = (color: number): string => `#${color.toString(16).padStart(6, "0")}`;
export const numberOf = (hex: string): number => Number.parseInt(hex.slice(1), 16);

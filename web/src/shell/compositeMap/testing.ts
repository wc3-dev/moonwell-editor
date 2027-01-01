import { newMapRules, type PieceMap } from "../../bridge/index.ts";

/** A map that can be a piece, with a new map's margins. */
export function aMap(
  name: string,
  width: number,
  height: number,
  more: Partial<PieceMap> = {},
): PieceMap {
  const { marginLeft, marginRight, marginBottom, marginTop } = newMapRules;
  return {
    path: `C:\\Maps\\${name}`,
    name,
    title: "",
    tileset: "L",
    tilesetName: "Lordaeron Summer",
    width,
    height,
    playable: {
      left: marginLeft,
      bottom: marginBottom,
      right: width - marginRight,
      top: height - marginTop,
    },
    doodads: 0,
    picture: "",
    imports: 0,
    importsSize: 0,
    ...more,
  };
}

import type { GraphicsMode } from "../bridge/index.ts";

/**
 * The graphics mode the page shows the map, icons and values in: Definitive Edition at first, as World Editor. The choice
 * lasts while the page does, until there are settings to keep it in.
 */
export const graphics = new (class Graphics {
  mode = $state<GraphicsMode>("de");
})();

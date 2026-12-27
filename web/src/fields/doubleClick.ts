/**
 * What has a double click anywhere on a field that is true or false turn it (mdlsvensson, 2026-10-29). One that began on its
 * word or on its ↺ has done with its first click what that does. ↺ is gone by the second, which is on the row then.
 */
export function doubleClick(turn: () => void) {
  let onButton = false;
  return {
    onmousedown: ({ detail, target }: MouseEvent): void => {
      if (detail > 1) return;
      onButton =
        target instanceof Element && target.closest("[aria-pressed], [data-reset]") !== null;
    },
    ondblclick: (): void => {
      if (onButton) return;
      getSelection()?.removeAllRanges();
      turn();
    },
  };
}

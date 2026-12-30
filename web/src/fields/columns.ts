/** Which columns of a wide table are drawn: an object can have two thousand levels, and a page with a box for each stops. */

/** Up to this many columns are all drawn, and the browser makes each as wide as what is in it. */
export const mostDrawn = 30;

/** How many are drawn on each side of those in sight. */
const beyond = 4;

/** The columns that are drawn, and how much room those after the last of them take. */
export type Drawn = {
  columns: {
    /** Its place, from 0. */
    at: number;
    /** How much room those take that are left out right before it. */
    skipped: number;
  }[];
  after: number;
};

/**
 * What to draw of a table's columns. The first and the last are always drawn: a Tab goes to them from what is before and after
 * a row.
 *
 * @param widths How wide each is.
 * @param from Where the part of them in sight starts, from the left edge of the first.
 * @param to Where it ends.
 * @param kept One that is drawn wherever it is, with its neighbours, as what is typed in it is not sent yet; null for none.
 */
export function columnsOf(
  widths: readonly number[],
  from: number,
  to: number,
  kept: number | null,
): Drawn {
  let left = 0;
  const inSight = widths.flatMap((width, at) => {
    const shows = left < to && left + width > from;
    left += width;
    return shows ? [at] : [];
  });
  const [first, last] = [(inSight[0] ?? 0) - beyond, (inSight.at(-1) ?? 0) + beyond];
  const isDrawn = (at: number) =>
    (at >= first && at <= last) ||
    (kept !== null && Math.abs(at - kept) <= 1) ||
    at === 0 ||
    at === widths.length - 1;
  const columns: Drawn["columns"] = [];
  let skipped = 0;
  for (const [at, width] of widths.entries()) {
    if (isDrawn(at)) {
      columns.push({ at, skipped });
      skipped = 0;
    } else skipped += width;
  }
  return { columns, after: skipped };
}

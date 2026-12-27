/** The end of the last edit that others have to wait for; null when none is under way. */
let last: Promise<void> | null = null;

/**
 * Makes an edit that goes by what the ones before it left: it begins once they are done, and at once when none is under way. So a
 * thing is moved on from where the move before puts it, and an undo takes back what was done last.
 *
 * An edit must not wait for another one that it starts this way: that would wait for it.
 * @param edit Makes the edit, and is told whether it had to wait. It has ended when what comes next can go by it.
 */
export function inTurn<Done>(edit: (waited: boolean) => Promise<Done>): Promise<Done> {
  const done = last ? last.then(() => edit(true)) : edit(false);
  const end: Promise<void> = done
    .then(
      () => {},
      () => {},
    )
    .then(() => {
      if (last === end) last = null;
    });
  last = end;
  return done;
}

/** Ends once the edits are made that are under way or wait for others now, so that a save has them too; null when there are none. */
export const allMade = (): Promise<void> | null => last;

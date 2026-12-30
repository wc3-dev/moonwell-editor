/**
 * An answer of the core's in place of an older one to the same message: every part of it that is as it was is the old one's
 * own. So after an edit of one field, only what shows that field is drawn anew. The new answer may not be used after this.
 */
export function keepSame<Answer>(old: Answer, now: Answer): Answer {
  return kept(old, now) as Answer;
}

type Parts = Record<string, unknown>;

function kept(old: unknown, now: unknown): unknown {
  if (Array.isArray(old) && Array.isArray(now)) return keptList(old, now);
  if (!hasParts(old) || !hasParts(now)) return now;
  const keys = Object.keys(now);
  let same = keys.length === Object.keys(old).length;
  for (const key of keys) {
    now[key] = kept(old[key], now[key]);
    same &&= now[key] === old[key];
  }
  return same ? old : now;
}

/** Something put in a list, or taken out of it, moves what is after it. */
function keptList(old: unknown[], now: unknown[]): unknown[] {
  const moved = old.length - now.length;
  let same = moved === 0;
  for (const [at, part] of now.entries()) {
    const here = kept(old[at], part);
    now[at] = here === old[at] || moved === 0 ? here : kept(old[at + moved], here);
    same &&= now[at] === old[at];
  }
  return same ? old : now;
}

const hasParts = (part: unknown): part is Parts =>
  typeof part === "object" && part !== null && !Array.isArray(part);

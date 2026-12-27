let open = $state(false);

/**
 * Whether the user is asked with a dialog of the system's, which is there or on its way. The window is only taken from the user
 * once it is there, and the core does nothing else that touches the map before it has the answer.
 */
export const systemDialogOpen = (): boolean => open;

/**
 * Has the core ask the user with such a dialog. While one is open or on its way no other comes: the core would open that one
 * behind it. It gives null then, as when the user picks nothing.
 */
export async function inSystemDialog<Answer>(ask: () => Promise<Answer>): Promise<Answer | null> {
  if (open) return null;
  open = true;
  try {
    return await ask();
  } finally {
    open = false;
  }
}

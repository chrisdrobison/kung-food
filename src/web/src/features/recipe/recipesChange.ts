const listeners = new Set<() => void>()

/** Calls `listener` whenever a recipe, a tag or a cookbook is changed on this device, so what counts them reads again. Returns how to stop. */
export function onRecipesChanged(listener: () => void) {
  listeners.add(listener)
  return () => listeners.delete(listener)
}

export const announceRecipesChanged = () => {
  for (const listener of [...listeners]) listener()
}

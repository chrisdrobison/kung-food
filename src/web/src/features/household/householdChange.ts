const listeners = new Set<() => void>()

/** Calls `listener` whenever the household the app works in changes, so a feature can drop what it holds in memory. Returns how to stop. */
export function onHouseholdChanged(listener: () => void) {
  listeners.add(listener)
  return () => listeners.delete(listener)
}

export const announceHouseholdChanged = () => {
  for (const listener of [...listeners]) listener()
}

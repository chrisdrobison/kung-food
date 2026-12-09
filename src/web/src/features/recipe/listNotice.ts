let pending: string | null = null

/** A short message for the recipe list to show once, after something that took a recipe away. */
export const leaveListNotice = (message: string) => {
  pending = message
}

export function takeListNotice() {
  const message = pending
  pending = null
  return message
}

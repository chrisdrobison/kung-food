let pending: string | null = null

/** A short message for the cookbooks page to show once, after a cookbook was deleted. */
export const leaveCookbookNotice = (message: string) => {
  pending = message
}

export function takeCookbookNotice() {
  const message = pending
  pending = null
  return message
}

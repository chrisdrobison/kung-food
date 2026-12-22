/** The most characters an eater's name can have; the server refuses more. */
export const maxEaterNameLength = 100

export const needsConnection = 'Changing who eats here needs a connection.'

/** What is wrong with a name as typed, in the server's words, or null when it can be sent. */
export function getNameRefusal(name: string): string | null {
  const clean = name.trim()
  if (clean.length === 0) return 'An eater needs a name.'
  if (clean.length > maxEaterNameLength) return `An eater's name is at most ${maxEaterNameLength} characters.`
  return null
}

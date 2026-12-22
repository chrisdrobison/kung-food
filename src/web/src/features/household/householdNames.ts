/** The most characters a household's name can have; the server refuses more. */
export const maxHouseholdNameLength = 100

export const needsConnectionToChange = 'Changing the household needs a connection.'

/** What is wrong with a name as typed, in the server's words, or null when it can be sent. */
export function getHouseholdNameRefusal(name: string): string | null {
  const clean = name.trim()
  if (clean.length === 0) return 'A household needs a name.'
  if (clean.length > maxHouseholdNameLength) return `A household's name is at most ${maxHouseholdNameLength} characters.`
  return null
}

export const notUsable = 'That link cannot be used. It may have expired, been used or been withdrawn.'

export const sharedLinkPath = '/cookbooks/join'

/** The link a household hands on: the token follows `#`, so no server is sent it when the page opens. */
export const shareLink = (token: string, origin: string) => `${origin}${sharedLinkPath}#${token}`

/** The token in an address's fragment, or null when there is none. */
export function tokenInHash(hash: string): string | null {
  const token = hash.replace(/^#/, '').trim()
  return token ? token : null
}

const day = (at: string) => new Date(at).toLocaleDateString('en-GB', { day: 'numeric', month: 'long' })

export const readsSince = (acceptedAt: string) => `Reads it since ${day(acceptedAt)}`

export const linkNotUsed = (expiresAt: string) => `Link not used yet, works until ${day(expiresAt)}`

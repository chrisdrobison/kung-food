export const needsConnection = 'Access tokens need a connection.'

/** The address of the MCP server on the server this page came from. */
export const serverAddress = (origin: string) => new URL('/mcp', origin).href

/** The command that adds the server to Claude Code, with the token in an Authorization header. */
export const claudeCodeCommand = (address: string, token: string) =>
  `claude mcp add --transport http kung-food ${address} --header "Authorization: Bearer ${token}"`

const day = (at: string) => new Date(at).toLocaleDateString('en-GB', { day: 'numeric', month: 'long', year: 'numeric' })

export const madeWords = (at: string) => `Made on ${day(at)}`

export const lastUsedWords = (at: string | null | undefined) => (at ? `Last used ${day(at)}` : 'Never used')

export const permissionLabel = 'What the token may do'

export const permissionWords = (permission: 'ReadOnly' | 'ChangeShoppingList') =>
  permission === 'ChangeShoppingList' ? 'Can change the shopping list' : 'Read only'

export const permissionNote = (permission: 'ReadOnly' | 'ChangeShoppingList') =>
  permission === 'ChangeShoppingList'
    ? 'It can read everything, and change the shopping list as you: add items, check them off and remove them. Claude is asked to check with you before it removes anything, but the token itself can remove.'
    : 'It can only read: it changes nothing.'

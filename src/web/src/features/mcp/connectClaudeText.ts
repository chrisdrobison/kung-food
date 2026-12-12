export const needsConnection = 'Access tokens need a connection.'

/** The address of the MCP server on the server this page came from. */
export const serverAddress = (origin: string) => new URL('/mcp', origin).href

/** The command that adds the server to Claude Code, with the token in an Authorization header. */
export const claudeCodeCommand = (address: string, token: string) =>
  `claude mcp add --transport http kung-food ${address} --header "Authorization: Bearer ${token}"`

const day = (at: string) => new Date(at).toLocaleDateString('en-GB', { day: 'numeric', month: 'long', year: 'numeric' })

export const madeWords = (at: string) => `Made on ${day(at)}`

export const lastUsedWords = (at: string | null | undefined) => (at ? `Last used ${day(at)}` : 'Never used')

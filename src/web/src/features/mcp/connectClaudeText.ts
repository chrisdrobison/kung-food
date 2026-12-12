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

export const shoppingPermission = 'ChangeShoppingList'
export const planPermission = 'ChangeWeekPlan'

export const permissionWords = (permissions: readonly string[]) => {
  const shopping = permissions.includes(shoppingPermission)
  const plan = permissions.includes(planPermission)
  if (shopping && plan) return 'Can change the shopping list and the meal plan'
  if (shopping) return 'Can change the shopping list'
  if (plan) return 'Can add to the meal plan'
  return 'Read only'
}

const shoppingNote =
  'change the shopping list as you: add items, check them off and remove them. Claude is asked to check with you before it removes anything, but the token itself can remove'
const planNote =
  'add meals to the meal plan as you; it cannot move or remove them. Claude is asked to check with you before it adds, but the token itself can add'

export const permissionNote = (permissions: readonly string[]) => {
  const shopping = permissions.includes(shoppingPermission)
  const plan = permissions.includes(planPermission)
  if (shopping && plan) return `It can read everything, ${shoppingNote}. It can also ${planNote}.`
  if (shopping) return `It can read everything, and ${shoppingNote}.`
  if (plan) return `It can read everything, and ${planNote}.`
  return 'It can only read: it changes nothing.'
}

export const needsConnection = 'Access tokens need a connection.'

/** The address of the MCP server on the server this page came from. */
export const buildServerAddress = (origin: string) => new URL('/mcp', origin).href

/** The command that adds the server to Claude Code, with the token in an Authorization header. */
export const buildClaudeCodeCommand = (address: string, token: string) =>
  `claude mcp add --transport http kung-food ${address} --header "Authorization: Bearer ${token}"`

const formatDay = (at: string) => new Date(at).toLocaleDateString('en-GB', { day: 'numeric', month: 'long', year: 'numeric' })

export const formatLastUsed = (at: string | null | undefined) => (at ? `Last used ${formatDay(at)}` : 'Never used')

export const lifetimeLabel = 'Stops working'
export const defaultLifetime = 'Days90'
export const lifetimes = [
  { value: 'Days30', label: 'After 30 days' },
  { value: defaultLifetime, label: 'After 90 days' },
  { value: 'Year', label: 'After a year' },
  { value: 'Never', label: 'Never' },
]

export const isExpired = (at: string | null | undefined, now = new Date()) => !!at && new Date(at) <= now

export const formatExpiry = (at: string | null | undefined, now = new Date()) =>
  !at ? 'Never expires' : isExpired(at, now) ? `Expired on ${formatDay(at)}` : `Expires on ${formatDay(at)}`

export const permissionLabel = 'What the token may do'

export const readPermission = 'ReadOnly'
export const shoppingPermission = 'ChangeShoppingList'
export const planPermission = 'ChangeWeekPlan'
export const recipesPermission = 'ChangeRecipes'
export const cookLogPermission = 'ChangeCookLog'

export interface TokenPermission {
  value: string
  label: string
  /** A few words shown beside the checkbox. */
  allows: string
  /** How a token's row names it after "Can"; absent for the permission every token has. */
  can?: string
  hook?: string
}

/** One entry per permission: a new permission is one more entry and nothing else. */
export const tokenPermissions: readonly TokenPermission[] = [
  {
    value: readPermission,
    label: 'Read only',
    allows: 'Recipes, cookbooks, plan, shopping, pantry and who eats here, with allergies',
  },
  {
    value: shoppingPermission,
    label: 'Change the shopping list',
    allows: 'Add, check off and remove items',
    can: 'change the shopping list',
    hook: 'data-mcp-permission-shopping',
  },
  {
    value: planPermission,
    label: 'Change the meal plan',
    allows: 'Add meals, not move or remove them',
    can: 'add to the meal plan',
    hook: 'data-mcp-permission-plan',
  },
  {
    value: recipesPermission,
    label: 'Add and change recipes',
    allows: 'Save recipes, not delete them',
    can: 'add and change recipes',
    hook: 'data-mcp-permission-recipes',
  },
  {
    value: cookLogPermission,
    label: 'Log what you cook',
    allows: 'Add cook log entries, not change them',
    can: 'log cooks',
    hook: 'data-mcp-permission-cook-log',
  },
]

const joinWithAnd = (parts: string[]) => (parts.length < 2 ? parts.join('') : `${parts.slice(0, -1).join(', ')} and ${parts.at(-1)}`)

export const describePermissions = (permissions: readonly string[]) => {
  const can = tokenPermissions.filter((permission) => permission.can && permissions.includes(permission.value)).map((permission) => permission.can!)
  return can.length > 0 ? `Can ${joinWithAnd(can)}` : 'Read only'
}

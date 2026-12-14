export const needsConnection = 'Access tokens need a connection.'

/** The address of the MCP server on the server this page came from. */
export const serverAddress = (origin: string) => new URL('/mcp', origin).href

/** The command that adds the server to Claude Code, with the token in an Authorization header. */
export const claudeCodeCommand = (address: string, token: string) =>
  `claude mcp add --transport http kung-food ${address} --header "Authorization: Bearer ${token}"`

const day = (at: string) => new Date(at).toLocaleDateString('en-GB', { day: 'numeric', month: 'long', year: 'numeric' })

export const madeWords = (at: string) => `Made on ${day(at)}`

export const lastUsedWords = (at: string | null | undefined) => (at ? `Last used ${day(at)}` : 'Never used')

export const lifetimeLabel = 'Stops working'
export const defaultLifetime = 'Days90'
export const lifetimes = [
  { value: 'Days30', label: 'After 30 days' },
  { value: defaultLifetime, label: 'After 90 days' },
  { value: 'Year', label: 'After a year' },
  { value: 'Never', label: 'Never' },
]

export const isExpired = (at: string | null | undefined, now = new Date()) => !!at && new Date(at) <= now

export const expiryWords = (at: string | null | undefined, now = new Date()) =>
  !at ? 'Never expires' : isExpired(at, now) ? `Expired on ${day(at)}` : `Expires on ${day(at)}`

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
  /** The longer account, shown in the info popover after the label. */
  detail: string
  /** How a token's row names it after "Can"; absent for the permission every token has. */
  can?: string
  hook?: string
}

/** One entry per permission: a new permission is one more entry and nothing else. */
export const tokenPermissions: readonly TokenPermission[] = [
  {
    value: readPermission,
    label: 'Read only',
    allows: 'Recipes, meal plan and shopping list',
    detail: 'every token can read this household’s recipes, meal plan and shopping list.',
  },
  {
    value: shoppingPermission,
    label: 'Change the shopping list',
    allows: 'Add, check off and remove items',
    detail: 'add items, check them off and remove them, as you. Claude is asked to check with you before it removes anything, but the token itself can remove.',
    can: 'change the shopping list',
    hook: 'data-mcp-permission-shopping',
  },
  {
    value: planPermission,
    label: 'Change the meal plan',
    allows: 'Add meals, not move or remove them',
    detail: 'add meals, as you; it cannot move or remove them. Claude is asked to check with you before it adds, but the token itself can add.',
    can: 'add to the meal plan',
    hook: 'data-mcp-permission-plan',
  },
  {
    value: recipesPermission,
    label: 'Add and change recipes',
    allows: 'Save recipes, not delete them',
    detail: 'add recipes and change them, as you, a whole recipe at a time; every change is kept as a version you can restore, and it cannot delete a recipe or change its photo. Claude is asked to check with you before it saves, but the token itself can save.',
    can: 'add and change recipes',
    hook: 'data-mcp-permission-recipes',
  },
  {
    value: cookLogPermission,
    label: 'Log what you cook',
    allows: 'Add cook log entries, not change them',
    detail: 'add entries to a recipe’s cook log, with a date, a scale and each eater’s verdict, as you; it cannot change or delete an entry. Claude is asked to check with you before it logs, but the token itself can log.',
    can: 'log cooks',
    hook: 'data-mcp-permission-cook-log',
  },
]

const listed = (parts: string[]) => (parts.length < 2 ? parts.join('') : `${parts.slice(0, -1).join(', ')} and ${parts.at(-1)}`)

export const permissionWords = (permissions: readonly string[]) => {
  const can = tokenPermissions.filter((permission) => permission.can && permissions.includes(permission.value)).map((permission) => permission.can!)
  return can.length > 0 ? `Can ${listed(can)}` : 'Read only'
}

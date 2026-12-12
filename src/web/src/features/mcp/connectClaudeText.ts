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
export const recipesPermission = 'ChangeRecipes'

export const permissionWords = (permissions: readonly string[]) => {
  const shopping = permissions.includes(shoppingPermission)
  const plan = permissions.includes(planPermission)
  const recipes = permissions.includes(recipesPermission)
  const listAndPlan =
    shopping && plan ? 'change the shopping list and the meal plan' : shopping ? 'change the shopping list' : plan ? 'add to the meal plan' : null
  if (listAndPlan && recipes) return `Can ${listAndPlan}, and add and change recipes`
  if (listAndPlan) return `Can ${listAndPlan}`
  if (recipes) return 'Can add and change recipes'
  return 'Read only'
}

const shoppingNote =
  'change the shopping list as you: add items, check them off and remove them. Claude is asked to check with you before it removes anything, but the token itself can remove'
const planNote =
  'add meals to the meal plan as you; it cannot move or remove them. Claude is asked to check with you before it adds, but the token itself can add'
const recipesNote =
  'add recipes and change them as you, replacing a whole recipe at a time; every change is kept as a version you can restore, and it cannot delete a recipe or change its photo. Claude is asked to check with you before it saves, but the token itself can save'

export const permissionNote = (permissions: readonly string[]) => {
  const notes = [
    permissions.includes(shoppingPermission) ? shoppingNote : null,
    permissions.includes(planPermission) ? planNote : null,
    permissions.includes(recipesPermission) ? recipesNote : null,
  ].filter((note): note is string => note !== null)
  if (notes.length === 0) return 'It can only read: it changes nothing.'
  if (notes.length === 1) return `It can read everything, and ${notes[0]}.`
  return `It can read everything, ${notes[0]}. ${notes
    .slice(1)
    .map((note) => `It can also ${note}.`)
    .join(' ')}`
}

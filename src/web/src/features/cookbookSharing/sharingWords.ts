export const notUsable = 'That link cannot be used. It may have expired, been used or been withdrawn.'

export const sharedLinkPath = '/cookbooks/join'

/** The link a household hands on: the token follows `#`, so no server is sent it when the page opens. */
export const shareLink = (token: string, origin: string) => `${origin}${sharedLinkPath}#${token}`

/** The token in an address's fragment, or null when there is none. */
export function tokenInHash(hash: string): string | null {
  const token = hash.replace(/^#/, '').trim()
  return token ? token : null
}

export const day = (at: string) => new Date(at).toLocaleDateString('en-GB', { day: 'numeric', month: 'long' })

export const readLine = 'They can read it, and not change it.'

export const commentLine = 'They can read it and comment on its recipes.'

export const editLine = 'They can change its recipes, which are yours.'

export const editInfo = 'A change shows everywhere you use the recipe. Every save is in its history, so you can restore an earlier one.'

export const readOnlyRefusal = 'Your household can read this cookbook, not change it.'

export const roleOptions = [
  { label: 'Read', value: 'Viewer' },
  { label: 'Comment', value: 'Commenter' },
  { label: 'Edit', value: 'Editor' },
]

type Role = 'Viewer' | 'Commenter' | 'Editor'

const canWords: Record<Role, string> = { Viewer: 'Can read', Commenter: 'Can comment', Editor: 'Can edit' }

const linkWords: Record<Role, string> = { Viewer: 'read', Commenter: 'comment', Editor: 'edit' }

export const householdLine = (role: Role, acceptedAt: string) => `${canWords[role]} · added ${day(acceptedAt)}`

export const linkLine = (role: Role, expiresAt: string) => `Link to ${linkWords[role]}, works until ${day(expiresAt)}`

export const roleChanged = (household: string, role: Role) =>
  role === 'Viewer' ? `${household} can only read now.` : `${household} can ${linkWords[role]} now.`

export const removeRecipeQuestion = (title: string) => `Remove “${title}”?`

export const removeRecipeWarning = (household: string) => `You cannot add it back. ${household} keeps the recipe.`

export const editingNotice = (household: string) => `You are changing a recipe of ${household}.`

export const saveCopyLabel = 'Save a copy'

export const saveCopyInfo = 'The copy is yours. Later changes to this recipe do not change it.'

export const anotherHouseholdHeading = 'Another household'

export const publicPageHeading = 'Public page'

export const publicPageLine = 'Anyone with the link can read it, without an account.'

export const publicPageInfo =
  "It shows the recipes with their photos and notes, as they are now. Your household's name, tags and cook log are left out. Search engines are asked not to list it."

export const turnOffQuestion = 'Turn off the public page?'

export const turnOffWarning = 'The link stops working. Turning it on again makes a new one.'

/** The address people open: this site's origin and the path the API gives. */
export const publicPageLink = (path: string, origin: string) => `${origin}${path}`

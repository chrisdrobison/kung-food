import type { ShareRole } from './cookbookSharingSource'

export const notUsable = 'That link cannot be used. It may have expired, been used or been withdrawn.'

export const sharedLinkPath = '/cookbooks/join'

/** The link a household hands on: the token follows `#`, so no server is sent it when the page opens. */
export const buildShareLink = (token: string, origin: string) => `${origin}${sharedLinkPath}#${token}`

/** The token in an address's fragment, or null when there is none. */
export function readTokenFromHash(hash: string): string | null {
  const token = hash.replace(/^#/, '').trim()
  return token ? token : null
}

export const formatDay = (at: string) => new Date(at).toLocaleDateString('en-GB', { day: 'numeric', month: 'long' })

export const readLine = 'They can read it, and not change it.'

export const commentLine = 'They can read it and comment on its recipes.'

export const editLine = 'They can change its recipes, which are yours.'

export const editInfo = 'They edit your recipes, not copies, so you see their changes too. If you do not like one, restore an earlier version from the recipe’s history.'

export const readOnlyRefusal = 'Your household can read this cookbook, not change it.'

export const roleOptions = [
  { label: 'Read', value: 'Viewer' },
  { label: 'Comment', value: 'Commenter' },
  { label: 'Edit', value: 'Editor' },
]

const canWords: Record<ShareRole, string> = { Viewer: 'Can read', Commenter: 'Can comment', Editor: 'Can edit' }

const linkWords: Record<ShareRole, string> = { Viewer: 'read', Commenter: 'comment', Editor: 'edit' }

export const canOptions = (['Viewer', 'Commenter', 'Editor'] as const).map((value) => ({ value, label: canWords[value] }))

export const formatAddedLine = (acceptedAt: string) => `Added ${formatDay(acceptedAt)}`

export const formatStopQuestion = (household: string) => `Stop sharing with ${household}?`

export const stopWarning = 'They will need a new link to see it again.'

export const formatLinkLine = (role: ShareRole, expiresAt: string) => `Link to ${linkWords[role]}, works until ${formatDay(expiresAt)}`

export const formatRoleChangedNotice = (household: string, role: ShareRole) =>
  role === 'Viewer' ? `${household} can only read now.` : `${household} can ${linkWords[role]} now.`

export const formatRemoveRecipeQuestion = (title: string) => `Take “${title}” out?`

export const formatRemoveRecipeWarning = (household: string) => `It leaves the cookbook for ${household} too. They keep the recipe, and you cannot add it back.`

export const formatEditingNotice = (household: string) => `You are changing a recipe of ${household}.`

export const saveCopyLabel = 'Save to your recipes'

export const formatSavedNotice = (title: string) => `${title} is in your recipes. It will not follow their later changes.`

export const anotherHouseholdHeading = 'Another household'

export const publicPageHeading = 'Public page'

export const publicPageLine = 'Anyone with the link can read it, without an account.'

export const publicPageInfo =
  "Use it to share this cookbook with people who do not use Kung Food. It shows the recipes with their photos and notes, and changes you make show there too. Your household's name, your tags and the record of what you cooked are left out. Search engines are asked not to list it."

export const turnOffQuestion = 'Turn off the public page?'

export const turnOffWarning = 'The link stops working. Turning it on again makes a new one.'

/** The address people open: this site's origin and the path the API gives. */
export const buildPublicPageLink = (path: string, origin: string) => `${origin}${path}`

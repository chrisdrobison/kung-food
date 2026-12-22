import { formatSize } from '@/features/storage/storageText'

export const sectionTitle = 'Delete this household'

export const sectionText = 'It goes for every member.'

export const deleteHouseholdLabel = 'Delete household'

export const formatDeletionDialogTitle = (name: string) => `Delete ${name}?`

export const formatNameFieldLabel = (name: string) => `Type ${name} to confirm`

export const downloadFirstText = 'Download everything first to keep a copy.'

export const downloadLabel = 'Download everything'

export const nameMatches = (typed: string, name: string) => typed === name

const formatCount = (exact: number | string, one: string, many: string) => `${Number(exact)} ${Number(exact) === 1 ? one : many}`

export const describeWhatIsDeleted = (preview: { members: number | string; recipes: number | string; photos: number | string; bytes: number | string }) =>
  `${formatCount(preview.members, 'member', 'members')}, ${formatCount(preview.recipes, 'recipe', 'recipes')}, ${formatCount(preview.photos, 'photo', 'photos')} and ${
    Number(preview.bytes) <= 0 ? '0 MB' : formatSize(preview.bytes)
  } of files are deleted for everyone. This cannot be undone.`

export const formatDeletionNotice = (householdName: string, deletedBy: string) => `${householdName} was deleted by ${deletedBy}.`

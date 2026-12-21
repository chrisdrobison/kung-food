import { sizeWords } from '@/features/storage/storageText'

export const sectionTitle = 'Delete this household'

export const sectionText = 'It goes for every member.'

export const deleteHouseholdLabel = 'Delete household'

export const dialogTitle = (name: string) => `Delete ${name}?`

export const nameFieldLabel = (name: string) => `Type ${name} to confirm`

export const downloadFirstText = 'Download everything first to keep a copy.'

export const downloadLabel = 'Download everything'

export const nameMatches = (typed: string, name: string) => typed === name

const counted = (exact: number | string, one: string, many: string) => `${Number(exact)} ${Number(exact) === 1 ? one : many}`

export const goneText = (preview: { members: number | string; recipes: number | string; photos: number | string; bytes: number | string }) =>
  `${counted(preview.members, 'member', 'members')}, ${counted(preview.recipes, 'recipe', 'recipes')}, ${counted(preview.photos, 'photo', 'photos')} and ${
    Number(preview.bytes) <= 0 ? '0 MB' : sizeWords(preview.bytes)
  } of files are deleted for everyone. This cannot be undone.`

export const noticeText = (householdName: string, deletedBy: string) => `${householdName} was deleted by ${deletedBy}.`

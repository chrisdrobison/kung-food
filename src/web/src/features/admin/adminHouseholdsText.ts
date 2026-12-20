import type { AdminHousehold } from '@/api'
import { moneyWords } from '@/features/models/modelUsageText'
import { sizeWords } from '@/features/storage/storageText'
import type { HouseholdSort } from './adminHouseholdsSource'

export const sortLabel = 'Sort'

export const sortOptions: { label: string; value: HouseholdSort }[] = [
  { label: 'Newest', value: 'newest' },
  { label: 'Highest spend', value: 'spend' },
  { label: 'Most storage', value: 'storage' },
]

export const householdCountText = (total: number | string) => (Number(total) === 1 ? '1 household' : `${total} households`)

export const noHouseholdsMatchText = (search: string) => `No households match “${search}”.`

export const ownersText = (emails: string[]) => `Owners: ${emails.length === 0 ? 'none' : emails.join(', ')}`

const count = (n: number | string, one: string, many: string) => `${n} ${Number(n) === 1 ? one : many}`

export const sizeText = (h: Pick<AdminHousehold, 'memberCount' | 'eaterCount' | 'recipeCount' | 'recipePhotoCount'>) =>
  [
    count(h.memberCount, 'member', 'members'),
    count(h.eaterCount, 'eater', 'eaters'),
    count(h.recipeCount, 'recipe', 'recipes'),
    count(h.recipePhotoCount, 'photo', 'photos'),
  ].join(' · ')

export const spendText = (h: Pick<AdminHousehold, 'spentUsd' | 'budgetUsd'>) => `${moneyWords(h.spentUsd)} of ${moneyWords(h.budgetUsd)} this month`

export const ownBudgetChip = 'Own budget'

export const usedWords = (bytes: number | string) => (Number(bytes) <= 0 ? '0 MB' : sizeWords(bytes))

export const storageText = (h: Pick<AdminHousehold, 'storageUsedBytes' | 'storageQuotaBytes'>) => {
  const used = usedWords(h.storageUsedBytes)
  return h.storageQuotaBytes === null || h.storageQuotaBytes === undefined ? `${used} stored, no limit` : `${used} of ${sizeWords(h.storageQuotaBytes)} stored`
}

export const ownStorageQuotaChip = 'Own quota'

export const setStorageQuotaLabel = 'Set storage quota'

export const storageQuotaDialogTitle = (name: string) => `Storage quota for ${name}`

export const storageQuotaSentence = 'At the quota, new uploads are refused.'

export const megabytesField = (bytes: number | string | null | undefined) => (bytes === null || bytes === undefined ? '' : String(Math.round(Number(bytes) / 1_048_576)))

export const createdText = (at: string | null | undefined) =>
  at ? `Created ${new Date(at).toLocaleDateString('en-GB', { day: 'numeric', month: 'long', year: 'numeric', timeZone: 'UTC' })}` : 'Created: unknown'

export const setBudgetLabel = 'Set budget'

export const budgetDialogTitle = (name: string) => `Budget for ${name}`

export const budgetFieldLabel = 'Monthly budget'

export const budgetSentence = '$0 turns AI off for this household.'

export const saveLabel = 'Save'

export const useDefaultLabel = 'Use server default'

export const loadFailedText = 'Could not load the households. Check your connection and reload.'

/** The amount in a field as a number, or null when it is empty or not a number. A number field may hold a number. */
export const amountOf = (field: string | number | null | undefined) => {
  const trimmed = String(field ?? '').trim()
  return trimmed === '' || Number.isNaN(Number(trimmed)) ? null : Number(trimmed)
}

export const amountField = (usd: number | string) => Number(usd).toFixed(2)

export const suspendedChip = 'Suspended'

export const suspendLabel = 'Suspend'

export const resumeLabel = 'Resume'

export const suspendTitle = (name: string) => `Suspend ${name}?`

export const suspendBody = (name: string) => `Members can't open ${name} until you resume it. Nothing is deleted.`

export const deletingChip = 'Deleting'

export const deleteLabel = 'Delete'

export const deleteHouseholdLabel = 'Delete household'

export const deleteTitle = (name: string) => `Delete ${name}?`

export const deleteBody = (h: Pick<AdminHousehold, 'recipeCount' | 'recipePhotoCount' | 'storageUsedBytes' | 'memberCount'>) =>
  `Deletes ${count(h.recipeCount, 'recipe', 'recipes')}, ${count(h.recipePhotoCount, 'photo', 'photos')} and ${usedWords(h.storageUsedBytes)} of files. ` +
  `Its ${count(h.memberCount, 'member', 'members')} ${Number(h.memberCount) === 1 ? 'keeps their account' : 'keep their accounts'}. There is no undo.`

export const deleteFieldLabel = (name: string) => `Type ${name} to confirm`

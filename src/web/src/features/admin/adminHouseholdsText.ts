import type { AdminHousehold } from '@/api'
import { formatMoney } from '@/features/models/modelUsageText'
import { formatSize } from '@/features/storage/storageText'
import type { HouseholdSort } from './adminHouseholdsSource'

export const sortLabel = 'Sort'

export const sortOptions: { label: string; value: HouseholdSort }[] = [
  { label: 'Newest', value: 'newest' },
  { label: 'Highest spend', value: 'spend' },
  { label: 'Most storage', value: 'storage' },
]

export const formatHouseholdCount = (total: number | string) => (Number(total) === 1 ? '1 household' : `${total} households`)

export const formatNoHouseholdsMatch = (search: string) => `No households match “${search}”.`

export const formatOwners = (emails: string[]) => `Owners: ${emails.length === 0 ? 'none' : emails.join(', ')}`

const formatCount = (n: number | string, one: string, many: string) => `${n} ${Number(n) === 1 ? one : many}`

export const describeHouseholdSize = (h: Pick<AdminHousehold, 'memberCount' | 'eaterCount' | 'recipeCount' | 'recipePhotoCount'>) =>
  [
    formatCount(h.memberCount, 'member', 'members'),
    formatCount(h.eaterCount, 'eater', 'eaters'),
    formatCount(h.recipeCount, 'recipe', 'recipes'),
    formatCount(h.recipePhotoCount, 'photo', 'photos'),
  ].join(' · ')

export const formatSpend = (h: Pick<AdminHousehold, 'spentUsd' | 'budgetUsd'>) => `${formatMoney(h.spentUsd)} of ${formatMoney(h.budgetUsd)} this month`

export const ownBudgetChip = 'Own budget'

export const formatUsedSize = (bytes: number | string) => (Number(bytes) <= 0 ? '0 MB' : formatSize(bytes))

export const formatStorageUse = (h: Pick<AdminHousehold, 'storageUsedBytes' | 'storageQuotaBytes'>) => {
  const used = formatUsedSize(h.storageUsedBytes)
  return h.storageQuotaBytes === null || h.storageQuotaBytes === undefined ? `${used} stored, no limit` : `${used} of ${formatSize(h.storageQuotaBytes)} stored`
}

export const ownStorageQuotaChip = 'Own quota'

export const setStorageQuotaLabel = 'Set storage quota'

export const formatStorageQuotaTitle = (name: string) => `Storage quota for ${name}`

export const storageQuotaSentence = 'At the quota, new uploads are refused.'

export const formatMegabytesField = (bytes: number | string | null | undefined) => (bytes === null || bytes === undefined ? '' : String(Math.round(Number(bytes) / 1_048_576)))

export const formatCreatedDate = (at: string | null | undefined) =>
  at ? `Created ${new Date(at).toLocaleDateString('en-GB', { day: 'numeric', month: 'long', year: 'numeric', timeZone: 'UTC' })}` : 'Created: unknown'

export const setBudgetLabel = 'Set budget'

export const formatBudgetTitle = (name: string) => `Budget for ${name}`

export const budgetFieldLabel = 'Monthly budget'

export const budgetSentence = '$0 turns AI off for this household.'

export const saveLabel = 'Save'

export const useDefaultLabel = 'Use server default'

export const loadFailedText = 'Could not load the households. Check your connection and reload.'

/** The amount in a field as a number, or null when it is empty or not a number. A number field may hold a number. */
export const parseAmountField = (field: string | number | null | undefined) => {
  const trimmed = String(field ?? '').trim()
  return trimmed === '' || Number.isNaN(Number(trimmed)) ? null : Number(trimmed)
}

export const formatAmountField = (usd: number | string) => Number(usd).toFixed(2)

export const suspendedChip = 'Suspended'

export const suspendLabel = 'Suspend'

export const resumeLabel = 'Resume'

export const formatSuspendTitle = (name: string) => `Suspend ${name}?`

export const formatSuspendBody = (name: string) => `Members can't open ${name} until you resume it. Nothing is deleted.`

export const deletingChip = 'Deleting'

export const deleteLabel = 'Delete'

export const deleteHouseholdLabel = 'Delete household'

export const formatDeleteTitle = (name: string) => `Delete ${name}?`

export const formatDeleteBody = (h: Pick<AdminHousehold, 'recipeCount' | 'recipePhotoCount' | 'storageUsedBytes' | 'memberCount'>) =>
  `Deletes ${formatCount(h.recipeCount, 'recipe', 'recipes')}, ${formatCount(h.recipePhotoCount, 'photo', 'photos')} and ${formatUsedSize(h.storageUsedBytes)} of files. ` +
  `Its ${formatCount(h.memberCount, 'member', 'members')} ${Number(h.memberCount) === 1 ? 'keeps their account' : 'keep their accounts'}. There is no undo.`

export const formatDeleteFieldLabel = (name: string) => `Type ${name} to confirm`

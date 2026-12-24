import type { AdminHousehold } from '@/api'
import { formatCount, formatDollars, formatUseAmount, formatUsedSize } from './adminAmountText'
import { formatFullDay } from './adminDateText'
import type { HouseholdSort } from './adminHouseholdsSource'

export const sortLabel = 'Order'

export const sortOptions: { label: string; value: HouseholdSort }[] = [
  { label: 'Newest', value: 'newest' },
  { label: 'Most AI', value: 'spend' },
  { label: 'Most stored', value: 'storage' },
]

export const searchLabel = 'Search a name or email'

export const formatHouseholdCount = (total: number | string) => formatCount(total, 'household', 'households')

export const formatNoHouseholdsMatch = (search: string) => `No households match “${search}”.`

export function formatOwnersAndMembers(household: Pick<AdminHousehold, 'ownerEmails' | 'memberCount'>) {
  const [first, ...others] = household.ownerEmails
  const owner = !first ? 'No owner' : others.length ? `${first} and ${others.length} more` : first
  return `${owner}, ${formatCount(household.memberCount, 'member', 'members')}`
}

export const formatAiUse = (household: Pick<AdminHousehold, 'spentUsd' | 'budgetUsd' | 'budgetUse'>) =>
  Number(household.budgetUsd) === 0
    ? 'AI off'
    : `AI ${formatUseAmount(household.spentUsd, household.budgetUsd, household.budgetUse, formatDollars)} of ${formatDollars(household.budgetUsd)}`

export const formatStorageUse = (household: Pick<AdminHousehold, 'storageUsedBytes' | 'storageQuotaBytes' | 'storageUse'>) =>
  household.storageQuotaBytes === null
    ? `${formatUsedSize(household.storageUsedBytes)}, no limit`
    : `${formatUseAmount(household.storageUsedBytes, household.storageQuotaBytes, household.storageUse, formatUsedSize)} of ${formatUsedSize(household.storageQuotaBytes)}`

export const formatPeople = (household: Pick<AdminHousehold, 'memberCount' | 'eaterCount'>) =>
  `${formatCount(household.memberCount, 'member', 'members')}, ${formatCount(household.eaterCount, 'person', 'people')} to cook for`

export const formatHolds = (household: Pick<AdminHousehold, 'recipeCount' | 'recipePhotoCount'>) =>
  `${formatCount(household.recipeCount, 'recipe', 'recipes')}, ${formatCount(household.recipePhotoCount, 'photo', 'photos')}`

export const formatSince = (createdAt: string | null) => (createdAt ? formatFullDay(createdAt) : 'Not recorded')

export const formatDefaultAmount = (usd: number | string) => `Default, ${formatDollars(usd)}`

export const formatDefaultStorage = (bytes: number | string | null) => `Default, ${bytes === null ? 'no limit' : formatUsedSize(bytes)}`

export const formatSuspendedToast = (name: string) => `${name} is suspended.`

export const formatResumedToast = (name: string) => `${name} is open again.`

export const notReadAgainText = 'Saved, but it could not be read again. Reload the page.'

export const loadFailedText = 'Could not load the households. Check your connection and reload.'

export const suspendedChip = 'Suspended'

export const deletingChip = 'Deleting'

export const deletingText = 'It is being deleted.'

export const deleteHouseholdLabel = 'Delete household'

export const formatDeleteTitle = (name: string) => `Delete ${name}?`

export const formatDeleteBody = (h: Pick<AdminHousehold, 'recipeCount' | 'recipePhotoCount' | 'storageUsedBytes' | 'memberCount'>) =>
  `Deletes ${formatCount(h.recipeCount, 'recipe', 'recipes')}, ${formatCount(h.recipePhotoCount, 'photo', 'photos')} and ${formatUsedSize(h.storageUsedBytes)} of files. ` +
  `Its ${formatCount(h.memberCount, 'member', 'members')} ${Number(h.memberCount) === 1 ? 'keeps their account' : 'keep their accounts'}. There is no undo.`

export const formatDeleteFieldLabel = (name: string) => `Type ${name} to confirm`

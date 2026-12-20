import type { AdminHousehold } from '@/api'
import { moneyWords } from '@/features/models/modelUsageText'
import type { HouseholdSort } from './adminHouseholdsSource'

export const sortLabel = 'Sort'

export const sortOptions: { label: string; value: HouseholdSort }[] = [
  { label: 'Newest', value: 'newest' },
  { label: 'Highest spend', value: 'spend' },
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

import type { AdminHousehold } from '@/api'
import { bytesPerMegabyte, formatAmountField, formatGigabytesField, parseAmountField, parseGigabytesField } from './adminAmountText'

export type HouseholdDraft = {
  budget: 'default' | 'own'
  amount: string
  storage: 'default' | 'own' | 'none'
  gigabytes: string
}

const readMegabytes = (household: AdminHousehold) =>
  household.storageQuotaBytes === null ? null : Math.round(Number(household.storageQuotaBytes) / bytesPerMegabyte)

export function readDraft(household: AdminHousehold): HouseholdDraft {
  const megabytes = readMegabytes(household)
  return {
    budget: household.hasOwnBudget ? 'own' : 'default',
    amount: formatAmountField(household.budgetUsd),
    storage: !household.hasOwnStorageQuota ? 'default' : megabytes === null ? 'none' : 'own',
    gigabytes: megabytes === null ? '' : formatGigabytesField(megabytes),
  }
}

/** What saving the AI limit would send: an amount, `default` to drop the own one, or undefined for nothing. */
export function planBudgetChange(household: AdminHousehold, draft: HouseholdDraft): { usd: number } | 'default' | 'invalid' | undefined {
  if (draft.budget === 'default') return household.hasOwnBudget ? 'default' : undefined
  const usd = parseAmountField(draft.amount)
  if (usd === null) return 'invalid'
  return household.hasOwnBudget && usd === Number(household.budgetUsd) ? undefined : { usd }
}

/** What saving the storage limit would send: megabytes or no limit, `default` to drop the own one, or undefined for nothing. */
export function planStorageChange(household: AdminHousehold, draft: HouseholdDraft): { mb: number | null } | 'default' | 'invalid' | undefined {
  const saved = readDraft(household)
  if (draft.storage === 'default') return household.hasOwnStorageQuota ? 'default' : undefined
  if (draft.storage === 'none') return saved.storage === 'none' ? undefined : { mb: null }
  // A field nobody changed keeps the megabytes it was made from, which three decimals may not say exactly.
  if (draft.gigabytes === saved.gigabytes && saved.gigabytes !== '') return saved.storage === 'own' ? undefined : { mb: readMegabytes(household) }
  const mb = parseGigabytesField(draft.gigabytes)
  if (mb === null) return 'invalid'
  return saved.storage === 'own' && mb === readMegabytes(household) ? undefined : { mb }
}

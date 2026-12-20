import type { ModelUsageDetail } from '@/api'

export const needsConnection = 'Model usage needs a connection.'
export const loadFailed = 'Could not load model usage.'
export const notConfigured = 'No model is set up on this server.'
export const notIncluded = 'AI is not included for this household.'

const dollars = new Intl.NumberFormat('en-US', { style: 'currency', currency: 'USD' })

/** Dollars to the cent for display; a spend under a cent is never shown as nothing. */
export const moneyWords = (usd: number | string) => {
  const amount = Number(usd)
  return amount > 0 && amount < 0.01 ? 'less than $0.01' : dollars.format(amount)
}

const resetDay = (at: string) => new Date(at).toLocaleDateString('en-GB', { day: 'numeric', month: 'long', timeZone: 'UTC' })

export const usageSentence = (usage: ModelUsageDetail) => {
  if (!usage.modelConfigured) return notConfigured
  if (Number(usage.capUsd) === 0) return notIncluded
  if (usage.serverPaused) return `AI is paused on this server until ${resetDay(usage.resetsAt)} (UTC).`
  if (usage.budgetSpent) return `The budget is spent. It starts again on ${resetDay(usage.resetsAt)} (UTC).`
  return `Used ${moneyWords(usage.spentUsd)} of ${moneyWords(usage.capUsd)}`
}

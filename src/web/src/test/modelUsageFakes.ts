import type { ModelUsageDetail } from '@/api'

/** Makes this month's model usage, by default with nothing spent. */
export const makeUsage = (over: Partial<ModelUsageDetail> = {}): ModelUsageDetail => ({
  modelConfigured: true,
  budgetSpent: false,
  serverPaused: false,
  spentUsd: 0,
  capUsd: 1,
  calls: 0,
  resetsAt: '2027-01-01T00:00:00Z',
  ...over,
})

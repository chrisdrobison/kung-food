import type { AdminOverview } from '@/api'
import { formatSize } from '@/features/storage/storageText'
import { formatCount, formatDollars, formatUseAmount, formatUsedSize } from './adminAmountText'
import { formatDayAndTime } from './adminDateText'

export const loadFailedText = 'Could not load the overview. Check your connection and reload.'

export const nothingText = 'Nothing needs a look.'

export type OverviewHousehold = AdminOverview['householdsToCheck'][number]

/** One thing worth a look, with where it leads; the storage check opens a panel instead. */
export type Attention = { key: string; title: string; text: string; to: string | { path: string; query: { open: string } } | null }

const formatResetDay = (monthStart: string) => {
  const start = new Date(monthStart)
  const next = new Date(Date.UTC(start.getUTCFullYear(), start.getUTCMonth() + 1, 1))
  return next.toLocaleDateString('en-GB', { day: 'numeric', month: 'long', timeZone: 'UTC' })
}

function listServerLimit(overview: AdminOverview): Attention[] {
  if (overview.modelCeilingUse === 'fine' || overview.modelCeilingUsd === null) return []
  const used = `${formatUseAmount(overview.spendUsd, overview.modelCeilingUsd, overview.modelCeilingUse, formatDollars)} of ${formatDollars(overview.modelCeilingUsd)}`
  return overview.modelCeilingUse === 'reached'
    ? [{ key: 'server', title: 'AI is paused for everyone', text: `${used} used. It starts again on ${formatResetDay(overview.spendMonthStart)} (UTC).`, to: '/admin/limits' }]
    : [{ key: 'server', title: 'AI for the whole server is close to its limit', text: `${used} this month`, to: '/admin/limits' }]
}

function describeHouseholdAtLimit(household: OverviewHousehold): Attention {
  const reached = household.budgetUse === 'reached' || household.storageUse === 'reached'
  const level = reached ? 'reached' : 'close'
  const ai = household.budgetUse === level
  const storage = household.storageUse === level
  const which = ai && storage ? 'limits' : ai ? 'AI limit' : 'storage limit'
  const parts = [
    ...(household.budgetUse === 'fine' ? [] : [`AI ${formatUseAmount(household.spentUsd, household.budgetUsd, household.budgetUse, formatDollars)} of ${formatDollars(household.budgetUsd)}`]),
    ...(household.storageUse === 'fine' || household.storageQuotaBytes === null
      ? []
      : [`${formatUseAmount(household.storageUsedBytes, household.storageQuotaBytes, household.storageUse, formatUsedSize)} of ${formatUsedSize(household.storageQuotaBytes)} stored`]),
  ]
  return {
    key: household.id,
    title: `${household.name} ${reached ? 'has reached its' : 'is close to its'} ${which}`,
    text: parts.join(', and '),
    to: { path: '/admin/households', query: { open: household.id } },
  }
}

function listStorageCheck({ storageCheck: check }: AdminOverview): Attention[] {
  if (!check) return []
  const found = `Found by the storage check, ${formatDayAndTime(check.ranAt)}`
  const missing = Number(check.missingCount)
  const unrecorded = Number(check.unrecordedCount)
  return [
    ...(missing > 0 ? [{ key: 'missing', title: `${missing} stored ${missing === 1 ? 'file is' : 'files are'} missing`, text: found, to: null }] : []),
    ...(unrecorded > 0
      ? [{ key: 'unrecorded', title: `${unrecorded} stored ${unrecorded === 1 ? 'file is' : 'files are'} not on the server's list`, text: found, to: null }]
      : []),
  ]
}

const describeSuspended = (household: OverviewHousehold): Attention => ({
  key: household.id,
  title: `${household.name} is suspended`,
  text: 'Resume it, or delete it for good',
  to: { path: '/admin/households', query: { open: household.id } },
})

/** The rows of Worth a look: the server's limit, households at a limit, the storage check, then suspended households. */
export const listAttention = (overview: AdminOverview): Attention[] => [
  ...listServerLimit(overview),
  ...overview.householdsToCheck.filter((h) => !h.suspended).map(describeHouseholdAtLimit),
  ...listStorageCheck(overview),
  ...overview.householdsToCheck.filter((h) => h.suspended).map(describeSuspended),
]

export function formatMoreHouseholds(overview: AdminOverview) {
  const more = Number(overview.householdsToCheckTotal) - overview.householdsToCheck.length
  return more > 0 ? `And ${formatCount(more, 'more household', 'more households')}` : null
}

export function formatCeilingLine({ modelCeilingUsd }: AdminOverview) {
  if (modelCeilingUsd === null) return 'No limit for the whole server'
  return Number(modelCeilingUsd) === 0 ? 'AI is off for the whole server' : `of ${formatDollars(modelCeilingUsd)} for the whole server`
}

export const formatStoredLine = (o: Pick<AdminOverview, 'households' | 'suspendedHouseholds'>) =>
  [formatCount(o.households, 'household', 'households'), Number(o.suspendedHouseholds) > 0 ? `${Number(o.suspendedHouseholds)} suspended` : '']
    .filter(Boolean)
    .join(', ')

export const formatAccountsLine = (o: Pick<AdminOverview, 'instanceAdmins' | 'disabledAccounts'>) =>
  [formatCount(o.instanceAdmins, 'admin', 'admins'), Number(o.disabledAccounts) > 0 ? `${Number(o.disabledAccounts)} disabled` : ''].filter(Boolean).join(', ')

export const formatSignUpMode = (o: Pick<AdminOverview, 'signUpMode'>) => (o.signUpMode === 'inviteOnly' ? 'Invite only' : 'Anyone')

export const formatOpenInvites = (open: number | string) => (Number(open) === 0 ? 'No open invites' : formatCount(open, 'open invite', 'open invites'))

export const formatStored = (o: Pick<AdminOverview, 'storageUsedBytes'>) => formatUsedSize(o.storageUsedBytes)

export function listStorageCheckFacts({ storageCheck: check }: Pick<AdminOverview, 'storageCheck'>) {
  if (!check) return []
  const describe = (count: number | string, bytes: number | string) => (Number(count) > 0 ? `${Number(count)}, ${formatSize(bytes)}` : 'None')
  return [
    { label: 'Ran', value: formatDayAndTime(check.ranAt) },
    { label: 'Missing files', value: describe(check.missingCount, check.missingBytes) },
    { label: "Files not on the server's list", value: describe(check.unrecordedCount, check.unrecordedBytes) },
  ]
}

export const storageCheckTitle = 'Storage check'

export const notRunText = 'Not run yet'

export const storageCheckMeaningLabel = 'What these mean'
export const storageCheckMeaning =
  "Once a day the server checks that the files it has stored match its own list of them. A file not on the list takes up space. A missing file is on the list but gone, so a photo may not show. The check changes nothing."

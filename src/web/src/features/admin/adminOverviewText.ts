import type { AdminOverview } from '@/api'
import { formatMoney } from '@/features/models/modelUsageText'
import { formatSize } from '@/features/storage/storageText'
import { formatActionTime } from './adminActivityText'

export const loadFailedText = 'Could not load the overview. Check your connection and reload.'

const formatCount = (value: number | string, one: string, many: string) => `${Number(value)} ${Number(value) === 1 ? one : many}`

export const buildAccountsLines = (o: Pick<AdminOverview, 'instanceAdmins' | 'disabledAccounts'>) => [
  [formatCount(o.instanceAdmins, 'admin', 'admins'), Number(o.disabledAccounts) > 0 ? `${Number(o.disabledAccounts)} disabled` : ''].filter(Boolean).join(' · '),
]

export const buildHouseholdsLines = (o: Pick<AdminOverview, 'suspendedHouseholds'>) => (Number(o.suspendedHouseholds) > 0 ? [`${Number(o.suspendedHouseholds)} suspended`] : [])

export const formatSignUpMode = (o: Pick<AdminOverview, 'signUpMode'>) => (o.signUpMode === 'inviteOnly' ? 'Invite only' : 'Open')

export const formatOpenInvites = (open: number | string) => (Number(open) === 0 ? 'No open invites' : formatCount(open, 'open invite', 'open invites'))

export const formatSpendValue = (o: Pick<AdminOverview, 'spendUsd'>) => formatMoney(o.spendUsd)

export const formatSpendMonth = (o: Pick<AdminOverview, 'spendMonthStart'>) =>
  `Since ${new Date(o.spendMonthStart).toLocaleDateString('en-GB', { day: 'numeric', month: 'long', timeZone: 'UTC' })} (UTC)`

const formatDayAndMonth = (at: Date) => at.toLocaleDateString('en-GB', { day: 'numeric', month: 'long', timeZone: 'UTC' })

/** The spend tile's lines: the month it counts from, then the ceiling or, once reached, when AI starts again. */
export const buildSpendLines = (o: Pick<AdminOverview, 'spendUsd' | 'spendMonthStart' | 'modelCeilingUsd'>) => {
  if (o.modelCeilingUsd === null || o.modelCeilingUsd === undefined) return [formatSpendMonth(o)]
  const start = new Date(o.spendMonthStart)
  const next = new Date(Date.UTC(start.getUTCFullYear(), start.getUTCMonth() + 1, 1))
  return [formatSpendMonth(o), Number(o.spendUsd) >= Number(o.modelCeilingUsd) ? `AI paused until ${formatDayAndMonth(next)} (UTC)` : `of ${formatMoney(o.modelCeilingUsd)} ceiling`]
}

export const formatStorageValue = (o: Pick<AdminOverview, 'storageUsedBytes'>) => (Number(o.storageUsedBytes) <= 0 ? '0 MB' : formatSize(o.storageUsedBytes))

export const storageLine = 'All households'

export const formatStorageCheckValue = (o: Pick<AdminOverview, 'storageCheck'>) => {
  const check = o.storageCheck
  if (!check) return 'Not run yet'
  return Number(check.unrecordedCount) > 0 || Number(check.missingCount) > 0 ? 'Drift found' : 'No drift'
}

export const buildStorageCheckLines = (o: Pick<AdminOverview, 'storageCheck'>) => {
  const check = o.storageCheck
  if (!check) return []
  return [
    ...(Number(check.unrecordedCount) > 0 ? [`${formatCount(check.unrecordedCount, 'unrecorded file', 'unrecorded files')} (${formatSize(check.unrecordedBytes)})`] : []),
    ...(Number(check.missingCount) > 0 ? [`${formatCount(check.missingCount, 'missing file', 'missing files')} (${formatSize(check.missingBytes)})`] : []),
    `Checked ${formatActionTime(check.ranAt)}`,
  ]
}

export const storageCheckInfoLabel = 'About the storage check'

export const storageCheckInfo =
  'Once a day the server checks that the files it has stored match its own list of them. Drift means they do not match. An unrecorded file takes up space but is not on the list. A missing file is on the list but gone, so a photo may not show. The check changes nothing.'

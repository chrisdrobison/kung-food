import type { AdminOverview } from '@/api'
import { moneyWords } from '@/features/models/modelUsageText'
import { sizeWords } from '@/features/storage/storageText'
import { whenText } from './adminActivityText'

export const loadFailedText = 'Could not load the overview. Check your connection and reload.'

const count = (value: number | string, one: string, many: string) => `${Number(value)} ${Number(value) === 1 ? one : many}`

export const accountsLines = (o: Pick<AdminOverview, 'instanceAdmins' | 'disabledAccounts'>) => [
  [count(o.instanceAdmins, 'admin', 'admins'), Number(o.disabledAccounts) > 0 ? `${Number(o.disabledAccounts)} disabled` : ''].filter(Boolean).join(' · '),
]

export const householdsLines = (o: Pick<AdminOverview, 'suspendedHouseholds'>) => (Number(o.suspendedHouseholds) > 0 ? [`${Number(o.suspendedHouseholds)} suspended`] : [])

export const signUpsValue = (o: Pick<AdminOverview, 'signUpMode'>) => (o.signUpMode === 'inviteOnly' ? 'Invite only' : 'Open')

export const invitesLine = (open: number | string) => (Number(open) === 0 ? 'No open invites' : count(open, 'open invite', 'open invites'))

export const spendValue = (o: Pick<AdminOverview, 'spendUsd'>) => moneyWords(o.spendUsd)

export const spendLine = (o: Pick<AdminOverview, 'spendMonthStart'>) =>
  `Since ${new Date(o.spendMonthStart).toLocaleDateString('en-GB', { day: 'numeric', month: 'long', timeZone: 'UTC' })} (UTC)`

const dayOf = (at: Date) => at.toLocaleDateString('en-GB', { day: 'numeric', month: 'long', timeZone: 'UTC' })

/** The spend tile's lines: the month it counts from, then the ceiling or, once reached, when AI starts again. */
export const spendLines = (o: Pick<AdminOverview, 'spendUsd' | 'spendMonthStart' | 'modelCeilingUsd'>) => {
  if (o.modelCeilingUsd === null || o.modelCeilingUsd === undefined) return [spendLine(o)]
  const start = new Date(o.spendMonthStart)
  const next = new Date(Date.UTC(start.getUTCFullYear(), start.getUTCMonth() + 1, 1))
  return [spendLine(o), Number(o.spendUsd) >= Number(o.modelCeilingUsd) ? `AI paused until ${dayOf(next)} (UTC)` : `of ${moneyWords(o.modelCeilingUsd)} ceiling`]
}

export const storageValue = (o: Pick<AdminOverview, 'storageUsedBytes'>) => (Number(o.storageUsedBytes) <= 0 ? '0 MB' : sizeWords(o.storageUsedBytes))

export const storageLine = 'All households'

export const storageCheckValue = (o: Pick<AdminOverview, 'storageCheck'>) => {
  const check = o.storageCheck
  if (!check) return 'Not run yet'
  return Number(check.unrecordedCount) > 0 || Number(check.missingCount) > 0 ? 'Drift found' : 'No drift'
}

export const storageCheckLines = (o: Pick<AdminOverview, 'storageCheck'>) => {
  const check = o.storageCheck
  if (!check) return []
  return [
    ...(Number(check.unrecordedCount) > 0 ? [`${count(check.unrecordedCount, 'unrecorded file', 'unrecorded files')} (${sizeWords(check.unrecordedBytes)})`] : []),
    ...(Number(check.missingCount) > 0 ? [`${count(check.missingCount, 'missing file', 'missing files')} (${sizeWords(check.missingBytes)})`] : []),
    `Checked ${whenText(check.ranAt)}`,
  ]
}

export const storageCheckInfoLabel = 'About the storage check'

export const storageCheckInfo =
  'Once a day the server compares the bucket with the ledger. Unrecorded: a file with no ledger entry. Missing: an entry with no file. It reports; it deletes nothing.'

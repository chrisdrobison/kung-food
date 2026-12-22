import { describe, expect, it } from 'vitest'
import type { AdminOverview } from '@/api'
import { formatActionTime } from './adminActivityText'
import {
  buildAccountsLines,
  buildHouseholdsLines,
  formatOpenInvites,
  formatSignUpMode,
  formatSpendMonth,
  buildSpendLines,
  formatSpendValue,
  buildStorageCheckLines,
  formatStorageCheckValue,
  formatStorageValue,
} from './adminOverviewText'

const ranAt = '2026-12-20T14:05:00Z'
const makeStorageCheck = (unrecordedCount: number, missingCount: number): Pick<AdminOverview, 'storageCheck'> => ({
  storageCheck: { ranAt, unrecordedCount, unrecordedBytes: 12 * 1024 * 1024, missingCount, missingBytes: 2 * 1024 * 1024 },
})

describe('the admin overview words', () => {
  it('counts admins in the singular and plural, and names disabled accounts only when there are some', () => {
    expect(buildAccountsLines({ instanceAdmins: 1, disabledAccounts: 0 })).toEqual(['1 admin'])
    expect(buildAccountsLines({ instanceAdmins: 2, disabledAccounts: 1 })).toEqual(['2 admins · 1 disabled'])
  })

  it('names suspended households only when there are some', () => {
    expect(buildHouseholdsLines({ suspendedHouseholds: 0 })).toEqual([])
    expect(buildHouseholdsLines({ suspendedHouseholds: 1 })).toEqual(['1 suspended'])
  })

  it('says who can sign up and how many invites are open', () => {
    expect(formatSignUpMode({ signUpMode: 'open' })).toBe('Open')
    expect(formatSignUpMode({ signUpMode: 'inviteOnly' })).toBe('Invite only')
    expect([0, 1, 3].map(formatOpenInvites)).toEqual(['No open invites', '1 open invite', '3 open invites'])
  })

  it('shows the spend in dollars and the month it counts from in UTC', () => {
    expect(formatSpendValue({ spendUsd: 3 })).toBe('$3.00')
    expect(formatSpendMonth({ spendMonthStart: '2026-12-01T00:00:00Z' })).toBe('Since 1 December (UTC)')
  })

  it('adds the ceiling under the month when one is set, and when AI starts again once it is reached', () => {
    const month = { spendMonthStart: '2026-12-01T00:00:00Z' }
    expect(buildSpendLines({ ...month, spendUsd: 3, modelCeilingUsd: null })).toEqual(['Since 1 December (UTC)'])
    expect(buildSpendLines({ ...month, spendUsd: 3, modelCeilingUsd: 20 })).toEqual(['Since 1 December (UTC)', 'of $20.00 ceiling'])
    expect(buildSpendLines({ ...month, spendUsd: 20, modelCeilingUsd: 20 })).toEqual(['Since 1 December (UTC)', 'AI paused until 1 January (UTC)'])
    expect(buildSpendLines({ ...month, spendUsd: 0, modelCeilingUsd: 0 })).toEqual(['Since 1 December (UTC)', 'AI paused until 1 January (UTC)'])
  })

  it('shows 0 MB when nothing is stored and the rounded size otherwise', () => {
    expect(formatStorageValue({ storageUsedBytes: 0 })).toBe('0 MB')
    expect(formatStorageValue({ storageUsedBytes: Math.round(1.2 * 1024 ** 3) })).toBe('1.2 GB')
  })

  it('says the check has not run when there is none', () => {
    expect(formatStorageCheckValue({ storageCheck: null })).toBe('Not run yet')
    expect(buildStorageCheckLines({ storageCheck: null })).toEqual([])
  })

  it('says there is no drift, with the time, when nothing was found', () => {
    expect(formatStorageCheckValue(makeStorageCheck(0, 0))).toBe('No drift')
    expect(buildStorageCheckLines(makeStorageCheck(0, 0))).toEqual([`Checked ${formatActionTime(ranAt)}`])
  })

  it('lists only the findings above zero, with the singular for one', () => {
    expect(formatStorageCheckValue(makeStorageCheck(4, 0))).toBe('Drift found')
    expect(buildStorageCheckLines(makeStorageCheck(4, 0))).toEqual(['4 unrecorded files (12 MB)', `Checked ${formatActionTime(ranAt)}`])
    expect(buildStorageCheckLines(makeStorageCheck(1, 1))).toEqual(['1 unrecorded file (12 MB)', '1 missing file (2 MB)', `Checked ${formatActionTime(ranAt)}`])
    expect(buildStorageCheckLines(makeStorageCheck(0, 1))).toEqual(['1 missing file (2 MB)', `Checked ${formatActionTime(ranAt)}`])
  })
})

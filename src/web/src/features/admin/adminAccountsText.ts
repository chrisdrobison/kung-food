import type { AdminAccount, AdminAccountList, AdminSignInMethod } from '@/api'
import { formatCount } from './adminAmountText'
import { formatFullDay } from './adminDateText'

const methodNames: Record<AdminSignInMethod, string> = { passkey: 'Passkey', password: 'Password', google: 'Google' }

export const searchLabel = 'Search a name or email'

export const loadFailedText = 'Could not load the accounts. Check your connection and reload.'

export const formatAccountCount = (total: number | string) => formatCount(total, 'account', 'accounts')

export const formatNoAccountsMatch = (search: string) => `No accounts match “${search}”.`

export const countPages = (list: Pick<AdminAccountList, 'total' | 'pageSize'>) => Math.max(1, Math.ceil(Number(list.total) / Number(list.pageSize)))

export const formatPagePosition = (page: number, pages: number) => `Page ${page} of ${pages}`

export const formatJoinedDate = (at: string | null | undefined) => (at ? formatFullDay(at) : 'Not recorded')

export const formatSignInMethods = (methods: AdminSignInMethod[]) => (methods.length === 0 ? 'None' : methods.map((m) => methodNames[m]).join(', '))

export const formatHouseholdNames = (households: AdminAccount['households']) =>
  households.length === 0 ? 'No household' : households.map((h) => h.name).join(', ')

export const formatMembership = (household: AdminAccount['households'][number]) => `${household.name}, ${household.role.toLowerCase()}`

/** Which of the people's colours an account's initials have: the same for it everywhere. */
export const pickAvatarTone = (accountId: string) => [...accountId].reduce((hash, character) => (hash * 31 + character.charCodeAt(0)) % 997, 0) % 6

export const formatDisabledToast = (name: string) => `${name} can't sign in.`

export const formatEnabledToast = (name: string) => `${name} can sign in again.`

/** A page number from the address: a whole number from 1, else 1. */
export const parsePageFromAddress = (value: unknown) => {
  const page = typeof value === 'string' && /^\d+$/.test(value) ? Number(value) : 1
  return page >= 1 ? page : 1
}

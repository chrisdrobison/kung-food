import type { AdminAccount, AdminAccountList, AdminSignInMethod } from '@/api'

const notRecorded = 'Not recorded'

const methodNames: Record<AdminSignInMethod, string> = { passkey: 'Passkey', password: 'Password', google: 'Google' }

export const formatAccountCount = (total: number | string) => (Number(total) === 1 ? '1 account' : `${total} accounts`)

export const formatNoAccountsMatch = (search: string) => `No accounts match “${search}”.`

export const countPages = (list: Pick<AdminAccountList, 'total' | 'pageSize'>) => Math.max(1, Math.ceil(Number(list.total) / Number(list.pageSize)))

export const formatPagePosition = (page: number, pages: number) => `Page ${page} of ${pages}`

export const formatJoinedDate = (at: string | null | undefined) =>
  at ? new Date(at).toLocaleDateString('en-GB', { day: 'numeric', month: 'long', year: 'numeric' }) : notRecorded

export const formatLastSignIn = (at: string | null | undefined) =>
  at
    ? new Date(at).toLocaleString('en-GB', { day: 'numeric', month: 'long', year: 'numeric', hour: '2-digit', minute: '2-digit' })
    : notRecorded

export const formatSignInMethods = (methods: AdminSignInMethod[]) => (methods.length === 0 ? 'None' : methods.map((m) => methodNames[m]).join(', '))

export const formatHouseholdNames = (households: AdminAccount['households']) =>
  households.length === 0 ? 'None' : households.map((h) => `${h.name} (${h.role})`).join(', ')

/** A page number from the address: a whole number from 1, else 1. */
export const parsePageFromAddress = (value: unknown) => {
  const page = typeof value === 'string' && /^\d+$/.test(value) ? Number(value) : 1
  return page >= 1 ? page : 1
}

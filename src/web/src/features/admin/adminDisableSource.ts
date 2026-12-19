import { disableAccount, enableAccount } from '@/api'

export const disable = (accountId: string) => disableAccount({ path: { id: accountId } })

export const enable = (accountId: string) => enableAccount({ path: { id: accountId } })

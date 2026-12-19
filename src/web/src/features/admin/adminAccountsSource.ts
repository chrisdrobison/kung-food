import { listAdminAccounts, type AdminAccountList } from '@/api'

export async function loadAdminAccounts(search: string, page: number): Promise<AdminAccountList> {
  return (await listAdminAccounts({ query: { search: search || undefined, page } })).data
}

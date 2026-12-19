import { getAdminOverview, type AdminOverview } from '@/api'

export async function loadAdminOverview(): Promise<AdminOverview> {
  return (await getAdminOverview()).data
}

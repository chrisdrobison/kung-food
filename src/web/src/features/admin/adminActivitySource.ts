import { listAdminActions, type AdminActionList } from '@/api'

export async function loadAdminActivity(admin: string, target: string, page: number): Promise<AdminActionList> {
  return (await listAdminActions({ query: { admin: admin || undefined, target: target || undefined, page } })).data
}

import {
  clearHouseholdBudget,
  clearHouseholdStorageQuota,
  deleteHousehold,
  getAdminHousehold,
  listAdminHouseholds,
  resumeHousehold,
  setHouseholdBudget,
  setHouseholdStorageQuota,
  suspendHousehold,
  type AdminHousehold,
  type AdminHouseholdList,
} from '@/api'

export type HouseholdSort = 'newest' | 'spend' | 'storage'

export async function loadAdminHouseholds(search: string, sort: HouseholdSort, page: number): Promise<AdminHouseholdList> {
  return (await listAdminHouseholds({ query: { search: search || undefined, sort: sort === 'newest' ? undefined : sort, page } })).data
}

export async function loadAdminHousehold(householdId: string): Promise<AdminHousehold> {
  return (await getAdminHousehold({ path: { id: householdId } })).data
}

export async function saveHouseholdBudget(householdId: string, usd: number): Promise<void> {
  await setHouseholdBudget({ path: { id: householdId }, body: { usd } })
}

export async function clearOwnBudget(householdId: string): Promise<void> {
  await clearHouseholdBudget({ path: { id: householdId } })
}

export async function saveStorageQuota(householdId: string, mb: number | null): Promise<void> {
  await setHouseholdStorageQuota({ path: { id: householdId }, body: { mb } })
}

export async function clearOwnStorageQuota(householdId: string): Promise<void> {
  await clearHouseholdStorageQuota({ path: { id: householdId } })
}

export const suspend = (householdId: string) => suspendHousehold({ path: { id: householdId } })

export const resume = (householdId: string) => resumeHousehold({ path: { id: householdId } })

export const deleteForever = (householdId: string, name: string) => deleteHousehold({ path: { id: householdId }, body: { name } })

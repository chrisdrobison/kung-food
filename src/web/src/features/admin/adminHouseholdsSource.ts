import { clearHouseholdBudget, listAdminHouseholds, resumeHousehold, setHouseholdBudget, suspendHousehold, type AdminHouseholdList } from '@/api'

export type HouseholdSort = 'newest' | 'spend'

export async function loadAdminHouseholds(search: string, sort: HouseholdSort, page: number): Promise<AdminHouseholdList> {
  return (await listAdminHouseholds({ query: { search: search || undefined, sort: sort === 'newest' ? undefined : sort, page } })).data
}

export async function saveHouseholdBudget(householdId: string, usd: number): Promise<void> {
  await setHouseholdBudget({ path: { id: householdId }, body: { usd } })
}

export async function clearOwnBudget(householdId: string): Promise<void> {
  await clearHouseholdBudget({ path: { id: householdId } })
}

export const suspend = (householdId: string) => suspendHousehold({ path: { id: householdId } })

export const resume = (householdId: string) => resumeHousehold({ path: { id: householdId } })

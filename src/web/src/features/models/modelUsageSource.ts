import { getModelUsage, type ModelUsageDetail } from '@/api'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'

export async function loadModelUsage(): Promise<ModelUsageDetail> {
  const householdId = await useHouseholdStore().resolve()
  return (await getModelUsage({ path: { householdId } })).data
}

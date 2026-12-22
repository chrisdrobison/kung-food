import { getModelUsage, type ModelUsageDetail } from '@/api'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'

export async function loadModelUsage(): Promise<ModelUsageDetail> {
  const householdId = await useHouseholdStore().resolve()
  return (await getModelUsage({ path: { householdId } })).data
}

/** Whether the server has a model and the household has budget left; false when that cannot be read. */
export async function checkModelAvailable(): Promise<boolean> {
  try {
    const usage = await loadModelUsage()
    return usage.modelConfigured && !usage.budgetSpent && !usage.serverPaused
  } catch {
    return false
  }
}

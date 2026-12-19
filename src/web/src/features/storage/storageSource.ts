import { getStorageUsed, type StorageUsedDetail } from '@/api'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'

export async function loadStorageUsed(): Promise<StorageUsedDetail> {
  const householdId = await useHouseholdStore().resolve()
  return (await getStorageUsed({ path: { householdId } })).data
}

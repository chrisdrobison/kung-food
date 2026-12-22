import { addEater, listEaters, removeEater, updateEater, type EaterDetail } from '@/api'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'

export async function loadEaters(): Promise<EaterDetail[]> {
  const householdId = await useHouseholdStore().resolve()
  return (await listEaters({ path: { householdId } })).data
}

export async function addPerson(name: string): Promise<EaterDetail> {
  const householdId = await useHouseholdStore().resolve()
  return (await addEater({ path: { householdId }, body: { name, dietaryFlags: [] } })).data
}

/** Renames an eater, sending back its dietary flags, which the call would otherwise replace. */
export async function renamePerson(eater: EaterDetail, name: string): Promise<EaterDetail> {
  const householdId = await useHouseholdStore().resolve()
  return (await updateEater({ path: { householdId, eaterId: eater.id }, body: { name, dietaryFlags: eater.dietaryFlags } })).data
}

export async function removePerson(eaterId: string): Promise<void> {
  const householdId = await useHouseholdStore().resolve()
  await removeEater({ path: { householdId, eaterId } })
}

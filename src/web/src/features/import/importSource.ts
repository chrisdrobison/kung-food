import { getImport, startImport, undoImport, type ImportDetail } from '@/api'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'

// An import is read from the server every time: it is not kept for offline use.
export async function startImportOf(url: string): Promise<ImportDetail> {
  const householdId = await useHouseholdStore().resolve()
  return (await startImport({ path: { householdId }, body: { url } })).data
}

export const textMaxLength = 100_000

export async function startTextImportOf(text: string): Promise<ImportDetail> {
  const householdId = await useHouseholdStore().resolve()
  return (await startImport({ path: { householdId }, body: { url: null, text } })).data
}

export async function undoImportOf(importId: string, confirmLosingEdits: boolean): Promise<ImportDetail> {
  const householdId = await useHouseholdStore().resolve()
  return (await undoImport({ path: { householdId, importId }, body: { confirmLosingEdits } })).data
}

export async function loadImport(importId: string): Promise<ImportDetail> {
  const householdId = await useHouseholdStore().resolve()
  return (await getImport({ path: { householdId, importId } })).data
}

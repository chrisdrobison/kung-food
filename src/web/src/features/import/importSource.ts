import { getImport, startFileImport, startImport, type ImportDetail } from '@/api'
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

export const fileMaxBytes = 10 * 1024 * 1024

const fileTypeAsked = 'Choose a PDF, a Word .docx file or a photo.'

/** Why a file cannot be imported, judged before anything is uploaded; undefined when it can. */
export function fileRefusal(file: File | null): string | undefined {
  if (!file) return fileTypeAsked
  if (!/\.(pdf|docx|jpe?g|png|heic|heif)$/i.test(file.name)) return `${fileTypeAsked} Save an old .doc file as .docx or PDF first.`
  if (file.size === 0) return 'This file is empty. Choose a different one.'
  return file.size > fileMaxBytes ? 'This file is larger than 10 MB. Choose a smaller one.' : undefined
}

export async function startFileImportOf(file: File): Promise<ImportDetail> {
  const householdId = await useHouseholdStore().resolve()
  return (await startFileImport({ path: { householdId }, body: { file } })).data
}

export async function loadImport(importId: string): Promise<ImportDetail> {
  const householdId = await useHouseholdStore().resolve()
  return (await getImport({ path: { householdId, importId } })).data
}

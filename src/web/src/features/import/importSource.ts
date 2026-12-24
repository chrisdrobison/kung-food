import {
  chooseImportRecipes,
  discardImport,
  getGoogleDriveSettings,
  getImport,
  listImports,
  readImportWithAi,
  startDriveImport,
  startFileImport,
  startPageImport,
  startImport,
  type DrivePickerSettings,
  type ImportDetail,
  type ImportListItem,
} from '@/api'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'
import { toFailure } from '@/features/recipe/recipeSource'

/** Starts an import of a web address; imports are not kept for offline use. */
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
export const paprikaMaxBytes = 50 * 1024 * 1024

const fileTypeAsked = 'Choose a PDF, a Word .docx file, a photo or a Paprika .paprikarecipes file.'

/** Why a file cannot be imported, judged before anything is uploaded; undefined when it can. */
export function getFileRefusal(file: File | null): string | undefined {
  if (!file) return fileTypeAsked
  if (!/\.(pdf|docx|jpe?g|png|heic|heif|paprikarecipes?)$/i.test(file.name)) return `${fileTypeAsked} Save an old .doc file as .docx or PDF first.`
  if (file.size === 0) return 'This file is empty. Choose a different one.'
  if (/\.paprikarecipes?$/i.test(file.name))
    return file.size > paprikaMaxBytes ? 'This file is larger than 50 MB. Choose a smaller one.' : undefined
  return file.size > fileMaxBytes ? 'This file is larger than 10 MB. Choose a smaller one.' : undefined
}

/** A photo the browser can be expected to show: not HEIC, which only some browsers read. */
export const isShowableImage = (file: File) => /\.(jpe?g|png)$/i.test(file.name) || /^image\/(jpeg|png|webp)$/.test(file.type)

export async function startFileImportOf(file: File): Promise<ImportDetail> {
  const householdId = await useHouseholdStore().resolve()
  return (await startFileImport({ path: { householdId }, body: { file } })).data
}

export async function startPageImportOf(url: string, html: string): Promise<ImportDetail> {
  const householdId = await useHouseholdStore().resolve()
  const page = new File([html], 'page.html', { type: 'text/html' })
  return (await startPageImport({ path: { householdId }, body: { url, page } })).data
}

export async function loadImport(importId: string): Promise<ImportDetail> {
  const householdId = await useHouseholdStore().resolve()
  return (await getImport({ path: { householdId, importId } })).data
}

export async function loadImportQueue(): Promise<ImportListItem[]> {
  const householdId = await useHouseholdStore().resolve()
  return (await listImports({ path: { householdId } })).data
}

/** The words for recipes that could not be asked for. */
export function describeStartFailure(error: unknown): string {
  const reason = toFailure(error)
  return reason.kind === 'unreachable' ? 'Importing needs a connection. Try again when you are back online.' : reason.message
}

export async function chooseRecipesOf(importId: string, indexes: number[]): Promise<ImportDetail[]> {
  const householdId = await useHouseholdStore().resolve()
  return (await chooseImportRecipes({ path: { householdId, importId }, body: { indexes } })).data
}

export async function chooseWholeOf(importId: string): Promise<ImportDetail[]> {
  const householdId = await useHouseholdStore().resolve()
  return (await chooseImportRecipes({ path: { householdId, importId }, body: { whole: true } })).data
}

export async function discardImportOf(importId: string): Promise<void> {
  const householdId = await useHouseholdStore().resolve()
  await discardImport({ path: { householdId, importId } })
}

export async function readImportWithAiOf(importId: string): Promise<void> {
  const householdId = await useHouseholdStore().resolve()
  await readImportWithAi({ path: { householdId, importId } })
}

/** What the Picker needs, or null when this server does not offer Google Drive (or cannot be asked). */
export async function loadDriveSettings(): Promise<DrivePickerSettings | null> {
  try {
    return (await getGoogleDriveSettings()).data
  } catch {
    return null
  }
}

export async function startDriveImportOf(fileId: string, accessToken: string): Promise<ImportDetail> {
  const householdId = await useHouseholdStore().resolve()
  return (await startDriveImport({ path: { householdId }, body: { fileId, accessToken } })).data
}

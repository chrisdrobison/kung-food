import { getArchiveRestore, listArchiveRestores, startArchiveRestore, type ArchiveRestoreDetail } from '@/api'
import { announceRecipesChanged } from '@/features/recipe/recipesChange'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'

export const archiveMaxBytes = 100 * 1024 * 1024

const archiveAsked = 'Choose the zip that Download everything made.'

/** Why a file cannot be brought in, judged before anything is uploaded; undefined when it can. */
export function getArchiveRefusal(file: File | null): string | undefined {
  if (!file || !/\.zip$/i.test(file.name)) return archiveAsked
  if (file.size === 0) return 'This file is empty. Choose a different one.'
  return file.size > archiveMaxBytes ? 'This file is larger than 100 MB. Choose a smaller one.' : undefined
}

export const isSettled = (restore: ArchiveRestoreDetail) => restore.state === 'Done' || restore.state === 'Failed'

export async function startArchiveRestoreOf(file: File): Promise<ArchiveRestoreDetail> {
  const householdId = await useHouseholdStore().resolve()
  return (await startArchiveRestore({ path: { householdId }, body: { file } })).data
}

export async function loadArchiveRestore(restoreId: string): Promise<ArchiveRestoreDetail> {
  const householdId = await useHouseholdStore().resolve()
  const restore = (await getArchiveRestore({ path: { householdId, restoreId } })).data
  if (restore.state === 'Done') announceRecipesChanged()
  return restore
}

/** The household's latest restore (the server lists newest first); null when none was ever started. */
export async function loadLatestArchiveRestore(): Promise<ArchiveRestoreDetail | null> {
  const householdId = await useHouseholdStore().resolve()
  return (await listArchiveRestores({ path: { householdId } })).data[0] ?? null
}

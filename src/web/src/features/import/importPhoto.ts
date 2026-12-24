import type { ImportDetail } from '@/api'

export interface ImportPhotoFacts {
  state: 'fetching' | 'kept' | 'failed'
  width: number
  height: number
  /** The household's own copy of the page's photo, a small preview. Never the page's address. */
  src: string | null
}

const buildPreviewAddress = (householdId: string, importId: string, version: string) =>
  `/api/households/${householdId}/imports/${importId}/image?v=${encodeURIComponent(version)}`

/** One of the pictures a draft was read from, by its place from 0. */
export const buildSourcePictureAddress = (householdId: string, importId: string, index: number) =>
  `/api/households/${householdId}/imports/${importId}/source-pictures/${index}`

/**
 * What the review shows of the page's photo: nothing for an import with no photo, a quiet wait while it is copied, the preview
 * once it is kept and a quiet line when it could not be, which includes a wait that was given up (`searching` false).
 */
export function getImportPhotoFacts(detail: ImportDetail | null, householdId: string | null, searching: boolean): ImportPhotoFacts | null {
  const image = detail?.image
  if (!detail || !image) return null
  if (image.state === 'Fetching' && searching) return { state: 'fetching', width: 0, height: 0, src: null }
  if (image.state !== 'Kept') return { state: 'failed', width: 0, height: 0, src: null }
  if (!householdId) return null
  return { state: 'kept', width: Number(image.width), height: Number(image.height), src: buildPreviewAddress(householdId, detail.id, image.version) }
}

/** What to send as `keepPhoto` when saving: the member's choice for a photo they can see, false for one they cannot, nothing for an import with no photo. */
export function getKeepPhotoChoice(detail: ImportDetail | null, keep: boolean): boolean | undefined {
  const image = detail?.image
  if (!image) return undefined
  return image.state === 'Kept' ? keep : false
}

import type { RecipePhotoDetail } from '@/api'
import { buildPlaceholderAddress } from './blurhash'

export const photoMaxBytes = 15 * 1024 * 1024

/** The picture types the server reads; the first entry lets a phone offer its camera and library. */
export const photoAccept = 'image/*,image/jpeg,image/png,image/webp,image/heic,.heic'

export interface PhotoSources {
  avif: string
  webp: string
  /** The image for a browser that reads neither source: the largest WebP. */
  src: string
}

export interface PhotoFacts {
  state: 'processing' | 'ready' | 'failed'
  width: number
  height: number
  placeholder: string | null
  failureReason: string | null
  sources: PhotoSources | null
}

/** The picture an import copied from its source, shown before there is a recipe to hold one. */
export interface CopiedPhoto {
  state: 'fetching' | 'kept' | 'failed'
  width: number
  height: number
  src: string | null
  fromFile: boolean
}

export interface PhotoOwner {
  householdId: string
  recipeId: string
  /** Set when the recipe is read through a cookbook another household shares. */
  cookbookId?: string
}

const buildImageAddress = ({ householdId, recipeId, cookbookId }: PhotoOwner, edge: number | string, extension: string, version: string) =>
  `/api/households/${householdId}/${cookbookId ? `shared-cookbooks/${cookbookId}/` : ''}recipes/${recipeId}/photo/${edge}.${extension}?v=${encodeURIComponent(version)}`

/** `srcset` strings built from the real pixel width of each size, so a portrait photo is not mistaken for a wider one. */
export function buildPhotoSources(owner: PhotoOwner, photo: RecipePhotoDetail): PhotoSources | null {
  const variants = [...photo.variants].sort((a, b) => Number(a.width) - Number(b.width))
  const largest = variants[variants.length - 1]
  if (!largest) return null
  const set = (extension: string) =>
    variants.map((v) => `${buildImageAddress(owner, v.edge, extension, photo.version)} ${Number(v.width)}w`).join(', ')
  return { avif: set('avif'), webp: set('webp'), src: buildImageAddress(owner, largest.edge, 'webp', photo.version) }
}

export function buildPhotoFacts(owner: PhotoOwner | null, photo: RecipePhotoDetail): PhotoFacts {
  const width = Number(photo.width)
  const height = Number(photo.height)
  return {
    state: photo.state === 'Ready' ? 'ready' : photo.state === 'Failed' ? 'failed' : 'processing',
    width,
    height,
    placeholder: buildPlaceholderAddress(photo.placeholder, width, height),
    failureReason: photo.failureReason,
    sources: owner && photo.state === 'Ready' ? buildPhotoSources(owner, photo) : null,
  }
}

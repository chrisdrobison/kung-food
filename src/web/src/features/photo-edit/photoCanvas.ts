import { planOutput, computeRotatedSize, type Frame } from './crop'

export const jpegQuality = 0.9
const previewSide = 1200

/** Opens a photo upright, as the camera meant it (the browser applies the EXIF orientation). Rejects when the browser cannot read it. */
export async function decodePhoto(file: File): Promise<ImageBitmap> {
  try {
    return await createImageBitmap(file, { imageOrientation: 'from-image' })
  } catch {
    return await createImageBitmap(file)
  }
}

function turn(context: CanvasRenderingContext2D, turns: number, width: number, height: number) {
  context.translate(width / 2, height / 2)
  context.rotate((turns * Math.PI) / 2)
}

/** Draws the whole photo, turned, at a size that fits the sheet. */
export function drawPreview(canvas: HTMLCanvasElement, photo: ImageBitmap, turns: number) {
  const shown = computeRotatedSize(photo.width, photo.height, turns)
  const scale = Math.min(1, previewSide / Math.max(shown.width, shown.height))
  canvas.width = Math.round(shown.width * scale)
  canvas.height = Math.round(shown.height * scale)
  const context = canvas.getContext('2d')!
  context.save()
  turn(context, turns, canvas.width, canvas.height)
  const width = photo.width * scale
  const height = photo.height * scale
  context.drawImage(photo, -width / 2, -height / 2, width, height)
  context.restore()
}

const buildJpegName = (name: string) => `${name.replace(/\.[^./\\]*$/, '') || 'photo'}.jpg`

/** The cropped, turned photo as a JPEG named after the original; every piece of metadata is left behind. */
export async function encodeCrop(photo: ImageBitmap, turns: number, frame: Frame, originalName: string): Promise<File> {
  const plan = planOutput(photo.width, photo.height, turns, frame)
  const canvas = document.createElement('canvas')
  canvas.width = plan.width
  canvas.height = plan.height
  const context = canvas.getContext('2d')!
  context.fillStyle = '#fff'
  context.fillRect(0, 0, canvas.width, canvas.height)
  context.save()
  turn(context, turns, canvas.width, canvas.height)
  const width = plan.source.width * plan.scale
  const height = plan.source.height * plan.scale
  context.drawImage(photo, plan.source.x, plan.source.y, plan.source.width, plan.source.height, -width / 2, -height / 2, width, height)
  context.restore()
  const blob = await new Promise<Blob | null>((resolve) => canvas.toBlob(resolve, 'image/jpeg', jpegQuality))
  if (!blob) throw new Error('The browser could not make the photo.')
  return new File([blob], buildJpegName(originalName), { type: 'image/jpeg' })
}

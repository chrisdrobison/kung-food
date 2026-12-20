export const barcodeFormats = ['ean_13', 'ean_8', 'upc_a'] as const

export interface Detector {
  detect(source: ImageBitmapSource): Promise<{ rawValue: string }[]>
}

export interface DetectorClass {
  new (options: { formats: string[] }): Detector
  getSupportedFormats?: () => Promise<readonly string[]>
}

export const lookEveryMs = 200

/** The browser's own detector when it reads all three formats, else the zxing-wasm ponyfill. */
export async function chooseDetector(native: DetectorClass | undefined, ponyfill: () => Promise<DetectorClass>): Promise<Detector> {
  const supported = (await native?.getSupportedFormats?.().catch(() => [])) ?? []
  const options = { formats: [...barcodeFormats] }
  if (native && barcodeFormats.every((format) => supported.includes(format))) return new native(options)
  return new (await ponyfill())(options)
}

/** Loads the reader only when the sheet needs it. */
export function openDetector(): Promise<Detector> {
  const native = (globalThis as { BarcodeDetector?: DetectorClass }).BarcodeDetector
  return chooseDetector(native, async () => (await import('./zxingDetector')).ZXingDetector)
}

/** The first number read from a picture, or null when it holds none. */
export async function readPhoto(detector: Detector, file: Blob): Promise<string | null> {
  const picture = await createImageBitmap(file)
  try {
    return (await detector.detect(picture))[0]?.rawValue ?? null
  } finally {
    picture.close()
  }
}

export interface RunningCamera {
  stop: () => void
}

/** Shows the rear camera in the video and reads a frame about every 200 ms. The first number read stops the camera and is given to `onRead`. Rejects when no camera can be opened. */
export async function startCamera(detector: Detector, video: HTMLVideoElement, onRead: (digits: string) => void): Promise<RunningCamera> {
  const devices = navigator.mediaDevices
  if (!devices?.getUserMedia) throw new Error('This browser cannot open a camera.')
  const stream = await devices.getUserMedia({ video: { facingMode: 'environment' }, audio: false })
  let stopped = false
  let timer: ReturnType<typeof setTimeout> | undefined

  const stop = () => {
    stopped = true
    clearTimeout(timer)
    for (const track of stream.getTracks()) track.stop()
  }

  video.srcObject = stream
  await video.play().catch(() => {})

  const look = async () => {
    const found = await detector.detect(video).catch(() => [])
    if (stopped) return
    const digits = found[0]?.rawValue
    if (digits) {
      stop()
      onRead(digits)
      return
    }
    timer = setTimeout(look, lookEveryMs)
  }
  timer = setTimeout(look, lookEveryMs)

  return { stop }
}

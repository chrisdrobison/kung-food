import { afterEach, describe, expect, it, vi } from 'vitest'
import { barcodeFormats, chooseDetector, readPhoto, startCamera, type Detector } from './barcodeReader'

const makeReading = (rawValue: string) => [{ rawValue }]

function makeDetectorClass(formats: string[] | null, tag: string) {
  return class {
    static tag = tag
    static getSupportedFormats = formats === null ? undefined : async () => formats
    detect = async () => []
    constructor(public options: { formats: string[] }) {}
  }
}

describe('chooseDetector', () => {
  it('uses the browser’s own detector when it reads all three formats', async () => {
    const native = makeDetectorClass([...barcodeFormats, 'qr_code'], 'native')
    const ponyfill = vi.fn()

    const chosen = await chooseDetector(native, ponyfill)

    expect(chosen).toBeInstanceOf(native)
    expect((chosen as unknown as { options: { formats: string[] } }).options.formats).toEqual([...barcodeFormats])
    expect(ponyfill).not.toHaveBeenCalled()
  })

  it.each([
    ['has no detector', undefined],
    ['reads only some of the formats', makeDetectorClass(['ean_13', 'qr_code'], 'native')],
    ['cannot say which formats it reads', makeDetectorClass(null, 'native')],
  ])('uses the ponyfill when the browser %s', async (_why, native) => {
    const ponyfill = makeDetectorClass([...barcodeFormats], 'ponyfill')

    const chosen = await chooseDetector(native, async () => ponyfill)

    expect(chosen).toBeInstanceOf(ponyfill)
  })
})

describe('readPhoto', () => {
  it('gives the first number read from the picture, and none when there is none', async () => {
    vi.stubGlobal('createImageBitmap', async () => ({ close() {} }))
    const found: Detector = { detect: async () => [...makeReading('5000157024671'), ...makeReading('96385074')] }
    const empty: Detector = { detect: async () => [] }
    const file = new File(['x'], 'shelf.jpg')

    expect(await readPhoto(found, file)).toBe('5000157024671')
    expect(await readPhoto(empty, file)).toBeNull()
  })
})

describe('startCamera', () => {
  afterEach(() => {
    vi.useRealTimers()
    vi.unstubAllGlobals()
  })

  function findCameraInput() {
    const stop = vi.fn()
    const getUserMedia = vi.fn(async () => ({ getTracks: () => [{ stop }] }))
    vi.stubGlobal('navigator', { mediaDevices: { getUserMedia } })
    const video = { srcObject: null as unknown, play: vi.fn(async () => {}) } as unknown as HTMLVideoElement
    return { stop, getUserMedia, video }
  }

  it('asks for the rear camera, looks about every 200 ms, and stops at the first number', async () => {
    vi.useFakeTimers()
    const { stop, getUserMedia, video } = findCameraInput()
    const detect = vi.fn<Detector['detect']>().mockResolvedValueOnce([]).mockResolvedValueOnce([]).mockResolvedValue(makeReading('5000157024671'))
    const onRead = vi.fn()

    await startCamera({ detect }, video, onRead)
    expect(getUserMedia).toHaveBeenCalledWith({ video: { facingMode: 'environment' }, audio: false })
    expect(stop).not.toHaveBeenCalled()

    await vi.advanceTimersByTimeAsync(199)
    expect(detect).not.toHaveBeenCalled()
    await vi.advanceTimersByTimeAsync(1)
    expect(detect).toHaveBeenCalledTimes(1)
    await vi.advanceTimersByTimeAsync(200)
    expect(detect).toHaveBeenCalledTimes(2)
    expect(onRead).not.toHaveBeenCalled()
    await vi.advanceTimersByTimeAsync(200)

    expect(onRead).toHaveBeenCalledExactlyOnceWith('5000157024671')
    expect(stop).toHaveBeenCalledOnce()
    await vi.advanceTimersByTimeAsync(1000)
    expect(detect).toHaveBeenCalledTimes(3)
  })

  it('stops looking and releases the camera when asked', async () => {
    vi.useFakeTimers()
    const { stop, video } = findCameraInput()
    const detect = vi.fn<Detector['detect']>().mockResolvedValue([])

    const running = await startCamera({ detect }, video, vi.fn())
    await vi.advanceTimersByTimeAsync(200)
    running.stop()
    await vi.advanceTimersByTimeAsync(1000)

    expect(stop).toHaveBeenCalledOnce()
    expect(detect).toHaveBeenCalledTimes(1)
  })

  it('fails when the browser cannot open a camera', async () => {
    vi.stubGlobal('navigator', {})
    await expect(startCamera({ detect: async () => [] }, {} as HTMLVideoElement, vi.fn())).rejects.toThrow()

    vi.stubGlobal('navigator', { mediaDevices: { getUserMedia: async () => Promise.reject(new DOMException('no', 'NotAllowedError')) } })
    await expect(startCamera({ detect: async () => [] }, {} as HTMLVideoElement, vi.fn())).rejects.toThrow()
  })
})

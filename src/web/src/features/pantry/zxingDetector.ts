import { BarcodeDetector, prepareZXingModule } from 'barcode-detector/ponyfill'
import type { DetectorClass } from './barcodeReader'
import wasmUrl from 'zxing-wasm/reader/zxing_reader.wasm?url'

// The .wasm is an asset of this app, never fetched from a CDN, and the service worker does not precache it.
prepareZXingModule({
  overrides: { locateFile: (path: string, prefix: string) => (path.endsWith('.wasm') ? wasmUrl : prefix + path) },
  fireImmediately: false,
})

export const ZXingDetector = BarcodeDetector as unknown as DetectorClass

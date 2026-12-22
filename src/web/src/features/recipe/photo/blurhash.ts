const alphabet = '0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz#$%*+,-.:;=?@[]^_{|}~'

const decodeBase83 = (text: string) => [...text].reduce((total, char) => total * 83 + alphabet.indexOf(char), 0)

const toLinear = (value: number) => {
  const v = value / 255
  return v <= 0.04045 ? v / 12.92 : ((v + 0.055) / 1.055) ** 2.4
}

const toSrgb = (value: number) => {
  const v = Math.max(0, Math.min(1, value))
  return Math.round(v <= 0.0031308 ? v * 12.92 * 255 : (1.055 * v ** (1 / 2.4) - 0.055) * 255)
}

const computeSignedSquare = (value: number) => Math.sign(value) * value * value

/** True when the text is a well-formed blurhash of the length its first character announces. */
export function isBlurhash(hash: string | null | undefined): hash is string {
  if (!hash || hash.length < 6 || [...hash].some((c) => !alphabet.includes(c))) return false
  const size = decodeBase83(hash[0]!)
  return hash.length === 4 + 2 * ((size % 9) + 1) * (Math.floor(size / 9) + 1)
}

/** The picture a blurhash stands for as RGB bytes, `width` by `height`; the basis is the one the C# encoder uses. */
export function decodeBlurhash(hash: string, width: number, height: number): Uint8Array {
  const size = decodeBase83(hash[0]!)
  const componentsX = (size % 9) + 1
  const componentsY = Math.floor(size / 9) + 1
  const maximum = (decodeBase83(hash[1]!) + 1) / 166

  const colours: number[][] = []
  const dc = decodeBase83(hash.slice(2, 6))
  colours.push([toLinear(dc >> 16), toLinear((dc >> 8) & 255), toLinear(dc & 255)])
  for (let i = 1; i < componentsX * componentsY; i++) {
    const value = decodeBase83(hash.slice(4 + i * 2, 6 + i * 2))
    colours.push([
      computeSignedSquare((Math.floor(value / 361) - 9) / 9) * maximum,
      computeSignedSquare(((Math.floor(value / 19) % 19) - 9) / 9) * maximum,
      computeSignedSquare(((value % 19) - 9) / 9) * maximum,
    ])
  }

  const pixels = new Uint8Array(width * height * 3)
  for (let y = 0; y < height; y++) {
    for (let x = 0; x < width; x++) {
      let r = 0
      let g = 0
      let b = 0
      for (let j = 0; j < componentsY; j++) {
        for (let i = 0; i < componentsX; i++) {
          const basis = Math.cos((Math.PI * i * x) / width) * Math.cos((Math.PI * j * y) / height)
          const colour = colours[j * componentsX + i]!
          r += colour[0]! * basis
          g += colour[1]! * basis
          b += colour[2]! * basis
        }
      }
      const at = (y * width + x) * 3
      pixels[at] = toSrgb(r)
      pixels[at + 1] = toSrgb(g)
      pixels[at + 2] = toSrgb(b)
    }
  }
  return pixels
}

/** A bitmap of the pixels as a data address, so no canvas is needed. */
export function buildBitmapAddress(pixels: Uint8Array, width: number, height: number): string {
  const row = Math.ceil((width * 3) / 4) * 4
  const bytes = new Uint8Array(54 + row * height)
  const view = new DataView(bytes.buffer)
  bytes.set([0x42, 0x4d])
  view.setUint32(2, bytes.length, true)
  view.setUint32(10, 54, true)
  view.setUint32(14, 40, true)
  view.setInt32(18, width, true)
  view.setInt32(22, height, true)
  view.setUint16(26, 1, true)
  view.setUint16(28, 24, true)
  view.setUint32(34, row * height, true)
  for (let y = 0; y < height; y++) {
    for (let x = 0; x < width; x++) {
      const from = (y * width + x) * 3
      const to = 54 + (height - 1 - y) * row + x * 3
      bytes[to] = pixels[from + 2]!
      bytes[to + 1] = pixels[from + 1]!
      bytes[to + 2] = pixels[from]!
    }
  }
  let binary = ''
  for (const byte of bytes) binary += String.fromCharCode(byte)
  return `data:image/bmp;base64,${btoa(binary)}`
}

/** A small picture to paint behind a photo that has not arrived, or null when the hash is not usable. */
export function buildPlaceholderAddress(hash: string | null | undefined, width: number, height: number): string | null {
  if (!isBlurhash(hash) || width < 1 || height < 1) return null
  const w = width >= height ? 32 : Math.max(8, Math.round((32 * width) / height))
  const h = height >= width ? 32 : Math.max(8, Math.round((32 * height) / width))
  return buildBitmapAddress(decodeBlurhash(hash, w, h), w, h)
}

/** What the import box holds. */
export type ImportBoxContent =
  | { kind: 'empty' }
  | { kind: 'link'; address: string; host: string }
  | { kind: 'notAddress' }
  | { kind: 'text'; lines: number }

const withScheme = /^https?:\/\/\S*$/i
/** A domain whose last part is letters or an `xn--` name, then nothing or a port, path, query or fragment: not "2.5" or "salt.". */
const bareDomain = /^(?:[\p{L}\p{M}\p{N}-]+\.)+(?:xn--[a-z0-9-]+|\p{L}[\p{L}\p{M}]+)(?::\d+)?(?:[/?#]\S*)?$/iu

/** The host and port between the scheme and what follows; nothing when a user comes before them. */
const typedAuthority = /^https?:\/\/([^/?#\\@]*)(?![^/?#\\]*@)/i
/** A host that reads as what it is: other letters and signs can pass for these. */
const latinHost = /^[\p{Script=Latin}\p{M}\d.-]+$/u

function findHost(address: string): string | undefined {
  try {
    const read = new URL(address).hostname
    // A host beyond ASCII comes back in its xn-- form, which nobody typed.
    const typed = read.includes('xn--') ? typedAuthority.exec(address)?.[1]?.replace(/:\d*$/, '') : undefined
    const shown = typed && latinHost.test(typed) ? typed.normalize('NFC') : read
    return shown.replace(/^www\./i, '') || undefined
  } catch {
    return undefined
  }
}

/** Reads what was typed or pasted: nothing, one web address (`https://` added when it has no scheme), one that starts like an address and is none, or text. */
export function readImportBox(typed: string): ImportBoxContent {
  const only = typed.trim()
  if (only === '') return { kind: 'empty' }
  const address = withScheme.test(only) ? only : bareDomain.test(only) ? `https://${only}` : undefined
  const host = address && findHost(address)
  if (address && host) return { kind: 'link', address, host }
  if (withScheme.test(only)) return { kind: 'notAddress' }
  return { kind: 'text', lines: typed.split('\n').filter((line) => line.trim() !== '').length }
}

/** A file's size in the words shown beside its name. */
export function formatFileSize(bytes: number): string {
  if (bytes < 1024) return `${bytes} bytes`
  if (bytes < 1024 * 1024) return `${Math.round(bytes / 1024)} KB`
  return `${(bytes / (1024 * 1024)).toFixed(1)} MB`
}

/** Whether the file's name is that of a photo. */
export const isPhotoName = (fileName: string) => /\.(jpe?g|png|heic|heif|webp)$/i.test(fileName)

/** What a chosen file says about who reads it; undefined for a file no model reads. */
export function findModelNote(fileName: string): string | undefined {
  if (isPhotoName(fileName)) return 'A photo is sent to an AI model.'
  return /\.(pdf|docx)$/i.test(fileName) ? 'A scan is sent to an AI model.' : undefined
}

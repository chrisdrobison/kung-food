export const needsConnection = 'Storage needs a connection.'
export const loadFailed = 'Could not load storage.'

const KB = 1024
const MB = KB * 1024
const GB = MB * 1024

/** Binary units (1 KB is 1024 bytes). Rounded only here: up to a whole KB, to the nearest MB, to a tenth of a GB. */
export const sizeWords = (exact: number | string) => {
  const bytes = Number(exact)
  if (bytes <= 0) return 'Nothing yet'
  if (bytes < MB) {
    const kb = Math.ceil(bytes / KB)
    return kb >= 1024 ? '1 MB' : `${kb} KB`
  }
  if (bytes < GB) {
    const mb = Math.round(bytes / MB)
    return mb >= 1024 ? '1 GB' : `${mb} MB`
  }
  return `${Number((bytes / GB).toFixed(1))} GB`
}

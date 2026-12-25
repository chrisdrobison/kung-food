import { formatMoney } from '@/features/models/modelUsageText'
import { formatSize } from '@/features/storage/storageText'

export const formatCount = (value: number | string, one: string, many: string) => `${Number(value)} ${Number(value) === 1 ? one : many}`

/** Dollars with no cents when there are none: "$5", "$4.80". */
export const formatDollars = (usd: number | string) => formatMoney(usd).replace(/\.00$/, '')

export const formatUsedSize = (bytes: number | string) => (Number(bytes) <= 0 ? '0 MB' : formatSize(bytes))

/** A dollar amount as it stands in a field: "5", "4.50". */
export const formatAmountField = (usd: number | string) => Number(usd).toFixed(2).replace(/\.00$/, '')

/** A use in words, with "almost" when it is only close yet reads the same as its limit. */
export function formatUseAmount(used: number | string, limit: number | string, use: string, format: (amount: number | string) => string) {
  const words = format(used)
  return use === 'close' && words === format(limit) ? `almost ${words}` : words
}

const maximumUsd = 10_000

/** The dollars in a field, or null unless they are $0 to $10,000 in whole cents. */
export function parseAmountField(field: string) {
  const trimmed = field.trim()
  if (!/^(\d+(\.\d{0,2})?|\.\d{1,2})$/.test(trimmed)) return null
  return Number(trimmed) <= maximumUsd ? Number(trimmed) : null
}

const maximumMegabytes = 1_048_576

/** Megabytes as gigabytes in a field, to three decimals. */
export const formatGigabytesField = (megabytes: number) => String(Number((megabytes / 1024).toFixed(3)))

/** The nearest whole megabytes of the gigabytes in a field, or null when it is not a number or outside 1 to 1,048,576 MB. */
export function parseGigabytesField(field: string) {
  const trimmed = field.trim()
  if (!/^(\d+(\.\d*)?|\.\d+)$/.test(trimmed)) return null
  const megabytes = Math.round(Number(trimmed) * 1024)
  return megabytes >= 1 && megabytes <= maximumMegabytes ? megabytes : null
}

export const bytesPerMegabyte = 1_048_576

export type SharedImport = { source: 'url'; url: string; text: string } | { source: 'text'; text: string }

type Shared = { title?: string; text?: string; url?: string }

const web = /^https?:\/\/\S+$/i
const inText = /https?:\/\/\S+/i
const trailing = /[.,;:!?)\]'"]+$/

const present = (part: string | undefined) => (part?.trim() ? part.trim() : undefined)

/** What an installed-app share fills the import page with; null when it holds no address and no words. */
export function sharedImportOf(shared: Shared): SharedImport | null {
  const title = present(shared.title)
  const text = present(shared.text)
  const url = present(shared.url)

  const found = (from: string | undefined) => {
    const hit = from ? inText.exec(from)?.[0].replace(trailing, '') : undefined
    return hit && web.test(hit) ? hit : undefined
  }
  const address = url && web.test(url) ? url : (found(text) ?? found(title))

  let words = text ?? ''
  const raw = text ? inText.exec(text)?.[0] : undefined
  if (address && raw && found(text) === address) words = text!.replace(raw, '').trim()
  const first = words.split('\n')[0]?.trim()
  if (title && title !== address && title !== first) words = words ? `${title}\n\n${words}` : title

  if (address) return { source: 'url', url: address, text: words }
  return words ? { source: 'text', text: words } : null
}

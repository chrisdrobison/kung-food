export const readyWord = 'kungfood:ready'
export const pageKind = 'kungfood:page'
export const fromBrowserPath = '/recipes/import/from-browser'

/** Builds the bookmark's script, kept minimal because an installed bookmark never updates. */
function buildBookmarkScript(origin: string) {
  const o = JSON.stringify(origin)
  return (
    `(function(){var o=${o},w=window.open(o+${JSON.stringify(fromBrowserPath)},'_blank');` +
    `if(!w){alert('Allow pop-ups for this site, then press the bookmark again.');return}` +
    `window.addEventListener('message',function(e){` +
    `if(e.source===w&&e.origin===o&&e.data===${JSON.stringify(readyWord)})` +
    `w.postMessage({kind:${JSON.stringify(pageKind)},url:location.href,title:document.title,html:document.documentElement.outerHTML},o)})})()`
  )
}

/** The `javascript:` address to save as a bookmark that hands the open page to Kung Food at `origin`. */
export const buildBookmarkAddress = (origin: string) => `javascript:${encodeURIComponent(buildBookmarkScript(origin))}`

export interface SentPage {
  url: string
  title: string
  html: string
  host: string
}

interface MessageLike {
  source: unknown
  origin: string
  data: unknown
}

/** The page a message carries, or null unless it came from the window that opened this one, from the site it names. */
export function readSentPage(event: MessageLike, opener: unknown): SentPage | null {
  if (!opener || event.source !== opener) return null
  const data = event.data as Record<string, unknown> | null
  if (!data || typeof data !== 'object' || data.kind !== pageKind) return null
  const { url, title, html } = data
  if (typeof url !== 'string' || typeof title !== 'string' || typeof html !== 'string') return null
  try {
    const address = new URL(url)
    if (address.protocol !== 'http:' && address.protocol !== 'https:') return null
    if (address.origin !== event.origin) return null
    return { url, title, html, host: new URL(event.origin).host }
  } catch {
    return null
  }
}

const removed = 'style, svg, iframe, object, embed, canvas, template, input, select, textarea'

const isJsonLd = (script: Element) => (script.getAttribute('type') ?? '').split(';')[0]!.trim().toLowerCase() === 'application/ld+json'

/** The page without what is not the recipe's data or text: scripts, styles, pictures drawn in markup, inlined images and what the member typed. */
export function cleanPage(html: string): string {
  const document = new DOMParser().parseFromString(html, 'text/html')
  for (const script of document.querySelectorAll('script')) if (!isJsonLd(script)) script.remove()
  for (const element of document.querySelectorAll(removed)) element.remove()
  for (const element of document.querySelectorAll('[src], [srcset]'))
    for (const name of ['src', 'srcset']) if (/data:/i.test(element.getAttribute(name) ?? '')) element.removeAttribute(name)
  return `<!doctype html>${document.documentElement.outerHTML}`
}

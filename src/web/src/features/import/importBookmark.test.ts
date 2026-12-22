import { describe, expect, it, vi } from 'vitest'
import { buildBookmarkAddress, cleanPage, readSentPage, pageKind, readyWord } from './importBookmark'

const origin = 'https://recipes.example'
const opener = { name: 'opener' }
const page = { kind: pageKind, url: 'https://cook.example/pancakes?x=1#top', title: 'Pancakes', html: '<p>Hi</p>' }
const makeEvent = (over: { source?: unknown; origin?: string; data?: unknown } = {}) => ({
  source: opener,
  origin: 'https://cook.example',
  data: page,
  ...over,
})

describe('readSentPage', () => {
  it('takes a page from the opener, from the site it names, with its host', () => {
    expect(readSentPage(makeEvent(), opener)).toEqual({ url: page.url, title: 'Pancakes', html: '<p>Hi</p>', host: 'cook.example' })
  })

  it.each([
    ['from another window', makeEvent({ source: {} })],
    ['with no opener to check against', makeEvent({ source: null })],
    ['from another origin than its address', makeEvent({ origin: 'https://evil.example' })],
    ['with the word that asks for a page', makeEvent({ data: readyWord })],
    ['with no data', makeEvent({ data: null })],
    ['of another kind', makeEvent({ data: { ...page, kind: 'other' } })],
    ['with a title that is not text', makeEvent({ data: { ...page, title: 1 } })],
    ['with html that is not text', makeEvent({ data: { ...page, html: undefined } })],
    ['with an address that is not text', makeEvent({ data: { ...page, url: 5 } })],
    ['with an address that is not an address', makeEvent({ data: { ...page, url: 'nope' } })],
    ['with an address that is not http', makeEvent({ origin: 'null', data: { ...page, url: 'javascript:alert(1)' } })],
    ['with an address of a file', makeEvent({ origin: 'null', data: { ...page, url: 'file:///tmp/a.html' } })],
  ])('rejects a message %s', (_, message) => {
    expect(readSentPage(message, message.source === null ? null : opener)).toBeNull()
  })
})

describe('cleanPage', () => {
  const dirty = `<html><head><title>Pancakes</title><style>p{}</style>
    <script type="application/ld+json">{"@type":"Recipe","name":"Pancakes"}</script>
    <script type="application/ld+json; charset=utf-8">{"a":1}</script>
    <script>steal()</script><script type="module">x()</script></head>
    <body><svg><path/></svg><iframe src="https://x"></iframe><object></object><embed><canvas></canvas><template><p>t</p></template>
    <form><input value="secret"><select><option>o</option></select><textarea>typed</textarea></form>
    <img src="data:image/png;base64,AAAA" alt="a"><img src="https://cook.example/a.jpg" srcset="data:image/png;base64,BB 1x">
    <img srcset="https://cook.example/a.jpg 1x, https://cook.example/b.jpg 2x">
    <div class="wprm-recipe-ingredients-container"><li itemprop="recipeIngredient">2 eggs</li></div></body></html>`

  it('starts with a doctype and keeps the recipe data and text', () => {
    const cleaned = cleanPage(dirty)
    expect(cleaned.startsWith('<!doctype html>')).toBe(true)
    expect(cleaned).toContain('"name":"Pancakes"')
    expect(cleaned).toContain('{"a":1}')
    expect(cleaned).toContain('<title>Pancakes</title>')
    expect(cleaned).toContain('wprm-recipe-ingredients-container')
    expect(cleaned).toContain('itemprop="recipeIngredient"')
    expect(cleaned).toContain('https://cook.example/a.jpg 1x, https://cook.example/b.jpg 2x')
  })

  it('removes scripts that are not data, styles, drawings, frames and what the member typed', () => {
    const cleaned = cleanPage(dirty)
    for (const gone of ['steal()', 'x()', '<style', '<svg', '<iframe', '<object', '<embed', '<canvas', '<template', '<input', '<select', '<textarea', 'secret', 'typed'])
      expect(cleaned).not.toContain(gone)
  })

  it('removes inlined images and keeps the other address of the same element', () => {
    const cleaned = cleanPage(dirty)
    expect(cleaned).not.toContain('data:')
    expect(cleaned).toContain('src="https://cook.example/a.jpg"')
  })

  it('does not run anything in the page it cleans', () => {
    const ran = vi.fn()
    ;(window as unknown as { ran: () => void }).ran = ran
    cleanPage('<img src="x" onerror="ran()"><script>ran()</script>')
    expect(ran).not.toHaveBeenCalled()
  })
})

describe('the bookmark', () => {
  const address = buildBookmarkAddress(origin)
  const source = decodeURIComponent(address.slice('javascript:'.length))

  function run(opened: unknown) {
    const listeners: ((event: unknown) => void)[] = []
    const window = {
      open: vi.fn(() => opened),
      addEventListener: (_: string, listener: (event: unknown) => void) => listeners.push(listener),
    }
    const alert = vi.fn()
    const result = new Function('window', 'location', 'document', 'alert', `return ${source}`)(
      window,
      { href: 'https://cook.example/pancakes#x' },
      { title: 'Pancakes', documentElement: { outerHTML: '<html>page</html>' } },
      alert,
    )
    return { window, alert, listeners, result }
  }

  it('is a javascript address that evaluates to nothing, so the page stays', () => {
    expect(address.startsWith('javascript:')).toBe(true)
    expect(address.slice('javascript:'.length)).not.toMatch(/[ "<>{}]/)
    expect(run({ postMessage: vi.fn() }).result).toBeUndefined()
    expect(run(null).result).toBeUndefined()
  })

  it('opens the import-from-browser page of our origin in a new tab', () => {
    expect(run({ postMessage: vi.fn() }).window.open).toHaveBeenCalledWith(`${origin}/recipes/import/from-browser`, '_blank')
  })

  it('asks to allow pop-ups when no tab opened, and listens for nothing', () => {
    const { alert, listeners } = run(null)
    expect(alert).toHaveBeenCalledWith('Allow pop-ups for this site, then press the bookmark again.')
    expect(listeners).toHaveLength(0)
  })

  it('answers only our window, from our origin, asking in our word, with the page and our origin as target', () => {
    const tab = { postMessage: vi.fn() }
    const { listeners } = run(tab)
    const ask = listeners[0]!
    ask({ source: {}, origin, data: readyWord })
    ask({ source: tab, origin: 'https://evil.example', data: readyWord })
    ask({ source: tab, origin, data: 'something else' })
    expect(tab.postMessage).not.toHaveBeenCalled()

    ask({ source: tab, origin, data: readyWord })
    ask({ source: tab, origin, data: readyWord })
    expect(tab.postMessage).toHaveBeenCalledTimes(2)
    expect(tab.postMessage).toHaveBeenCalledWith(
      { kind: pageKind, url: 'https://cook.example/pancakes#x', title: 'Pancakes', html: '<html>page</html>' },
      origin,
    )
  })
})

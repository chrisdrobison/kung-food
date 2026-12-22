import type { mountRoutedApp } from './mountRoutedApp'

/** Reads an element's text with runs of white space as one space. */
export const readText = (element: Element | null | undefined) => element?.textContent?.replace(/\s+/g, ' ').trim()

/** Finds the open dialog or sheet, which is drawn at the end of the body. */
export const findDialog = () => document.body.querySelector<HTMLElement>('[role="dialog"]')

/** Reads the text of the open dialog or sheet. */
export const readDialogText = () => readText(findDialog())

/** Clicks an element the test expects to be there. */
export const clickElement = (element: Element | null | undefined) => (element as HTMLElement).click()

/** Finds the requests a mounted app sent with this method to this path, oldest first. */
export const findRequests = (app: Pick<Awaited<ReturnType<typeof mountRoutedApp>>, 'requests'>, method: string, path: string) =>
  app.requests.filter((r) => r.method === method && new URL(r.url).pathname === path)

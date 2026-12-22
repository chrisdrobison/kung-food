/** Reads an element's text with runs of white space as one space. */
export const readText = (element: Element | null | undefined) => element?.textContent?.replace(/\s+/g, ' ').trim()

/** Finds the open dialog or sheet, which is drawn at the end of the body. */
export const findDialog = () => document.body.querySelector<HTMLElement>('[role="dialog"]')

/** Makes a fraction as the API writes it. */
export const makeFraction = (numerator: number, denominator = 1) => ({ numerator, denominator })

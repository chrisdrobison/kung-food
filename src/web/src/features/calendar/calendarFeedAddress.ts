export const needsConnection = 'The calendar feed needs a connection.'

/** The address a calendar app is given: the feed's path on the server this page came from. */
export const feedAddress = (path: string, origin: string) => new URL(path, origin).href

/** The same address with the scheme calendar apps are opened with. */
export const subscribeAddress = (address: string) => address.replace(/^https?:/, 'webcal:')

/** The day the feed was turned on, as this device writes dates: "11 December 2026". */
export const sinceWords = (at: string) =>
  new Date(at).toLocaleDateString('en-GB', { day: 'numeric', month: 'long', year: 'numeric' })

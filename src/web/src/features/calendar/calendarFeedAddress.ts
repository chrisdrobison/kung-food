export const needsConnection = 'The calendar feed needs a connection.'

/** The address a calendar app is given: the feed's path on the server this page came from. */
export const buildFeedAddress = (path: string, origin: string) => new URL(path, origin).href

/** The same address with the scheme calendar apps are opened with. */
export const buildSubscribeAddress = (address: string) => address.replace(/^https?:/, 'webcal:')

const id = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i

/** The cookbook the address asks for: `cookbook` once, as an id; anything else is no filter. */
export const parseCookbookIdFromAddress = (value: unknown): string | null => (typeof value === 'string' && id.test(value) ? value.toLowerCase() : null)

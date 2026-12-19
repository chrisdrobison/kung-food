const key = 'kungfood.invitation'

// Where storage is refused, the token still lasts as long as this page.
let held: string | null = null

/** The invitation token waits in this tab's storage, out of the address, while the person signs in or joins. */
export const pendingInvitation = {
  read(): string | null {
    try {
      return sessionStorage.getItem(key) ?? held
    } catch {
      return held
    }
  },
  keep(token: string) {
    try {
      sessionStorage.setItem(key, token)
      held = null
    } catch {
      held = token
    }
  },
  forget() {
    held = null
    try {
      sessionStorage.removeItem(key)
    } catch {
      return
    }
  },
}

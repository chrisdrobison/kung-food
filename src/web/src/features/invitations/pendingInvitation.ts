/** A token waits in this tab's storage, out of the address, while the person signs in or joins. */
function createPendingToken(key: string) {
  // Where storage is refused, the token still lasts as long as this page.
  let held: string | null = null

  return {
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
}

export const pendingInvitation = createPendingToken('kungfood.invitation')

/** A sign-up invite makes an account and a household of its own; a household invitation joins one. */
export const pendingSignUpInvite = createPendingToken('kungfood.sign-up-invite')

/** The token an account is made with: the household invitation if one is pending, else the sign-up invite. */
export const getPendingAccountToken = () => pendingInvitation.read() ?? pendingSignUpInvite.read()

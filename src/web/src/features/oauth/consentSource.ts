import { answerOAuthConsent, getOAuthConsent, type OAuthConsentDetails } from '@/api'

export interface ConsentRequest {
  clientId: string
  redirectUri: string
  scope: string
  /** The query string exactly as the app sent it, without the question mark. */
  query: string
}

export async function loadConsent(request: ConsentRequest): Promise<OAuthConsentDetails> {
  return (await getOAuthConsent({ query: { clientId: request.clientId, redirectUri: request.redirectUri, scope: request.scope } })).data
}

export async function answerConsent(request: ConsentRequest, allow: boolean, householdId?: string, permissions?: string[]): Promise<void> {
  await answerOAuthConsent({ body: { query: request.query, allow, householdId, permissions } })
}

/** The answer is kept in a cookie; the server's own endpoint, not this app, then sends the member back to the app. */
export const continueAuthorization = (query: string) => window.location.assign(`/oauth/authorize?${query}`)

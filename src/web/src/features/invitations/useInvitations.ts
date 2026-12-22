import { nextTick, ref } from 'vue'
import { getFailureMessage } from '@/features/cookbook/cookbookSource'
import { toFailure } from '@/features/recipe/recipeSource'
import { type OpenInvitation, loadInvitations, makeInvitation, withdrawInvitation } from './invitationsSource'
import { buildInvitationLink } from './invitationText'

/** The household's open invitations, the link just made (kept only until the page is left), and the changes to both. */
export function useInvitations() {
  const invitations = ref<OpenInvitation[]>([])
  const link = ref<string | null>(null)
  const working = ref(false)
  const loadFailure = ref<string | null>(null)
  const problem = ref<string | null>(null)
  const announcement = ref('')

  async function announce(text: string) {
    announcement.value = ''
    await nextTick()
    announcement.value = text
  }

  async function load() {
    loadFailure.value = null
    try {
      invitations.value = await loadInvitations()
    } catch (error) {
      loadFailure.value = getFailureMessage(toFailure(error))
    }
  }

  async function run(action: () => Promise<void>) {
    if (working.value) return
    working.value = true
    problem.value = null
    try {
      await action()
    } catch (error) {
      problem.value = getFailureMessage(toFailure(error))
    } finally {
      working.value = false
    }
  }

  const make = () =>
    run(async () => {
      const made = await makeInvitation()
      link.value = buildInvitationLink(made.token, window.location.origin)
      await announce('The link is made. It is shown below.')
      await load()
    })

  const withdraw = (invitation: OpenInvitation) =>
    run(async () => {
      await withdrawInvitation(invitation.id)
      invitations.value = invitations.value.filter((i) => i.id !== invitation.id)
      await announce('The link is withdrawn.')
    })

  async function copy(field: HTMLInputElement | null) {
    if (!link.value) return
    try {
      await navigator.clipboard.writeText(link.value)
      await announce('The link was copied.')
    } catch {
      field?.select()
      await announce('The link could not be copied. It is selected: copy it yourself.')
    }
  }

  return { invitations, link, working, loadFailure, problem, announcement, load, make, withdraw, copy }
}

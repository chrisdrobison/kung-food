import { nextTick, reactive, ref } from 'vue'
import { getFailureMessage } from '@/features/cookbook/cookbookSource'
import { toFailure } from '@/features/recipe/recipeSource'
import { useErrorToast } from '@/ui/useErrorToast'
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

  let epoch = 0

  async function load() {
    const mine = epoch
    loadFailure.value = null
    try {
      const loaded = await loadInvitations()
      if (mine === epoch) invitations.value = loaded
    } catch (error) {
      if (mine === epoch) loadFailure.value = getFailureMessage(toFailure(error))
    }
  }

  /** Forgets one household's invitations and link before another's are read. */
  function reset() {
    epoch++
    invitations.value = []
    link.value = null
    loadFailure.value = null
    announcement.value = ''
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
      const mine = epoch
      const made = await makeInvitation()
      if (mine !== epoch) return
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

  return { invitations, link, working, loadFailure, problem, announcement, load, reset, make, withdraw, copy }
}

/** The invitations as the page holds them and hands them to the household's panel. */
export function useInvitationBook() {
  const invitations = useInvitations()
  useErrorToast(invitations.problem)
  return reactive(invitations)
}

export type InvitationBook = ReturnType<typeof useInvitationBook>

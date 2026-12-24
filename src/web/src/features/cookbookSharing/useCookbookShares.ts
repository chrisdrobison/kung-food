import { nextTick, ref } from 'vue'
import { getFailureMessage } from '@/features/cookbook/cookbookSource'
import { toFailure } from '@/features/recipe/recipeSource'
import { type CookbookShare, type ShareRole, changeShareRole, endShare, loadShares, makeLink } from './cookbookSharingSource'
import { formatRoleChangedNotice, buildShareLink } from './sharingText'

/** Who a cookbook is shared with, the link just made (kept only until the dialog closes), and the changes to both. */
export function useCookbookShares(cookbookId: string) {
  const shares = ref<CookbookShare[] | null>(null)
  const link = ref<string | null>(null)
  const working = ref(false)
  const loadFailure = ref<string | null>(null)
  const problem = ref<string | null>(null)
  const announcement = ref('')
  /** Goes up when a change is refused, so a control that already shows the refused choice is drawn again. */
  const refusals = ref(0)

  async function announce(text: string) {
    announcement.value = ''
    await nextTick()
    announcement.value = text
  }

  async function load() {
    loadFailure.value = null
    try {
      shares.value = await loadShares(cookbookId)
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
      await load()
      refusals.value += 1
    } finally {
      working.value = false
    }
  }

  const make = (role: ShareRole) =>
    run(async () => {
      const made = await makeLink(cookbookId, role)
      link.value = buildShareLink(made.token, window.location.origin)
      await announce('The link is made. It is shown below.')
      await load()
    })

  const end = (share: CookbookShare) =>
    run(async () => {
      await endShare(cookbookId, share.id)
      await announce(share.householdName ? `Stopped sharing with ${share.householdName}.` : 'The link is withdrawn.')
      await load()
    })

  const changeRole = (share: CookbookShare, role: ShareRole) =>
    run(async () => {
      await changeShareRole(cookbookId, share.id, role)
      await announce(formatRoleChangedNotice(share.householdName ?? '', role))
      await load()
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

  function reset() {
    link.value = null
    loadFailure.value = null
    problem.value = null
    announcement.value = ''
    shares.value = null
  }

  return { shares, link, working, loadFailure, problem, announcement, refusals, load, make, end, changeRole, copy, reset }
}

import { nextTick, ref } from 'vue'
import { getFailureMessage } from '@/features/cookbook/cookbookSource'
import { toFailure } from '@/features/recipe/recipeSource'
import { loadPublicPage, turnPublicPageOff, turnPublicPageOn } from './cookbookSharingSource'
import { buildPublicPageLink } from './sharingText'

/** A cookbook's public page: its link while it is on, and turning it on and off. */
export function usePublicPage(cookbookId: string) {
  const link = ref<string | null>(null)
  const loaded = ref(false)
  const working = ref(false)
  const problem = ref<string | null>(null)
  const announcement = ref('')

  async function announce(text: string) {
    announcement.value = ''
    await nextTick()
    announcement.value = text
  }

  async function load() {
    problem.value = null
    try {
      const path = await loadPublicPage(cookbookId)
      link.value = path ? buildPublicPageLink(path, window.location.origin) : null
      loaded.value = true
    } catch (error) {
      problem.value = getFailureMessage(toFailure(error))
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

  const turnOn = () =>
    run(async () => {
      link.value = buildPublicPageLink(await turnPublicPageOn(cookbookId), window.location.origin)
      await announce('Public page on.')
    })

  const turnOff = () =>
    run(async () => {
      await turnPublicPageOff(cookbookId)
      link.value = null
      await announce('Public page off.')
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
    loaded.value = false
    problem.value = null
    announcement.value = ''
  }

  return { link, loaded, working, problem, announcement, load, turnOn, turnOff, copy, reset }
}

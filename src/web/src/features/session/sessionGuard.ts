import { watch } from 'vue'
import type { RouteLocationNormalized, Router } from 'vue-router'
import { useSessionStore } from './useSessionStore'

const entryRoutes = ['sign-in', 'register', 'welcome']

/** The path to return to after entry: inside the app and never an entry page. */
export function getReturnTarget(route: Pick<RouteLocationNormalized, 'query'>) {
  const wanted = route.query.redirect
  if (typeof wanted !== 'string' || !/^\/(?![/\\])/.test(wanted)) return '/'
  return entryRoutes.some((name) => wanted === `/${name}` || wanted.startsWith(`/${name}?`)) ? '/' : wanted
}

/** Redirects to the not-found page at the requested address, hiding the back office. */
function buildNotFoundRedirect(to: RouteLocationNormalized) {
  return { name: 'not-found', params: { pathMatch: to.path.slice(1).split('/') }, query: to.query, hash: to.hash }
}

export function installSessionGuard(router: Router) {
  const session = useSessionStore()

  router.beforeEach(async (to) => {
    if (session.status === 'unknown' || session.status === 'unreachable') await session.load()
    const signedIn = session.status === 'signedIn'

    if (to.meta.public) return signedIn && entryRoutes.includes(String(to.name)) ? getReturnTarget(to) : true
    if (to.meta.admin && !session.isInstanceAdmin && (signedIn || session.mayWorkOffline)) return buildNotFoundRedirect(to)
    if (signedIn || session.mayWorkOffline) return true
    return { name: 'sign-in', query: to.fullPath === '/' ? {} : { redirect: to.fullPath } }
  })

  const stopWatching = watch(
    () => session.status,
    (status, before) => {
      const current = router.currentRoute.value
      if (status !== 'signedOut' || before === 'unknown' || current.meta.public || !current.matched.length) return
      const redirect = session.choseToLeave ? {} : { redirect: current.fullPath }
      void router.replace({ name: 'sign-in', query: redirect })
    },
  )

  const recheckSession = () => void session.reload()
  window.addEventListener('online', recheckSession)

  return () => {
    stopWatching()
    window.removeEventListener('online', recheckSession)
  }
}

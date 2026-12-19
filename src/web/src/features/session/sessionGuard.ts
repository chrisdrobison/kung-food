import { watch } from 'vue'
import type { RouteLocationNormalized, Router } from 'vue-router'
import { useSessionStore } from './useSessionStore'

const entryRoutes = ['sign-in', 'register']

// Only a path inside this app, and never one that leads straight back to an entry page.
export function returnTarget(route: Pick<RouteLocationNormalized, 'query'>) {
  const wanted = route.query.redirect
  if (typeof wanted !== 'string' || !/^\/(?![/\\])/.test(wanted)) return '/'
  return entryRoutes.some((name) => wanted === `/${name}` || wanted.startsWith(`/${name}?`)) ? '/' : wanted
}

// The not-found page at the address asked for, so a back office that is not there looks like any other missing page.
function notFound(to: RouteLocationNormalized) {
  return { name: 'not-found', params: { pathMatch: to.path.slice(1).split('/') }, query: to.query, hash: to.hash }
}

export function installSessionGuard(router: Router) {
  const session = useSessionStore()

  router.beforeEach(async (to) => {
    if (session.status === 'unknown' || session.status === 'unreachable') await session.load()
    const signedIn = session.status === 'signedIn'

    if (to.meta.public) return signedIn && entryRoutes.includes(String(to.name)) ? returnTarget(to) : true
    if (to.meta.admin && !session.isInstanceAdmin && (signedIn || session.mayWorkOffline)) return notFound(to)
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

  const recheck = () => void session.load()
  window.addEventListener('online', recheck)

  return () => {
    stopWatching()
    window.removeEventListener('online', recheck)
  }
}

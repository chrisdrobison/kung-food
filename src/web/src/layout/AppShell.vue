<script setup lang="ts">
import { computed, onBeforeUnmount, ref, watch } from 'vue'
import { RouterView, useRoute } from 'vue-router'
import HouseholdDeletionNotices from '@/features/household/HouseholdDeletionNotices.vue'
import SuspendedHousehold from '@/features/household/SuspendedHousehold.vue'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'
import { useCookbookActivity } from '@/features/cookbookActivity/useCookbookActivity'
import { formatNavAccessibleName, formatTabAccessibleName } from '@/features/cookbookActivity/cookbookActivityText'
import { useCookbooksAndTagsStore } from '@/features/recipe/useCookbooksAndTagsStore'
import { useShoppingCount } from '@/features/shopping/useShoppingCount'
import { onHouseholdChanged } from '@/features/household/householdChange'
import { onOfflineCleared } from '@/features/offline/offlineStore'
import { useSessionStore } from '@/features/session/useSessionStore'
import AppNavItem from '@/ui/AppNavItem.vue'
import { usePublishedHeight } from '@/ui/usePublishedHeight'
import { useAppToast } from '@/ui/useAppToast'
import AccountLink from './AccountLink.vue'
import BaoMark from './BaoMark.vue'
import SideBarCookbooks from './SideBarCookbooks.vue'
import { sideNavItems, tabNavItems } from './navItems'
import { useMediaQuery } from '@/ui/useMediaQuery'

const desktop = useMediaQuery('(min-width: 64rem)')
const main = ref<HTMLElement | null>(null)
const tabs = ref<HTMLElement | null>(null)
// What sticks above the tab bar needs its real height.
usePublishedHeight('--kf-tabs-height', tabs)
const route = useRoute()
const chrome = computed(() => !route.meta.public && !route.meta.fullscreen && !route.meta.admin)

const session = useSessionStore()
const household = useHouseholdStore()
const groups = useCookbooksAndTagsStore()
const activity = useCookbookActivity()
const shopping = useShoppingCount()
const { takeUndo } = useAppToast()
/** Skips to the page: past a navigation the page's own layout draws, when it marks where its content begins. */
const focusContent = () => (main.value?.querySelector<HTMLElement>('[data-skip-target]') ?? main.value)?.focus()
// An Undo belongs to the household and the account it was offered in.
const stopTakingUndo = [onHouseholdChanged(takeUndo), onOfflineCleared(takeUndo)]
const signedIn = computed(() => session.status === 'signedIn' || session.mayWorkOffline)
// The account page stays open, so a member can sign out or change what is theirs.
const suspended = computed(() => chrome.value && household.suspended && route.path !== '/account')
watch(() => chrome.value && signedIn.value && !household.suspended, (on) => groups.setReading(on), { immediate: true })
watch(() => chrome.value && signedIn.value && !household.suspended, (on) => activity.setReading(on), { immediate: true })
// Only the side bar shows the count, so a phone does not read the list for it.
watch(() => desktop.value && chrome.value && signedIn.value && !household.suspended, (on) => shopping.setReading(on), { immediate: true })
watch(
  () => route.path,
  (path) => {
    if (path === '/cookbooks' || path.startsWith('/cookbooks/')) void activity.refresh()
  },
)
onBeforeUnmount(() => {
  groups.setReading(false)
  activity.setReading(false)
  stopTakingUndo.forEach((stop) => stop())
})

/** The destination with what it has to say: what is new in cookbooks on Cookbooks, what is left to buy on Shopping. */
function decorateSideItem(item: (typeof sideNavItems)[number]) {
  if (item.to === '/cookbooks' && activity.total > 0)
    return { ...item, badge: activity.total, accessibleName: formatNavAccessibleName(item.label, activity.total) }
  const left = shopping.count.value
  if (item.to === '/shopping' && left > 0) return { ...item, count: left, accessibleName: `${item.label}, ${left} to buy` }
  return item
}

// The total of what is new in cookbooks shows on Cookbooks at the side, and on Recipes in the tab bar, where cookbooks sit.
const sideItems = computed(() => sideNavItems.map(decorateSideItem))
const tabItems = computed(() =>
  tabNavItems.map((item) =>
    item.to === '/recipes' ? { ...item, badge: activity.total, accessibleName: activity.total > 0 ? formatTabAccessibleName(item.label, activity.total) : undefined } : item,
  ),
)
</script>

<template>
  <div :data-shell="desktop ? 'desktop' : 'phone'" class="min-h-dvh">
    <a
      href="#main"
      class="sr-only focus:not-sr-only focus:fixed focus:top-2 focus:left-2 focus:z-50 focus:rounded-lg focus:bg-surface focus:px-4 focus:py-3"
      @click.prevent="focusContent"
    >
      Skip to content
    </a>

    <nav
      v-if="desktop && chrome"
      aria-label="Main"
      class="kf-on-bar fixed inset-y-0 left-0 z-10 flex w-58 flex-col gap-6 bg-bar px-3.5 pt-6 pb-5 pl-[max(0.875rem,env(safe-area-inset-left))] text-bar-ink"
    >
      <p class="flex items-center gap-2.5 px-2 font-heading text-[1.375rem] font-bold tracking-[-0.02em] text-white">
        <BaoMark />
        Kung Food
      </p>
      <template v-if="!household.suspended">
        <div class="flex flex-col gap-[3px]">
          <AppNavItem v-for="item in sideItems" :key="item.to" v-bind="item" layout="inline" />
        </div>
        <SideBarCookbooks class="min-h-0 flex-1 overflow-y-auto" />
      </template>
      <div v-else class="flex-1" />
      <div class="flex flex-col gap-[3px] border-t border-bar-line pt-2">
        <AppNavItem v-if="session.isInstanceAdmin" to="/admin" label="Admin" icon="lucide:shield" layout="inline" />
        <div class="grid [&_a:not([aria-current])]:text-white">
          <AccountLink layout="row" />
        </div>
      </div>
    </nav>

    <main
      id="main"
      ref="main"
      tabindex="-1"
      class="min-w-0 outline-none"
      :class="
        !chrome
          ? ''
          : desktop
            ? 'pl-58 motion-safe:transition-[padding-right] motion-safe:duration-200 xl:pr-(--kf-panel-room,0px)'
            : 'pr-[env(safe-area-inset-right)] pb-[calc(5rem+env(safe-area-inset-bottom))] pl-[env(safe-area-inset-left)]'
      "
    >
      <!-- The admin side bar is fixed over the left of the page, and an open side panel over the right. -->
      <div :class="{ 'lg:pl-58 xl:pr-(--kf-panel-room,0px)': route.meta.admin }">
        <HouseholdDeletionNotices v-if="signedIn && !route.meta.public && !route.meta.fullscreen" />
      </div>
      <SuspendedHousehold v-if="suspended" />
      <RouterView v-else />
    </main>

    <nav
      v-if="!desktop && chrome"
      ref="tabs"
      aria-label="Main"
      class="kf-on-bar fixed inset-x-0 bottom-0 z-10 grid auto-cols-fr grid-flow-col bg-bar px-[max(0.5rem,env(safe-area-inset-left))] pt-2 pb-[max(0.5rem,env(safe-area-inset-bottom))]"
    >
      <template v-if="!household.suspended">
        <AppNavItem v-for="item in tabItems" :key="item.to" v-bind="item" layout="stacked" />
      </template>
      <!-- A suspended household has no Tonight, which is where the account is reached otherwise. -->
      <AccountLink v-else layout="tab" />
    </nav>
  </div>
</template>

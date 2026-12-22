<script setup lang="ts">
import { computed, onBeforeUnmount, ref, watch } from 'vue'
import { RouterView, useRoute } from 'vue-router'
import HouseholdDeletionNotices from '@/features/household/HouseholdDeletionNotices.vue'
import SuspendedHousehold from '@/features/household/SuspendedHousehold.vue'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'
import { useCookbookActivity } from '@/features/cookbookActivity/useCookbookActivity'
import { formatNavAccessibleName, formatTabAccessibleName } from '@/features/cookbookActivity/cookbookActivityText'
import { useCookbooksAndTagsStore } from '@/features/recipe/useCookbooksAndTagsStore'
import { useSessionStore } from '@/features/session/useSessionStore'
import AppNavItem from '@/ui/AppNavItem.vue'
import AccountLink from './AccountLink.vue'
import SideBarGroups from './SideBarGroups.vue'
import { sideNavItems, tabNavItems } from './navItems'
import { useMediaQuery } from './useMediaQuery'

const desktop = useMediaQuery('(min-width: 64rem)')
const main = ref<HTMLElement | null>(null)
const route = useRoute()
const chrome = computed(() => !route.meta.public && !route.meta.fullscreen && !route.meta.admin)

const session = useSessionStore()
const household = useHouseholdStore()
const groups = useCookbooksAndTagsStore()
const activity = useCookbookActivity()
const signedIn = computed(() => session.status === 'signedIn' || session.mayWorkOffline)
// The account page stays open, so a member can sign out or change what is theirs.
const suspended = computed(() => chrome.value && household.suspended && route.path !== '/account')
watch(() => chrome.value && signedIn.value && !household.suspended, (on) => groups.setReading(on), { immediate: true })
watch(() => chrome.value && signedIn.value && !household.suspended, (on) => activity.setReading(on), { immediate: true })
watch(
  () => route.path,
  (path) => {
    if (path === '/cookbooks' || path.startsWith('/cookbooks/')) void activity.refresh()
  },
)
onBeforeUnmount(() => {
  groups.setReading(false)
  activity.setReading(false)
})

// The total of what is new in cookbooks shows on Cookbooks at the side, and on Recipes in the tab bar, where cookbooks sit.
const sideItems = computed(() =>
  sideNavItems.map((item) =>
    item.to === '/cookbooks' ? { ...item, badge: activity.total, accessibleName: activity.total > 0 ? formatNavAccessibleName(item.label, activity.total) : undefined } : item,
  ),
)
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
      @click.prevent="main?.focus()"
    >
      Skip to content
    </a>

    <nav
      v-if="desktop && chrome"
      aria-label="Main"
      class="fixed inset-y-0 left-0 z-10 flex w-60 flex-col gap-1 border-r border-line bg-sidebar p-3 pl-[max(0.75rem,env(safe-area-inset-left))]"
    >
      <p class="px-3 pt-3 pb-4 font-heading text-xl font-semibold">Kung Food</p>
      <template v-if="!household.suspended">
        <AppNavItem v-for="item in sideItems" :key="item.to" v-bind="item" layout="inline" />
        <SideBarGroups class="min-h-0 flex-1 overflow-y-auto pt-4 pb-3" />
      </template>
      <div v-else class="flex-1" />
      <div class="border-t border-line pt-1">
        <AppNavItem v-if="session.isInstanceAdmin" to="/admin" label="Admin" icon="lucide:shield" layout="inline" />
        <AccountLink layout="row" />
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
            ? 'pl-60'
            : 'pr-[env(safe-area-inset-right)] pb-[calc(5rem+env(safe-area-inset-bottom))] pl-[env(safe-area-inset-left)]'
      "
    >
      <HouseholdDeletionNotices v-if="signedIn && !route.meta.public && !route.meta.fullscreen" />
      <SuspendedHousehold v-if="suspended" />
      <RouterView v-else />
    </main>

    <nav
      v-if="!desktop && chrome"
      aria-label="Main"
      class="fixed inset-x-0 bottom-0 z-10 grid auto-cols-fr grid-flow-col gap-1 border-t border-line bg-surface px-[max(0.5rem,env(safe-area-inset-left))] pt-1 pb-[max(0.5rem,env(safe-area-inset-bottom))]"
    >
      <template v-if="!household.suspended">
        <AppNavItem v-for="item in tabItems" :key="item.to" v-bind="item" layout="stacked" />
      </template>
      <AccountLink layout="tab" />
    </nav>
  </div>
</template>

<script setup lang="ts">
import { onBeforeUnmount, ref } from 'vue'
import { RouterLink, RouterView } from 'vue-router'
import AppIcon from '@/ui/AppIcon.vue'
import AppNavItem from '@/ui/AppNavItem.vue'
import { useMediaQuery } from '@/ui/useMediaQuery'
import { usePublishedHeight } from '@/ui/usePublishedHeight'
import BaoMark from './BaoMark.vue'

// On <html>, so panels, dialogs, menus and toasts are blue too.
document.documentElement.classList.add('kf-admin')

// The phone browser's own bar takes the admin bar's colour, in the theme shown on arrival.
const themeColor = document.querySelector<HTMLMetaElement>('meta[name="theme-color"]')
const appColor = themeColor?.content ?? ''
const barColor = getComputedStyle(document.documentElement).getPropertyValue('--kf-bar').trim()
if (themeColor && barColor) themeColor.content = barColor

onBeforeUnmount(() => {
  document.documentElement.classList.remove('kf-admin')
  if (themeColor) themeColor.content = appColor
})

const desktop = useMediaQuery('(min-width: 64rem)')
const tabs = ref<HTMLElement | null>(null)
usePublishedHeight('--kf-tabs-height', tabs)

const items = [
  { to: '/admin', label: 'Overview', icon: 'lucide:gauge', exact: true },
  { to: '/admin/households', label: 'Households', icon: 'lucide:house' },
  { to: '/admin/accounts', label: 'Accounts', icon: 'lucide:users' },
  { to: '/admin/sign-ups', label: 'Sign-ups', icon: 'lucide:ticket' },
  { to: '/admin/limits', label: 'Limits', icon: 'lucide:sliders-horizontal' },
  { to: '/admin/activity', label: 'Activity', icon: 'lucide:activity' },
] as const
// Activity has no tab: it is reached from Overview, which stays current there.
const tabItems = items.slice(0, -1).map((item) => (item.to === '/admin' ? { ...item, alsoUnder: ['/admin/activity'] } : item))
const host = window.location.host
</script>

<template>
  <div class="min-h-dvh" :data-admin-shell="desktop ? 'desktop' : 'phone'">
    <nav
      v-if="desktop"
      aria-label="Admin"
      class="kf-on-bar fixed inset-y-0 left-0 z-10 flex w-58 flex-col gap-6 overflow-y-auto bg-bar px-3.5 pt-6 pb-5 pl-[max(0.875rem,env(safe-area-inset-left))] text-bar-ink"
    >
      <div class="flex items-center gap-2.5 px-2">
        <BaoMark />
        <p class="min-w-0">
          <span class="block font-heading text-[1.375rem] leading-tight font-bold tracking-[-0.02em] text-white">Admin</span>
          <span class="block truncate text-[0.8125rem] font-semibold text-bar-muted" data-admin-host>{{ host }}</span>
        </p>
      </div>
      <div class="flex flex-1 flex-col gap-[3px]">
        <AppNavItem v-for="item in items" :key="item.to" v-bind="item" layout="inline" />
      </div>
      <div class="border-t border-bar-line pt-2">
        <RouterLink to="/recipes" class="flex min-h-(--kf-target) items-center gap-3 rounded-[0.625rem] px-3 text-[0.9375rem] font-semibold text-white no-underline hover:bg-white/10">
          <AppIcon name="lucide:chevron-left" class="size-5 shrink-0" aria-hidden="true" />
          Back to Kung Food
        </RouterLink>
      </div>
    </nav>
    <header
      v-else
      class="kf-on-bar flex items-center justify-between gap-3 bg-bar py-1.5 pr-[max(1rem,env(safe-area-inset-right))] pl-[max(1rem,env(safe-area-inset-left))] text-white"
    >
      <p class="flex items-center gap-2 font-heading text-lg font-bold">
        <BaoMark class="size-6.5!" />
        Admin
      </p>
      <RouterLink to="/recipes" class="inline-flex min-h-[max(2.25rem,var(--kf-hit))] items-center text-[0.9375rem] font-semibold underline">Back to Kung Food</RouterLink>
    </header>

    <div
      tabindex="-1"
      data-skip-target
      class="min-w-0 outline-none"
      :class="
        desktop
          ? 'pl-58 motion-safe:transition-[padding-right] motion-safe:duration-200 xl:pr-(--kf-panel-room,0px)'
          : 'pr-[env(safe-area-inset-right)] pb-[calc(5rem+env(safe-area-inset-bottom))] pl-[env(safe-area-inset-left)]'
      "
    >
      <div class="p-4 lg:px-10 lg:py-8">
        <RouterView />
      </div>
    </div>

    <nav
      v-if="!desktop"
      ref="tabs"
      aria-label="Admin"
      class="kf-on-bar fixed inset-x-0 bottom-0 z-10 grid auto-cols-fr grid-flow-col bg-bar px-[max(0.25rem,env(safe-area-inset-left))] pt-2 pb-[max(0.5rem,env(safe-area-inset-bottom))] [&>a]:px-0"
    >
      <AppNavItem v-for="item in tabItems" :key="item.to" v-bind="item" layout="stacked" />
    </nav>
  </div>
</template>

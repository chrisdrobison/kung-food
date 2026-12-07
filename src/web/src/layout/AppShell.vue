<script setup lang="ts">
import { computed, ref } from 'vue'
import { RouterView, useRoute } from 'vue-router'
import AppNavItem from '@/ui/AppNavItem.vue'
import AppThemeToggle from '@/ui/AppThemeToggle.vue'
import AccountMenu from './AccountMenu.vue'
import { navItems } from './navItems'
import { useMediaQuery } from './useMediaQuery'

const desktop = useMediaQuery('(min-width: 64rem)')
const main = ref<HTMLElement | null>(null)
const route = useRoute()
const chrome = computed(() => !route.meta.public)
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
      class="fixed inset-y-0 left-0 z-10 flex w-60 flex-col gap-1 border-r border-line bg-surface p-3 pl-[max(0.75rem,env(safe-area-inset-left))]"
    >
      <p class="px-3 pt-3 pb-4 font-heading text-xl font-semibold">Kung Food</p>
      <AppNavItem v-for="item in navItems" :key="item.to" v-bind="item" layout="inline" />
      <div class="mt-auto space-y-3">
        <AccountMenu />
        <AppThemeToggle />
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
      <RouterView />
      <div v-if="!desktop && chrome" class="mx-4 mb-4 max-w-sm space-y-3">
        <AccountMenu />
        <AppThemeToggle />
      </div>
    </main>

    <nav
      v-if="!desktop && chrome"
      aria-label="Main"
      class="fixed inset-x-0 bottom-0 z-10 grid grid-cols-4 gap-1 border-t border-line bg-surface px-[max(0.5rem,env(safe-area-inset-left))] pt-1 pb-[max(0.5rem,env(safe-area-inset-bottom))]"
    >
      <AppNavItem v-for="item in navItems" :key="item.to" v-bind="item" layout="stacked" />
    </nav>
  </div>
</template>

<script setup lang="ts">
import { RouterLink, RouterView } from 'vue-router'
import AppNavItem from '@/ui/AppNavItem.vue'
</script>

<template>
  <div class="min-h-dvh">
    <header class="flex flex-wrap items-center justify-between gap-x-4 bg-accent-soft px-4 py-2 text-accent-soft-ink md:px-6">
      <p class="font-heading text-xl font-semibold">Kung Food admin</p>
      <RouterLink to="/recipes" class="inline-flex min-h-(--kf-hit) items-center font-medium underline">Back to Kung Food</RouterLink>
    </header>
    <nav aria-label="Admin" class="flex gap-1 overflow-x-auto border-b border-line px-4 py-1 *:shrink-0 md:px-6">
      <AppNavItem to="/admin" label="Overview" exact />
      <AppNavItem to="/admin/accounts" label="Accounts" />
      <AppNavItem to="/admin/households" label="Households" />
      <AppNavItem to="/admin/sign-ups" label="Sign-ups" />
      <AppNavItem to="/admin/settings" label="Settings" />
      <AppNavItem to="/admin/activity" label="Activity" />
    </nav>
    <div class="max-w-[55rem] p-4 md:p-6">
      <RouterView />
    </div>
  </div>
</template>

<script setup lang="ts">
import { RouterLink, RouterView } from 'vue-router'
import AppNavItem from '@/ui/AppNavItem.vue'
</script>

<template>
  <div class="min-h-dvh">
    <header class="kf-on-bar flex flex-wrap items-center justify-between gap-x-4 bg-bar px-4 py-2 text-white md:px-6">
      <p class="font-heading text-xl font-bold">Kung Food admin</p>
      <RouterLink to="/recipes" class="inline-flex min-h-(--kf-hit) items-center font-medium underline">Back to Kung Food</RouterLink>
    </header>
    <nav aria-label="Admin" class="kf-on-bar flex gap-1 overflow-x-auto bg-bar px-4 py-1.5 *:shrink-0 md:px-6">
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

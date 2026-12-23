<script setup lang="ts">
import { computed } from 'vue'
import { RouterLink } from 'vue-router'
import { useSessionStore } from '@/features/session/useSessionStore'
import AppAvatar from '@/ui/AppAvatar.vue'

const session = useSessionStore()
const name = computed(() => session.account?.displayName.trim() ?? '')
</script>

<template>
  <RouterLink to="/account" :aria-label="name ? `Your account, ${name}` : 'Your account'" class="flex size-11 items-center justify-center rounded-full bg-white shadow-md" data-tonight-account>
    <AppAvatar class="size-9! text-[0.9375rem]!" :name="name" />
  </RouterLink>
</template>

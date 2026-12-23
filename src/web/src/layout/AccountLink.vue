<script setup lang="ts">
import { computed } from 'vue'
import { useSessionStore } from '@/features/session/useSessionStore'
import AppAvatar from '@/ui/AppAvatar.vue'
import AppNavItem from '@/ui/AppNavItem.vue'

const props = defineProps<{ layout: 'tab' | 'row' }>()

const session = useSessionStore()
const name = computed(() => session.account?.displayName.trim() ?? '')
const accessibleName = computed(() => {
  const lead = props.layout === 'tab' ? 'You' : 'Your account'
  return name.value ? `${lead}, ${name.value}` : 'Your account'
})
</script>

<template>
  <AppNavItem
    v-if="session.account"
    to="/account"
    :label="layout === 'tab' ? 'You' : name || 'Your account'"
    :accessible-name="accessibleName"
    :layout="layout === 'tab' ? 'stacked' : 'inline'"
  >
    <template #icon><AppAvatar :name="name" :small="layout === 'tab'" /></template>
  </AppNavItem>
</template>

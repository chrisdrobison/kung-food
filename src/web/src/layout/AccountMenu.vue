<script setup lang="ts">
import { ref } from 'vue'
import { useSessionStore } from '@/features/session/useSessionStore'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'

const session = useSessionStore()
const failure = ref<string | null>(null)
const working = ref(false)

async function signOut() {
  working.value = true
  failure.value = (await session.signOut())?.message ?? null
  working.value = false
}
</script>

<template>
  <section v-if="session.account" aria-label="Account" class="space-y-2">
    <p class="px-3 text-sm text-ink-muted">
      Signed in as <span class="font-medium text-ink">{{ session.account.displayName }}</span>
    </p>
    <AppButton class="w-full" variant="quiet" label="Your account" icon="lucide:user-round" to="/account" />
    <AppAlert v-if="failure">{{ failure }}</AppAlert>
    <AppButton
      class="w-full"
      variant="secondary"
      label="Sign out"
      icon="lucide:log-out"
      :loading="working"
      @click="signOut"
    />
  </section>
</template>

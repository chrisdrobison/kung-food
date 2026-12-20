<script setup lang="ts">
import { onMounted } from 'vue'
import { useRoute } from 'vue-router'
import { pendingInvitation } from '@/features/invitations/pendingInvitation'
import AppButton from '@/ui/AppButton.vue'
import { continueWithGoogleUrl } from './googleSignIn'
import { returnTarget } from './sessionGuard'
import { useProvidersStore } from './useProvidersStore'

const providers = useProvidersStore()
const route = useRoute()
onMounted(() => providers.load())
</script>

<template>
  <div v-if="providers.google" class="space-y-4">
    <div class="flex items-center gap-3 text-ink-muted" aria-hidden="true">
      <span class="h-px flex-1 bg-line" />
      <span>or</span>
      <span class="h-px flex-1 bg-line" />
    </div>
    <form v-if="pendingInvitation.read()" method="post" action="/api/auth/google/sign-in">
      <input type="hidden" name="returnUrl" :value="returnTarget(route)" />
      <input type="hidden" name="invitation" :value="pendingInvitation.read()" />
      <AppButton class="w-full" variant="secondary" label="Continue with Google" type="submit" />
    </form>
    <AppButton v-else class="w-full" variant="secondary" label="Continue with Google" external :to="continueWithGoogleUrl(route)" />
  </div>
</template>

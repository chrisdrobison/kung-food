<script setup lang="ts">
import { computed } from 'vue'
import { useRoute } from 'vue-router'
import { getPendingAccountToken } from '@/features/invitations/pendingInvitation'
import AppButton from '@/ui/AppButton.vue'
import GoogleMark from './GoogleMark.vue'
import { buildContinueWithGoogleUrl } from './googleSignIn'
import { noteGooglePressed } from './lastSignIn'
import { getReturnTarget } from './sessionGuard'

const props = defineProps<{ filled?: boolean; off?: boolean }>()
const route = useRoute()
const variant = computed(() => (props.filled ? 'primary' : 'secondary'))
const label = 'Continue with Google'
</script>

<template>
  <AppButton v-if="off" class="w-full" :variant="variant" disabled>
    <span class="flex items-center gap-2.5"><GoogleMark :disc="filled" />{{ label }}</span>
  </AppButton>
  <form v-else-if="getPendingAccountToken()" method="post" action="/api/auth/google/sign-in" @submit="noteGooglePressed">
    <input type="hidden" name="returnUrl" :value="getReturnTarget(route)" />
    <input type="hidden" name="invitation" :value="getPendingAccountToken()" />
    <AppButton class="w-full" :variant="variant" type="submit">
      <span class="flex items-center gap-2.5"><GoogleMark :disc="filled" />{{ label }}</span>
    </AppButton>
  </form>
  <AppButton v-else class="w-full" :variant="variant" external :to="buildContinueWithGoogleUrl(route)" @click="noteGooglePressed">
    <span class="flex items-center gap-2.5"><GoogleMark :disc="filled" />{{ label }}</span>
  </AppButton>
</template>

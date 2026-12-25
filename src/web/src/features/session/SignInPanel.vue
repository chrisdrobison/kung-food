<script setup lang="ts">
import { nextTick, ref, useTemplateRef } from 'vue'
import PanelFoot from '@/features/account/PanelFoot.vue'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import GoogleSignInRows from './GoogleSignInRows.vue'
import PasswordForm from './PasswordForm.vue'
import PasswordRow from './PasswordRow.vue'
import { formatPasskeyCount } from './signInWays'
import { useSignInMethodsStore } from './useSignInMethodsStore'

defineProps<{ blocked: boolean }>()

const methods = useSignInMethodsStore()
const form = ref<'set' | 'change' | null>(null)
const root = useTemplateRef<HTMLElement>('root')

async function closeForm() {
  const mode = form.value
  form.value = null
  await nextTick()
  root.value?.querySelector<HTMLElement>(`[data-password-${mode}], [data-password-change]`)?.focus()
}
</script>

<template>
  <div ref="root" data-sign-in-panel>
    <PasswordForm v-if="form" :mode="form" :blocked="blocked" @close="closeForm" />
    <template v-else>
      <div v-if="methods.failed" class="space-y-3">
        <AppAlert tone="caution">Could not load your sign-in methods. Check your connection and try again.</AppAlert>
        <AppButton variant="secondary" label="Try again" data-sign-in-retry @click="methods.load()" />
      </div>
      <p v-else-if="!methods.methods" class="text-ink-muted">Loading…</p>
      <ul v-else class="divide-y divide-line border-y border-line">
        <li class="flex min-h-[3.375rem] items-center justify-between gap-3 py-2" data-passkeys>
          <span class="font-semibold">Passkeys</span>
          <span class="text-ink-muted">{{ formatPasskeyCount(Number(methods.methods.passkeys)) }}</span>
        </li>
        <PasswordRow :blocked="blocked" @edit="form = $event" />
        <GoogleSignInRows :blocked="blocked" />
      </ul>
      <PanelFoot />
    </template>
  </div>
</template>

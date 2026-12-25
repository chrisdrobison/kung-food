<script setup lang="ts">
import { computed, onMounted, ref, useTemplateRef } from 'vue'
import PanelFoot from '@/features/account/PanelFoot.vue'
import AppButton from '@/ui/AppButton.vue'
import AppCheckboxGroup, { type CheckboxOption } from '@/ui/AppCheckboxGroup.vue'
import AppField from '@/ui/AppField.vue'
import AppSelect from '@/ui/AppSelect.vue'
import { defaultLifetime, lifetimeLabel, lifetimes, permissionLabel, readPermission, tokenPermissions } from './connectClaudeText'
import type { AccessTokens } from './useAccessTokens'

const props = defineProps<{ tokens: AccessTokens; online: boolean }>()

const emit = defineEmits<{ made: []; cancel: [] }>()

const root = useTemplateRef<HTMLElement>('root')
const name = ref('')
const nameError = ref<string>()
const lifetime = ref(defaultLifetime)
const chosen = ref<string[]>([readPermission])
const permissions = computed(() => chosen.value.filter((value) => value !== readPermission))
const permissionOptions: CheckboxOption[] = tokenPermissions.map((permission) => ({
  label: permission.label,
  value: permission.value,
  description: permission.allows,
  fixed: permission.value === readPermission,
  attrs: permission.hook ? { [permission.hook]: '' } : undefined,
}))

const focusName = () => root.value?.querySelector<HTMLElement>('[data-mcp-name]')?.focus()

onMounted(() => {
  props.tokens.clearProblems()
  focusName()
})

async function make() {
  nameError.value = name.value.trim() ? undefined : 'Enter a name for the token.'
  if (nameError.value) return focusName()
  if (!props.online) return
  if (await props.tokens.make(name.value.trim(), permissions.value, lifetime.value)) emit('made')
}
</script>

<template>
  <div ref="root">
    <h3 class="mb-3 text-[1.0625rem] font-bold">Make a token</h3>
    <form id="mcp-make-form" class="space-y-4" novalidate data-mcp-make @submit.prevent="make" @keydown.esc.prevent.stop="emit('cancel')">
      <AppField v-model="name" label="Name" autocomplete="off" :error="nameError" :disabled="!online" :input-attrs="{ 'data-mcp-name': '', maxlength: '60' }" />
      <AppCheckboxGroup v-model="chosen" :label="permissionLabel" :options="permissionOptions" :disabled="!online" data-mcp-permission />
      <AppSelect v-model="lifetime" :label="lifetimeLabel" :options="lifetimes" :disabled="!online" data-mcp-lifetime />
    </form>
    <p v-if="!online" class="mt-3 text-ink-muted" data-mcp-offline>Access tokens need a connection.</p>
    <PanelFoot>
      <AppButton variant="secondary" label="Cancel" :disabled="tokens.working" data-mcp-make-cancel @click="emit('cancel')" />
      <AppButton class="flex-1" type="submit" form="mcp-make-form" label="Make a token" :disabled="!online" :loading="tokens.working" data-mcp-make-button />
    </PanelFoot>
  </div>
</template>

<script setup lang="ts">
import { nextTick, ref, useTemplateRef } from 'vue'
import { ApiProblem, type EaterDetail } from '@/api'
import PanelFoot from '@/features/account/PanelFoot.vue'
import { usePanelFoot } from '@/features/account/panelFoot'
import { toFailure } from '@/features/recipe/recipeSource'
import AppButton from '@/ui/AppButton.vue'
import AppField from '@/ui/AppField.vue'
import { useAppToast } from '@/ui/useAppToast'
import { getNameRefusal, needsConnection } from './eaterNames'
import { addPerson } from './eatersSource'
import type { Roster } from './useEaters'

const props = defineProps<{ roster: Roster; blocked: boolean }>()

const emit = defineEmits<{ added: [eater: EaterDetail] }>()

const toast = useAppToast()
const { close } = usePanelFoot()
const root = useTemplateRef<HTMLElement>('root')
const name = ref('')
const error = ref<string>()
const working = ref(false)

async function focusName() {
  await nextTick()
  root.value?.querySelector<HTMLInputElement>('[data-eater-add-name]')?.focus()
}

async function add() {
  if (working.value || props.blocked) return
  error.value = getNameRefusal(name.value) ?? undefined
  if (error.value) return focusName()
  working.value = true
  const epoch = props.roster.epoch
  try {
    const saved = await addPerson(name.value.trim())
    if (epoch !== props.roster.epoch) return
    props.roster.put(saved)
    emit('added', saved)
  } catch (failure) {
    const { message } = toFailure(failure)
    if (failure instanceof ApiProblem && failure.status === 400) error.value = message
    else toast.fail(message, 'Could not change who eats here')
    await focusName()
  } finally {
    working.value = false
  }
}
</script>

<template>
  <div ref="root" class="space-y-3">
    <form id="add-person-form" novalidate @submit.prevent="add">
      <AppField v-model="name" label="Name" autocomplete="off" :error="error" :disabled="blocked" :input-attrs="{ 'data-eater-add-name': '' }" @update:model-value="error = undefined" />
    </form>
    <p class="text-ink-muted">For someone who does not sign in, such as a child.</p>
    <p v-if="blocked" class="text-ink-muted" data-eaters-offline>{{ needsConnection }}</p>
    <PanelFoot>
      <AppButton variant="secondary" label="Cancel" data-eater-add-cancel @click="close" />
      <AppButton class="flex-1" type="submit" form="add-person-form" label="Add" :disabled="blocked" :loading="working" data-eater-add />
    </PanelFoot>
  </div>
</template>

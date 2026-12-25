<script setup lang="ts">
import { computed, nextTick, ref } from 'vue'
import { ApiProblem } from '@/api'
import PanelFoot from '@/features/account/PanelFoot.vue'
import { usePanelFoot } from '@/features/account/panelFoot'
import { toFailure } from '@/features/recipe/recipeSource'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import { useAppToast } from '@/ui/useAppToast'
import { needsConnection as foodsNeedConnection } from './eaterFoodsSource'
import { getNameRefusal, needsConnection } from './eaterNames'
import NameField from './NameField.vue'
import PersonFoods from './PersonFoods.vue'
import type { Roster } from './useEaters'
import type { PersonChanges } from './usePersonChanges'

const props = defineProps<{ id: string; roster: Roster; changes: PersonChanges; blocked: boolean; focusFood?: boolean }>()

const emit = defineEmits<{ announce: [words: string] }>()

const toast = useAppToast()
const { close } = usePanelFoot()
const eater = computed(() => props.roster.eaters?.find((person) => person.id === props.id))
const asking = ref(false)
const working = ref(false)
const failureTitle = 'Could not change who eats here'

async function rename(name: string) {
  const before = eater.value?.name
  try {
    if (await props.changes.rename(props.id, name)) emit('announce', `${before} is now ${name}.`)
    return null
  } catch (error) {
    const { message } = toFailure(error)
    if (error instanceof ApiProblem && error.status === 400) return message
    toast.fail(message, failureTitle)
    return false
  }
}

async function remove() {
  const name = eater.value?.name
  if (!name || working.value) return
  working.value = true
  try {
    await props.changes.remove(props.id, async () => {
      asking.value = false
      emit('announce', `${name} was removed.`)
      await nextTick()
    })
  } catch (error) {
    toast.fail(toFailure(error).message, failureTitle)
  } finally {
    working.value = false
    asking.value = false
  }
}
</script>

<template>
  <div v-if="eater" class="space-y-4">
    <NameField
      v-if="!eater.hasLogin"
      label="Name"
      :value="eater.name"
      :disabled="blocked"
      :input-attrs="{ 'data-eater-name-input': '' }"
      :refuse="getNameRefusal"
      :save="rename"
    />
    <p v-if="blocked" class="text-ink-muted" data-eaters-offline>{{ eater.hasLogin ? foodsNeedConnection : needsConnection }}</p>
    <PersonFoods :eater="eater" :changes="changes" :blocked="blocked" :focus-search="focusFood" />

    <PanelFoot>
      <AppButton v-if="!eater.hasLogin" variant="quiet" class="text-tone-bad-ink" label="Remove" :disabled="blocked" data-eater-remove @click="asking = true" />
      <AppButton class="flex-1" label="Done" data-panel-done @click="close" />
    </PanelFoot>

    <AppDialog v-model:open="asking" :title="`Remove ${eater.name}?`">
      <p data-eater-remove-confirm>The foods {{ eater.name }} does not eat are deleted and past verdicts stop counting. This cannot be undone.</p>
      <template #actions>
        <AppButton variant="secondary" label="Cancel" :disabled="working" data-eater-remove-cancel @click="asking = false" />
        <AppButton variant="danger" label="Remove" :aria-label="`Remove ${eater.name} for good`" :loading="working" data-eater-remove-yes @click="remove" />
      </template>
    </AppDialog>
  </div>
</template>

<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { ApiProblem } from '@/api'
import { failureOf } from '@/features/recipe/recipeSource'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import AppField from '@/ui/AppField.vue'
import AppTextarea from '@/ui/AppTextarea.vue'
import {
  type CookbookSummary,
  DESCRIPTION_MAX_LENGTH,
  NAME_MAX_LENGTH,
  createCookbookOf,
  failureMessage,
  updateCookbookOf,
} from './cookbookSource'

const props = defineProps<{ cookbook?: { id: string; name: string; description: string | null } }>()
const open = defineModel<boolean>('open', { default: false })
const emit = defineEmits<{ saved: [cookbook: CookbookSummary] }>()

const name = ref('')
const description = ref('')
const nameError = ref<string | undefined>()
const descriptionError = ref<string | undefined>()
const problem = ref<string | null>(null)
const working = ref(false)

const editing = computed(() => !!props.cookbook)

watch(open, (now) => {
  if (!now) return
  name.value = props.cookbook?.name ?? ''
  description.value = props.cookbook?.description ?? ''
  nameError.value = descriptionError.value = undefined
  problem.value = null
})

const tidy = (text: string) => text.trim().replace(/\s+/g, ' ')

async function save() {
  if (working.value) return
  nameError.value = descriptionError.value = undefined
  problem.value = null
  const cleaned = tidy(name.value)
  if (!cleaned) {
    nameError.value = 'Give the cookbook a name.'
    return
  }
  if (cleaned.length > NAME_MAX_LENGTH) {
    nameError.value = `A cookbook's name is at most ${NAME_MAX_LENGTH} characters.`
    return
  }
  if (description.value.trim().length > DESCRIPTION_MAX_LENGTH) {
    descriptionError.value = `A cookbook's description is at most ${DESCRIPTION_MAX_LENGTH} characters.`
    return
  }

  working.value = true
  try {
    const saved = props.cookbook
      ? await updateCookbookOf(props.cookbook.id, cleaned, description.value)
      : await createCookbookOf(cleaned, description.value)
    open.value = false
    emit('saved', saved)
  } catch (error) {
    const type = error instanceof ApiProblem ? (error.type?.split(':').pop() ?? '') : ''
    const message = failureMessage(failureOf(error))
    if (type === 'cookbook-name-invalid' || type === 'cookbook-name-taken') nameError.value = message
    else if (type === 'cookbook-description-too-long') descriptionError.value = message
    else problem.value = message
  } finally {
    working.value = false
  }
}
</script>

<template>
  <AppDialog v-model:open="open" :title="editing ? 'Edit cookbook' : 'New cookbook'">
    <div class="space-y-4" data-cookbook-form>
      <AppField
        v-model="name"
        label="Name"
        name="cookbook-name"
        autocomplete="off"
        :error="nameError"
        @keydown.enter.prevent="save"
      />
      <AppTextarea
        v-model="description"
        label="Description (optional)"
        name="cookbook-description"
        :rows="3"
        :error="descriptionError"
      />
      <AppAlert v-if="problem">{{ problem }}</AppAlert>
    </div>
    <template #actions>
      <AppButton variant="secondary" label="Cancel" :disabled="working" @click="open = false" />
      <AppButton :label="editing ? 'Save cookbook' : 'Create cookbook'" :loading="working" @click="save" />
    </template>
  </AppDialog>
</template>

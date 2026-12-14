<script setup lang="ts">
import { computed, nextTick, ref, watch } from 'vue'
import { ApiProblem } from '@/api'
import { useOnline } from '@/features/export/useOnline'
import { failureOf } from '@/features/recipe/recipeSource'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppField from '@/ui/AppField.vue'
import AppSelect from '@/ui/AppSelect.vue'
import { householdNameRefusal, maxHouseholdNameLength, needsConnectionToRename } from './householdNames'
import { renameCurrentHousehold } from './householdSource'
import type { HouseholdView } from './useHousehold'

const props = defineProps<{ view: HouseholdView; offline?: boolean }>()

const online = useOnline()
const root = ref<HTMLElement | null>(null)
const editing = ref(false)
const name = ref('')
const nameError = ref<string | undefined>()
const problem = ref<string | null>(null)
const working = ref(false)
const announcement = ref('')

const isOwner = computed(() => props.view.household?.role === 'Owner')
const blocked = computed(() => !!props.offline || !online.value)

const options = computed(() => props.view.households.map((h) => ({ label: h.name, value: h.id })))

watch(
  () => props.view.household?.id,
  (next, previous) => {
    if (previous && next !== previous) {
      editing.value = false
      nameError.value = undefined
      problem.value = null
      if (props.view.household) announcement.value = `You are now in ${props.view.household.name}.`
    }
  },
)

async function choose(id: string) {
  await props.view.choose(id)
}

const focus = async (selector: string) => {
  await nextTick()
  root.value?.querySelector<HTMLElement>(selector)?.focus()
}

function start() {
  name.value = props.view.household?.name ?? ''
  nameError.value = undefined
  problem.value = null
  editing.value = true
  void focus('[data-household-name-input]')
}

function stop() {
  editing.value = false
  nameError.value = undefined
  void focus('[data-household-rename]')
}

async function save() {
  if (working.value || blocked.value) return
  const clean = name.value.trim()
  nameError.value = householdNameRefusal(clean) ?? undefined
  if (nameError.value) return focus('[data-household-name-input]')
  if (clean === props.view.household?.name) return stop()
  working.value = true
  problem.value = null
  try {
    props.view.put(await renameCurrentHousehold(clean))
    announcement.value = `The household is now ${clean}.`
    stop()
  } catch (error) {
    const failure = failureOf(error)
    if (error instanceof ApiProblem && error.status === 400) {
      nameError.value = failure.message
      await focus('[data-household-name-input]')
    } else {
      problem.value = failure.message
      if (error instanceof ApiProblem && (error.status === 403 || error.status === 404)) await props.view.load()
    }
  } finally {
    working.value = false
  }
}
</script>

<template>
  <section ref="root" aria-labelledby="household" class="rounded-lg border border-line bg-surface p-4 sm:p-6" data-household>
    <h2 id="household" class="text-lg font-semibold">Your household</h2>
    <p class="sr-only" role="status" aria-live="polite" data-household-announcement>{{ announcement }}</p>

    <AppAlert v-if="view.failure" tone="caution" class="mt-4" data-household-load-failed>{{ view.failure }}</AppAlert>
    <p v-else-if="!view.household" class="mt-4 text-ink-muted">Loading…</p>
    <template v-else>
      <form v-if="editing" class="mt-4 space-y-3" novalidate @submit.prevent="save" @keydown.esc.prevent="stop">
        <AppField
          v-model="name"
          label="Household name"
          name="household-name"
          autocomplete="off"
          :hint="`Up to ${maxHouseholdNameLength} characters`"
          :error="nameError"
          :input-attrs="{ 'data-household-name-input': '' }"
          @update:model-value="nameError = undefined"
        />
        <div class="flex flex-wrap gap-2">
          <AppButton type="submit" label="Save" :loading="working" :disabled="blocked" data-household-save />
          <AppButton variant="secondary" label="Cancel" :disabled="working" data-household-cancel @click="stop" />
        </div>
      </form>
      <div v-else class="mt-2 flex flex-wrap items-center justify-between gap-x-3 gap-y-1">
        <span class="min-w-0 break-words font-medium" data-household-name>{{ view.household.name }}</span>
        <AppButton
          v-if="isOwner"
          variant="quiet"
          label="Rename"
          aria-label="Rename the household"
          :disabled="blocked"
          data-household-rename
          @click="start"
        />
      </div>
      <AppSelect
        v-if="options.length > 1"
        class="mt-4"
        label="Switch household"
        name="household"
        :model-value="view.household.id"
        :options="options"
        data-household-choose
        @update:model-value="choose"
      />
      <p v-if="isOwner && blocked" class="mt-2 text-ink-muted" data-household-offline>{{ needsConnectionToRename }}</p>
    </template>

    <AppAlert v-if="problem" tone="caution" title="Could not rename the household" class="mt-4" data-household-problem>{{ problem }}</AppAlert>
  </section>
</template>

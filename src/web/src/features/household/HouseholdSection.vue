<script setup lang="ts">
import { computed, nextTick, ref, watch } from 'vue'
import { ApiProblem } from '@/api'
import { useOnline } from '@/features/export/useOnline'
import { failureOf } from '@/features/recipe/recipeSource'
import AccountNameForm from '@/features/account/AccountNameForm.vue'
import AccountRow from '@/features/account/AccountRow.vue'
import AccountRows from '@/features/account/AccountRows.vue'
import AccountSection from '@/features/account/AccountSection.vue'
import { formKey, useOpenForm } from '@/features/account/openForm'
import AppAlert from '@/ui/AppAlert.vue'
import AppIconButton from '@/ui/AppIconButton.vue'
import AppSelect from '@/ui/AppSelect.vue'
import HouseholdMembers from './HouseholdMembers.vue'
import { suspendedSentence } from './householdSuspended'
import { householdNameRefusal, needsConnectionToChange } from './householdNames'
import { renameCurrentHousehold } from './householdSource'
import type { HouseholdView } from './useHousehold'

const props = defineProps<{ view: HouseholdView; offline?: boolean }>()

const online = useOnline()
const openForm = useOpenForm()
const root = ref<HTMLElement | null>(null)
const name = ref('')
const nameError = ref<string | undefined>()
const problem = ref<string | null>(null)
const working = ref(false)
const announcement = ref('')

const isOwner = computed(() => props.view.household?.role === 'Owner')
const blocked = computed(() => !!props.offline || !online.value)
const editing = computed(() => openForm.value === formKey.household)

const options = computed(() =>
  props.view.households.map((h) => ({ label: h.suspended ? `${h.name}: ${suspendedSentence}` : h.name, value: h.id, disabled: h.suspended })),
)

watch(
  () => props.view.household?.id,
  (next, previous) => {
    if (previous && next !== previous) {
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
  openForm.value = formKey.household
  void focus('[data-household-name-input]')
}

function stop() {
  if (editing.value) openForm.value = null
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
  <AccountSection id="household" title="Household" data-household>
    <div ref="root">
      <p class="sr-only" role="status" aria-live="polite" data-household-announcement>{{ announcement }}</p>

      <AppAlert v-if="view.failure" tone="caution" data-household-load-failed>{{ view.failure }}</AppAlert>
      <p v-else-if="!view.household" class="py-2 text-ink-muted">Loading…</p>
      <template v-else>
        <AccountRows>
          <li v-if="editing">
            <AccountNameForm
              v-model="name"
              label="Household name"
              submit-label="Save"
              :error="nameError"
              :working="working"
              :disabled="blocked"
              :input-attrs="{ 'data-household-name-input': '' }"
              :submit-attrs="{ 'data-household-save': '' }"
              :cancel-attrs="{ 'data-household-cancel': '' }"
              @update:model-value="nameError = undefined"
              @submit="save"
              @cancel="stop"
            />
          </li>
          <AccountRow v-else name="Name">
            <span data-household-name>{{ view.household.name }}</span>
            <template v-if="isOwner" #action>
              <AppIconButton icon="lucide:pencil" label="Rename the household" :disabled="blocked" data-household-rename @click="start" />
            </template>
          </AccountRow>
          <AccountRow v-if="options.length > 1" name="Switch household">
            <AppSelect
              class="max-w-64"
              label="Switch household"
              hide-label
              name="household"
              :model-value="view.household.id"
              :options="options"
              data-household-choose
              @update:model-value="choose"
            />
          </AccountRow>
        </AccountRows>
        <p v-if="isOwner && blocked" class="mt-2 text-sm text-ink-muted" data-household-offline>{{ needsConnectionToChange }}</p>
        <HouseholdMembers :view="view" :offline="offline" />
      </template>

      <AppAlert v-if="problem" tone="caution" title="Could not rename the household" class="mt-3" data-household-problem>{{ problem }}</AppAlert>
    </div>
  </AccountSection>
</template>

<script setup lang="ts">
import { computed, nextTick, ref } from 'vue'
import { ApiProblem, type EaterDetail } from '@/api'
import AccountNameForm from '@/features/account/AccountNameForm.vue'
import AccountRow from '@/features/account/AccountRow.vue'
import AccountRows from '@/features/account/AccountRows.vue'
import AccountSection from '@/features/account/AccountSection.vue'
import { formKey, useOpenForm } from '@/features/account/openForm'
import { useOnline } from '@/features/export/useOnline'
import { toFailure } from '@/features/recipe/recipeSource'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppChip from '@/ui/AppChip.vue'
import AppDialog from '@/ui/AppDialog.vue'
import AppIconButton from '@/ui/AppIconButton.vue'
import AppMenu, { type MenuItem } from '@/ui/AppMenu.vue'
import { useErrorToast } from '@/ui/useErrorToast'
import EaterFoodsDialog from './EaterFoodsDialog.vue'
import { getNameRefusal, needsConnection } from './eaterNames'
import { addPerson, removePerson, renamePerson } from './eatersSource'
import { summariseFoods } from './foodsSummary'
import type { Roster } from './useEaters'

const props = defineProps<{ roster: Roster; offline?: boolean }>()

const online = useOnline()
const openForm = useOpenForm()
const root = ref<HTMLElement | null>(null)
const newName = ref('')
const addError = ref<string | undefined>()
const renameName = ref('')
const renameError = ref<string | undefined>()
const removing = ref<EaterDetail | null>(null)
const removeOpen = ref(false)
const foodsFor = ref<string | null>(null)
const foodsOpen = ref(false)
const foodsFailure = ref<{ name: string; message: string } | null>(null)
useErrorToast(
  () => foodsFailure.value?.message,
  () => `Could not change the foods ${foodsFailure.value?.name} does not eat`,
)
const working = ref(false)
const adding = ref(false)
const problem = ref<string | null>(null)
useErrorToast(problem, 'Could not change who eats here')
const announcement = ref('')

const isBlocked = () => !!props.offline || !online.value
const addOpen = computed(() => openForm.value === formKey.addEater)
const renaming = computed(() => props.roster.eaters?.find((e) => openForm.value === formKey.renameEater(e.id)) ?? null)
const foodsOf = computed(() => props.roster.eaters?.find((e) => e.id === foodsFor.value) ?? null)

const focus = async (selector: string) => {
  await nextTick()
  root.value?.querySelector<HTMLElement>(selector)?.focus()
}

const buildEaterMenuSelector = (id: string) => `[data-eater][data-eater-id="${id}"] [data-eater-menu]`

async function handleRefusal(error: unknown) {
  problem.value = toFailure(error).message
  if (error instanceof ApiProblem && error.status === 404) await props.roster.load()
}

function startAdd() {
  problem.value = null
  addError.value = undefined
  newName.value = ''
  openForm.value = formKey.addEater
  void focus('[data-eater-add-name]')
}

function stopAdd() {
  if (addOpen.value) openForm.value = null
  addError.value = undefined
  void focus('[data-eater-add-open]')
}

async function add() {
  if (working.value || isBlocked()) return
  problem.value = null
  addError.value = getNameRefusal(newName.value) ?? undefined
  if (addError.value) return focus('[data-eater-add-name]')
  working.value = adding.value = true
  try {
    const saved = await addPerson(newName.value.trim())
    props.roster.put(saved)
    newName.value = ''
    announcement.value = `${saved.name} was added.`
  } catch (error) {
    await handleRefusal(error)
  } finally {
    working.value = adding.value = false
  }
  await focus('[data-eater-add-name]')
}

function startRename(eater: EaterDetail) {
  problem.value = null
  openForm.value = formKey.renameEater(eater.id)
  renameName.value = eater.name
  renameError.value = undefined
  void focus('[data-eater-rename-name]')
}

function stopRename() {
  const id = renaming.value?.id
  if (id && openForm.value === formKey.renameEater(id)) openForm.value = null
  renameError.value = undefined
  if (id) void focus(buildEaterMenuSelector(id))
}

async function saveRename(eater: EaterDetail) {
  if (working.value) return
  const name = renameName.value.trim()
  renameError.value = getNameRefusal(name) ?? undefined
  if (renameError.value) return focus('[data-eater-rename-name]')
  if (name === eater.name) return stopRename()
  working.value = true
  problem.value = null
  try {
    props.roster.put(await renamePerson(eater, name))
    announcement.value = `${eater.name} is now ${name}.`
    stopRename()
  } catch (error) {
    await handleRefusal(error)
  } finally {
    working.value = false
  }
}

function askRemove(eater: EaterDetail) {
  problem.value = null
  removing.value = eater
  removeOpen.value = true
}

async function confirmRemove() {
  const eater = removing.value
  if (!eater || working.value) return
  working.value = true
  try {
    await removePerson(eater.id)
    props.roster.drop(eater.id)
    announcement.value = `${eater.name} was removed.`
  } catch (error) {
    await handleRefusal(error)
  } finally {
    working.value = false
    removeOpen.value = false
  }
  await focus('[data-eater-add-open]')
}

function buildEaterMenu(eater: EaterDetail): MenuItem[] {
  const foods: MenuItem = {
    label: `Foods ${eater.name} does not eat`,
    data: { 'data-eater-foods': '' },
    onSelect: () => {
      foodsFailure.value = null
      foodsFor.value = eater.id
      foodsOpen.value = true
    },
  }
  if (eater.hasLogin) return [foods]
  return [
    foods,
    { label: 'Rename', disabled: isBlocked() || working.value, data: { 'data-eater-rename': '' }, onSelect: () => startRename(eater) },
    { label: 'Remove', danger: true, disabled: isBlocked() || working.value, data: { 'data-eater-remove': '' }, onSelect: () => askRemove(eater) },
  ]
}
</script>

<template>
  <AccountSection
    id="eaters"
    title="People who eat here"
    info-label="About people who eat here"
    :info-attrs="{ 'data-eaters-about': '' }"
    data-eaters
  >
    <template #info>
      <p>Tell Kung Food who you cook for, so it can warn you about their allergies and suggest meals they like.</p>
      <p>Add anyone who does not sign in, such as a child. People who sign in are listed already. Then open the … menu beside a name to note allergies and foods that person does not eat.</p>
      <p>Recipes with those foods show a warning, and Suggest meals on the Plan page leaves them out when that person is eating. After you cook a recipe, note who liked it, and Suggest meals picks it more often.</p>
    </template>
    <div ref="root">
      <p class="sr-only" role="status" aria-live="polite" data-eaters-announcement>{{ announcement }}</p>

      <AppAlert v-if="roster.failure" tone="caution" data-eaters-load-failed>{{ roster.failure }}</AppAlert>
      <p v-else-if="!roster.eaters" class="py-2 text-ink-muted">Loading…</p>
      <template v-else>
        <AccountRows>
          <template v-for="eater in roster.eaters" :key="eater.id">
            <li v-if="renaming?.id === eater.id" data-eater :data-eater-id="eater.id" :data-has-login="eater.hasLogin">
              <AccountNameForm
                v-model="renameName"
                :label="`New name for ${eater.name}`"
                submit-label="Save"
                :error="renameError"
                :working="working"
                :disabled="isBlocked()"
                :input-attrs="{ 'data-eater-rename-name': '' }"
                :submit-attrs="{ 'data-eater-rename-save': '', 'aria-label': `Save the new name for ${eater.name}` }"
                :cancel-attrs="{ 'data-eater-rename-cancel': '', 'aria-label': `Cancel renaming ${eater.name}` }"
                @update:model-value="renameError = undefined"
                @submit="saveRename(eater)"
                @cancel="stopRename"
              />
            </li>
            <AccountRow v-else data-eater :data-eater-id="eater.id" :data-has-login="eater.hasLogin">
              <template #name>
                <span class="flex flex-wrap items-center gap-x-2 gap-y-1">
                  <span data-eater-name>{{ eater.name }}</span>
                  <AppChip v-if="eater.hasLogin" label="Signs in" />
                </span>
              </template>
              <span data-eater-foods-summary>{{ summariseFoods(eater.foods) }}</span>
              <template #action>
                <AppMenu :label="`More for ${eater.name}`" :items="buildEaterMenu(eater)">
                  <template #trigger>
                    <AppIconButton icon="lucide:ellipsis" :label="`More for ${eater.name}`" data-eater-menu />
                  </template>
                </AppMenu>
              </template>
            </AccountRow>
          </template>
        </AccountRows>

        <AccountNameForm
          v-if="addOpen"
          v-model="newName"
          label="Add someone"
          submit-label="Add"
          :error="addError"
          :working="adding"
          :disabled="isBlocked()"
          :input-attrs="{ 'data-eater-add-name': '' }"
          :submit-attrs="{ 'data-eater-add': '' }"
          :cancel-attrs="{ 'data-eater-add-cancel': '' }"
          @update:model-value="addError = undefined"
          @submit="add"
          @cancel="stopAdd"
        />
        <AppButton v-else variant="quiet" icon="lucide:plus" label="Add someone" :disabled="isBlocked()" data-eater-add-open @click="startAdd" />

        <p v-if="props.offline || !online" class="mt-2 text-sm text-ink-muted" data-eaters-offline>{{ needsConnection }}</p>
      </template>

    </div>

    <EaterFoodsDialog
      v-model:open="foodsOpen"
      :eater="foodsOf"
      :offline="!!props.offline || !online"
      @saved="roster.put"
      @failed="(name, message) => (foodsFailure = { name, message })"
    />

    <AppDialog v-model:open="removeOpen" :title="removing ? `Remove ${removing.name}?` : 'Remove this person?'">
      <div v-if="removing" class="space-y-3" data-eater-remove-confirm>
        <p>The foods {{ removing.name }} does not eat are deleted and past verdicts stop counting. This cannot be undone.</p>
      </div>
      <template #actions>
        <AppButton variant="secondary" label="Cancel" :disabled="working" data-eater-remove-cancel @click="removeOpen = false" />
        <AppButton variant="danger" label="Remove" :aria-label="removing ? `Remove ${removing.name} for good` : 'Remove'" :loading="working" data-eater-remove-yes @click="confirmRemove" />
      </template>
    </AppDialog>
  </AccountSection>
</template>

<script setup lang="ts">
import { nextTick, ref } from 'vue'
import { ApiProblem, type EaterSummary } from '@/api'
import { useOnline } from '@/features/export/useOnline'
import { failureOf } from '@/features/recipe/recipeSource'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppChip from '@/ui/AppChip.vue'
import AppDialog from '@/ui/AppDialog.vue'
import AppField from '@/ui/AppField.vue'
import { maxEaterNameLength, nameRefusal, needsConnection } from './eaterNames'
import { addPerson, removePerson, renamePerson } from './eatersSource'
import type { Roster } from './useEaters'

const props = defineProps<{ roster: Roster; offline?: boolean }>()

const online = useOnline()
const root = ref<HTMLElement | null>(null)
const newName = ref('')
const addError = ref<string | undefined>()
const renaming = ref<string | null>(null)
const renameName = ref('')
const renameError = ref<string | undefined>()
const removing = ref<EaterSummary | null>(null)
const removeOpen = ref(false)
const working = ref(false)
const adding = ref(false)
const problem = ref<string | null>(null)
const announcement = ref('')

const blocked = () => !!props.offline || !online.value

const focus = async (selector: string) => {
  await nextTick()
  root.value?.querySelector<HTMLElement>(selector)?.focus()
}

async function refused(error: unknown) {
  problem.value = failureOf(error).message
  if (error instanceof ApiProblem && error.status === 404) await props.roster.load()
}

async function add() {
  if (working.value || blocked()) return
  problem.value = null
  addError.value = nameRefusal(newName.value) ?? undefined
  if (addError.value) return focus('[data-eater-add-name]')
  working.value = adding.value = true
  try {
    const saved = await addPerson(newName.value.trim())
    props.roster.put(saved)
    newName.value = ''
    announcement.value = `${saved.name} was added.`
  } catch (error) {
    await refused(error)
  } finally {
    working.value = adding.value = false
  }
  await focus('[data-eater-add-name]')
}

function startRename(eater: EaterSummary) {
  problem.value = null
  renaming.value = eater.id
  renameName.value = eater.name
  renameError.value = undefined
  void focus('[data-eater-rename-name]')
}

function stopRename() {
  const id = renaming.value
  renaming.value = null
  renameError.value = undefined
  if (id) void focus(`[data-eater][data-eater-id="${id}"] [data-eater-rename]`)
}

async function saveRename(eater: EaterSummary) {
  if (working.value) return
  const name = renameName.value.trim()
  renameError.value = nameRefusal(name) ?? undefined
  if (renameError.value) return focus('[data-eater-rename-name]')
  if (name === eater.name) return stopRename()
  working.value = true
  problem.value = null
  try {
    props.roster.put(await renamePerson(eater, name))
    announcement.value = `${eater.name} is now ${name}.`
    stopRename()
  } catch (error) {
    await refused(error)
  } finally {
    working.value = false
  }
}

function askRemove(eater: EaterSummary) {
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
    await refused(error)
  } finally {
    working.value = false
    removeOpen.value = false
  }
  await focus('[data-eater-add-name]')
}
</script>

<template>
  <section ref="root" aria-labelledby="eaters" class="rounded-lg border border-line bg-surface p-4 sm:p-6" data-eaters>
    <h2 id="eaters" class="text-lg font-semibold">People who eat here</h2>
    <p class="mt-2 text-ink-muted">
      Everyone who eats with you, so a cook, a planned meal and the foods someone does not eat can name them. Add someone with no sign-in, such as a child.
    </p>
    <p v-if="props.offline || !online" class="mt-2 text-ink-muted" data-eaters-offline>{{ needsConnection }}</p>
    <p class="sr-only" role="status" aria-live="polite" data-eaters-announcement>{{ announcement }}</p>

    <AppAlert v-if="roster.failure" tone="caution" class="mt-4" data-eaters-load-failed>{{ roster.failure }}</AppAlert>
    <p v-else-if="!roster.eaters" class="mt-4 text-ink-muted">Loading…</p>
    <ul v-else class="mt-2 divide-y divide-line">
      <li v-for="eater in roster.eaters" :key="eater.id" class="py-2" data-eater :data-eater-id="eater.id" :data-has-login="eater.hasLogin">
        <form v-if="renaming === eater.id" class="space-y-3" novalidate @submit.prevent="saveRename(eater)" @keydown.esc.prevent="stopRename">
          <AppField
            v-model="renameName"
            :label="`New name for ${eater.name}`"
            name="eater-rename"
            autocomplete="off"
            :error="renameError"
            :input-attrs="{ 'data-eater-rename-name': '' }"
            @update:model-value="renameError = undefined"
          />
          <div class="flex flex-wrap gap-2">
            <AppButton type="submit" label="Save" :aria-label="`Save the new name for ${eater.name}`" :loading="working" data-eater-rename-save />
            <AppButton variant="secondary" label="Cancel" :aria-label="`Cancel renaming ${eater.name}`" :disabled="working" data-eater-rename-cancel @click="stopRename" />
          </div>
        </form>
        <div v-else class="flex flex-wrap items-center justify-between gap-x-3 gap-y-1">
          <span class="flex min-w-0 flex-wrap items-center gap-2">
            <span class="min-w-0 break-words font-medium" data-eater-name>{{ eater.name }}</span>
            <AppChip v-if="eater.hasLogin" label="Signs in" />
          </span>
          <span v-if="!eater.hasLogin" class="flex flex-wrap gap-2">
            <AppButton
              variant="quiet"
              label="Rename"
              :aria-label="`Rename ${eater.name}`"
              :disabled="blocked() || working"
              data-eater-rename
              @click="startRename(eater)"
            />
            <AppButton
              variant="quiet"
              label="Remove"
              :aria-label="`Remove ${eater.name}`"
              :disabled="blocked() || working"
              data-eater-remove
              @click="askRemove(eater)"
            />
          </span>
        </div>
      </li>
    </ul>

    <form class="mt-4 space-y-3" novalidate @submit.prevent="add">
      <AppField
        v-model="newName"
        label="Add someone"
        name="eater-add"
        autocomplete="off"
        :hint="`Up to ${maxEaterNameLength} characters`"
        :error="addError"
        :disabled="blocked()"
        :input-attrs="{ 'data-eater-add-name': '' }"
        @update:model-value="addError = undefined"
      />
      <AppButton type="submit" label="Add" :disabled="blocked()" :loading="adding" data-eater-add />
    </form>

    <AppAlert v-if="problem" tone="caution" title="Could not change who eats here" class="mt-4" data-eaters-problem>{{ problem }}</AppAlert>

    <AppDialog v-model:open="removeOpen" :title="removing ? `Remove ${removing.name}?` : 'Remove this person?'">
      <div v-if="removing" class="space-y-3" data-eater-remove-confirm>
        <p>{{ removing.name }} will no longer be listed here, on the cook form or on planned meals, and the foods {{ removing.name }} does not eat are deleted.</p>
        <p>
          What {{ removing.name }} said about recipes stays in the cook log under {{ removing.name }}'s name, but no longer counts when meals are suggested. This cannot
          be undone: adding {{ removing.name }} again starts a new person, without any of this.
        </p>
      </div>
      <template #actions>
        <AppButton variant="secondary" label="Cancel" :disabled="working" data-eater-remove-cancel @click="removeOpen = false" />
        <AppButton variant="danger" label="Remove" :aria-label="removing ? `Remove ${removing.name} for good` : 'Remove'" :loading="working" data-eater-remove-yes @click="confirmRemove" />
      </template>
    </AppDialog>
  </section>
</template>

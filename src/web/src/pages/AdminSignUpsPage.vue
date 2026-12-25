<script setup lang="ts">
import { onBeforeUnmount, onMounted, ref } from 'vue'
import AdminSignUpInvites from '@/features/admin/AdminSignUpInvites.vue'
import { loadSignUps, saveSignUps, type SignUpChoice } from '@/features/admin/adminSignUpsSource'
import { groupLabel, infoLabel, infoText, loadFailedText, options, formatSavedNotice } from '@/features/admin/adminSignUpsText'
import { toFailure } from '@/features/session/useSessionStore'
import AppAlert from '@/ui/AppAlert.vue'
import AppInfo from '@/ui/AppInfo.vue'
import AppRadioGroup from '@/ui/AppRadioGroup.vue'
import { useAppToast } from '@/ui/useAppToast'
import { useErrorToast } from '@/ui/useErrorToast'

const toast = useAppToast()
const mode = ref<SignUpChoice | null>(null)
const loadFailed = ref(false)
const failure = ref<string | null>(null)
useErrorToast(failure)
let left = false
onBeforeUnmount(() => (left = true))

onMounted(async () => {
  try {
    mode.value = await loadSignUps()
  } catch {
    loadFailed.value = true
  }
})

async function choose(next: string | undefined) {
  const chosen = options.find((o) => o.value === next)?.value
  if (!chosen || chosen === mode.value) return
  const before = mode.value
  mode.value = chosen
  failure.value = null
  try {
    await saveSignUps(chosen)
    toast.say(formatSavedNotice(chosen))
  } catch (error) {
    mode.value = before
    const message = toFailure(error).message
    if (left) toast.fail(message)
    else failure.value = message
  }
}
</script>

<template>
  <div class="max-w-160">
    <h1 class="text-title font-semibold">Sign-ups</h1>
    <AppAlert v-if="loadFailed" class="mt-3" tone="caution">{{ loadFailedText }}</AppAlert>
    <template v-else>
      <section v-if="mode" class="mt-4 space-y-2">
        <div class="flex items-center gap-1">
          <h2 class="text-2xl">{{ groupLabel }}</h2>
          <AppInfo :label="infoLabel">{{ infoText }}</AppInfo>
        </div>
        <AppRadioGroup :label="groupLabel" :options="options" :model-value="mode" side-by-side @update:model-value="choose" />
      </section>
      <AdminSignUpInvites />
    </template>
  </div>
</template>

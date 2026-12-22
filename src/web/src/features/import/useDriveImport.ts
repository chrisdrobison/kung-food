import { computed, ref } from 'vue'
import { ApiProblem, type DrivePickerSettings, type ImportDetail } from '@/api'
import { toFailure } from '@/features/recipe/recipeSource'
import { googleDrive, type GoogleDrive } from './googleDrive'
import { startDriveImportOf } from './importSource'

export interface DriveFileLine {
  id: string
  name: string
  state: 'waiting' | 'sending' | 'started' | 'refused'
  /** The sentence the server gave for a refused file. */
  sentence?: string
}

interface Options {
  settings: DrivePickerSettings
  /** Called with the import when one picked file started, to go to it. */
  started: (importId: string) => void
  /** Called after each file started, so the queue of imports in progress is read again. */
  afterStart?: () => void | Promise<void>
  drive?: GoogleDrive
  start?: (fileId: string, accessToken: string) => Promise<ImportDetail>
}

export const couldNotOpen = 'Google Drive could not be opened. Try again.'
export const chooseAgain = 'Choose from Drive again to send the rest.'
const tokenRefused = 'urn:kungfood:problem:drive-access-expired'

function getErrorSentence(error: unknown): string {
  if (error instanceof ApiProblem && error.detail) return error.detail
  const reason = toFailure(error)
  return reason.kind === 'unreachable' ? 'Importing needs a connection. Try again when you are back online.' : reason.message
}

/** Picks files in Google Drive and sends them one at a time, in the Picker's order. The token is held for that pick only. */
export function useDriveImport(options: Options) {
  const { settings, drive = googleDrive, start = startDriveImportOf } = options
  const working = ref(false)
  const message = ref<string>()
  const lines = ref<DriveFileLine[]>([])
  const stopped = ref(false)
  drive.prepare?.()

  const heading = computed(() => {
    if (lines.value.length < 2) return undefined
    const sending = lines.value.findIndex((line) => line.state === 'sending')
    const total = lines.value.length
    return sending >= 0 ? `Sending ${sending + 1} of ${total}` : `Started ${lines.value.filter((line) => line.state === 'started').length} of ${total}`
  })

  async function choose() {
    if (working.value) return
    working.value = true
    message.value = undefined
    try {
      const picked = await drive.pick(settings).catch(() => {
        message.value = couldNotOpen
        return null
      })
      if (!picked) return
      lines.value = []
      stopped.value = false
      if (picked.files.length === 1) return await startOne(picked.files[0]!.id, picked.accessToken)
      lines.value = picked.files.map((file) => ({ id: file.id, name: file.name, state: 'waiting' }))
      await startAll(picked.accessToken)
    } finally {
      working.value = false
    }
  }

  async function startOne(id: string, accessToken: string) {
    try {
      options.started((await start(id, accessToken)).id)
    } catch (error) {
      message.value = getErrorSentence(error)
    }
  }

  async function startAll(accessToken: string) {
    for (const line of lines.value) {
      line.state = 'sending'
      try {
        await start(line.id, accessToken)
        line.state = 'started'
        await options.afterStart?.()
      } catch (error) {
        line.state = 'refused'
        line.sentence = getErrorSentence(error)
        if (error instanceof ApiProblem && error.type === tokenRefused) {
          stopped.value = true
          return
        }
      }
    }
  }

  return { working, message, lines, heading, stopped, choose }
}

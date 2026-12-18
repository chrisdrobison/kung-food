import type { DrivePickerSettings } from '@/api'

/** A file the member picked in Google Drive. */
export interface PickedFile {
  id: string
  name: string
}

/** The files picked and the token Google gave for them. The token lives in this object only. */
export interface DrivePick {
  files: PickedFile[]
  accessToken: string
}

export interface GoogleDrive {
  /** Asks for consent and opens the Picker. Null when the member closed either; rejects when Google's scripts could not be loaded. */
  pick(settings: DrivePickerSettings): Promise<DrivePick | null>
  /** Loads Google's scripts ahead of the click, so the consent popup opens within the click and is not blocked. */
  prepare?(): void
}

export const maxPickedFiles = 20

const scope = 'https://www.googleapis.com/auth/drive.file'
const mimeTypes = [
  'application/vnd.google-apps.document',
  'application/pdf',
  'application/vnd.openxmlformats-officedocument.wordprocessingml.document',
  'image/jpeg',
  'image/png',
  'image/heic',
  // Drive types a .paprikarecipes file as an unknown binary.
  'application/octet-stream',
]

// What of Google's scripts is used. They are not typed here beyond that.
interface Picker {
  setVisible(visible: boolean): void
}
interface PickerBuilder {
  addView(view: unknown): PickerBuilder
  enableFeature(feature: unknown): PickerBuilder
  setMaxItems(count: number): PickerBuilder
  setAppId(id: string): PickerBuilder
  setDeveloperKey(key: string): PickerBuilder
  setOAuthToken(token: string): PickerBuilder
  setOrigin(origin: string): PickerBuilder
  setCallback(callback: (data: { action: string; docs?: { id: string; name: string }[] }) => void): PickerBuilder
  build(): Picker
}
interface DocsView {
  setMimeTypes(types: string): DocsView
  setIncludeFolders(include: boolean): DocsView
  setSelectFolderEnabled(enabled: boolean): DocsView
}
interface GoogleScripts {
  accounts: {
    oauth2: {
      initTokenClient(config: {
        client_id: string
        scope: string
        callback: (response: { access_token?: string; error?: string }) => void
        error_callback: () => void
      }): { requestAccessToken(): void }
    }
  }
  picker: {
    Action: { PICKED: string }
    Feature: { MULTISELECT_ENABLED: unknown }
    ViewId: { DOCS: unknown }
    DocsView: new (viewId: unknown) => DocsView
    PickerBuilder: new () => PickerBuilder
  }
}
interface Gapi {
  load(api: string, options: { callback: () => void; onerror: () => void }): void
}

declare global {
  interface Window {
    google?: GoogleScripts
    gapi?: Gapi
  }
}

const scripts = new Map<string, Promise<void>>()

function loadScript(src: string): Promise<void> {
  let loading = scripts.get(src)
  if (!loading) {
    loading = new Promise<void>((resolve, reject) => {
      const script = document.createElement('script')
      script.src = src
      script.async = true
      script.onload = () => resolve()
      script.onerror = () => {
        script.remove()
        scripts.delete(src)
        reject(new Error(`${src} did not load`))
      }
      document.head.append(script)
    })
    scripts.set(src, loading)
  }
  return loading
}

async function loadPicker(): Promise<GoogleScripts> {
  await Promise.all([loadScript('https://accounts.google.com/gsi/client'), loadScript('https://apis.google.com/js/api.js')])
  await new Promise<void>((resolve, reject) => {
    if (!window.gapi) return reject(new Error('Google API script missing'))
    window.gapi.load('picker', { callback: resolve, onerror: () => reject(new Error('Picker did not load')) })
  })
  if (!window.google) throw new Error('Google scripts missing')
  return window.google
}

function askForToken(google: GoogleScripts, clientId: string): Promise<string | null> {
  return new Promise((resolve) => {
    google.accounts.oauth2
      .initTokenClient({
        client_id: clientId,
        scope,
        callback: (response) => resolve(response.access_token && !response.error ? response.access_token : null),
        error_callback: () => resolve(null),
      })
      .requestAccessToken()
  })
}

function openPicker(google: GoogleScripts, settings: DrivePickerSettings, accessToken: string): Promise<PickedFile[] | null> {
  return new Promise((resolve) => {
    const view = new google.picker.DocsView(google.picker.ViewId.DOCS)
      .setMimeTypes(mimeTypes.join(','))
      .setIncludeFolders(true)
      .setSelectFolderEnabled(false)
    new google.picker.PickerBuilder()
      .addView(view)
      .enableFeature(google.picker.Feature.MULTISELECT_ENABLED)
      .setMaxItems(maxPickedFiles)
      .setAppId(settings.appId)
      .setDeveloperKey(settings.apiKey)
      .setOAuthToken(accessToken)
      .setOrigin(location.origin)
      .setCallback((data) => {
        if (data.action === google.picker.Action.PICKED) resolve((data.docs ?? []).map(({ id, name }) => ({ id, name })))
        else if (data.action === 'cancel') resolve(null)
      })
      .build()
      .setVisible(true)
  })
}

export const googleDrive: GoogleDrive = {
  async pick(settings) {
    const google = await loadPicker()
    const accessToken = await askForToken(google, settings.clientId)
    if (!accessToken) return null
    const files = await openPicker(google, settings, accessToken)
    return files && files.length > 0 ? { files, accessToken } : null
  },
  prepare() {
    loadPicker().catch(() => undefined)
  },
}

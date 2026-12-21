import { createApp } from 'vue'
import { createPinia } from 'pinia'
import { installSessionGuard } from '@/features/session/sessionGuard'
import { uiPlugin } from '@/ui/plugin'
import { startTheme } from '@/ui/theme'
import App from './App.vue'
import { mountWhenReady } from './mountWhenReady'
import { router } from './router'
import './style.css'

startTheme()

const app = createApp(App).use(createPinia())
installSessionGuard(router)
app.use(router).use(uiPlugin)
mountWhenReady(app, router, '#app')

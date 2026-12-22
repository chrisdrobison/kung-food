import { HttpTransportType, HubConnectionBuilder, LogLevel } from '@microsoft/signalr'

/** What the server sends: which entity changed and the version it is now at. No data. */
export type LiveNotice = { entity: string; version: number }

export type LiveHub = {
  start(): Promise<void>
  stop(): Promise<void>
  onNotice(handler: (notice: LiveNotice) => void): void
  onReconnecting(handler: () => void): void
  onReconnected(handler: () => void): void
  onClosed(handler: () => void): void
}

export const noticeMethod = 'changed'
export const buildLivePath = (householdId: string) => `/api/households/${householdId}/live`

const retryDelays = [0, 2000, 5000, 10000]
const patientDelay = 15000

/** The household's connection. It reconnects without giving up; the session cookie rides on the WebSocket request. */
export function createHub(householdId: string): LiveHub {
  const connection = new HubConnectionBuilder()
    .withUrl(buildLivePath(householdId), { skipNegotiation: true, transport: HttpTransportType.WebSockets })
    .withAutomaticReconnect({ nextRetryDelayInMilliseconds: ({ previousRetryCount }) => retryDelays[previousRetryCount] ?? patientDelay })
    .configureLogging(LogLevel.None)
    .build()
  return {
    start: () => connection.start(),
    stop: () => connection.stop(),
    onNotice: (handler) => connection.on(noticeMethod, handler),
    onReconnecting: (handler) => connection.onreconnecting(() => handler()),
    onReconnected: (handler) => connection.onreconnected(() => handler()),
    onClosed: (handler) => connection.onclose(() => handler()),
  }
}

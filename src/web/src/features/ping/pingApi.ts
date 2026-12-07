export interface PingResponse {
  message: string
}

export async function fetchPing(): Promise<PingResponse> {
  const response = await fetch('/api/ping')
  if (!response.ok) throw new Error(`Ping failed with status ${response.status}`)
  return (await response.json()) as PingResponse
}

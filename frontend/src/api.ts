export interface Status {
  databaseReachable: boolean
}

async function get<T>(path: string): Promise<T> {
  const response = await fetch(path)
  if (!response.ok) throw new Error(`GET ${path} answered ${response.status}`)
  return (await response.json()) as T
}

export const getStatus = () => get<Status>('/api/status')

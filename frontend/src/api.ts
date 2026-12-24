export interface PartVendor {
  vendorId: string
  vendorName: string
  sku: string | null
  url: string | null
  unitPrice: number | null
  currency: string | null
}

export interface Part {
  id: string
  name: string
  manufacturerPartNumber: string | null
  manufacturer: string | null
  category: string | null
  package: string | null
  location: string | null
  notes: string | null
  quantityInStock: number
  createdAt: string
  updatedAt: string
  vendors: PartVendor[]
}

export type PartInput = Omit<Part, 'id' | 'createdAt' | 'updatedAt' | 'vendors'> & {
  vendors: Omit<PartVendor, 'vendorId'>[]
}

/** What TME has for one requested number. No matches means that TME doesn't know it. */
export interface PartLookup {
  number: string
  matches: { part: PartInput; existingPartId: string | null }[]
}

/** Says whether a TME key is saved. The server never sends the key itself. */
export interface TmeKey {
  isSet: boolean
  tokenEnd: string | null
  updatedAt: string | null
}

export interface Vendor {
  id: string
  name: string
}

/** A failed request, with messages that can be shown to the user. */
export class ApiError extends Error {
  constructor(
    readonly status: number,
    readonly messages: string[],
  ) {
    super(messages.join(' '))
  }
}

async function request<T>(path: string, init?: RequestInit): Promise<T> {
  let response: Response
  try {
    response = await fetch(path, init)
  } catch (error) {
    if (error instanceof DOMException && error.name === 'AbortError') throw error
    throw new ApiError(0, ["Can't reach the server. Check that the app is running, then try again."])
  }
  if (!response.ok) throw new ApiError(response.status, await readMessages(response))
  return (response.status === 204 ? undefined : await response.json()) as T
}

async function readMessages(response: Response): Promise<string[]> {
  if (response.status < 500) {
    const problem = await response.json().catch(() => null)
    const errors = Object.values((problem?.errors ?? {}) as Record<string, string[]>).flat()
    if (errors.length) return [...new Set(errors)]
  }
  return [`Something went wrong on the server (error ${response.status}). Try again.`]
}

function send(method: 'POST' | 'PUT', body: unknown): RequestInit {
  return { method, headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(body) }
}

export const listParts = (search: string, signal?: AbortSignal) =>
  request<Part[]>(`/api/parts?${new URLSearchParams({ search })}`, { signal })
export const getPart = (id: string) => request<Part>(`/api/parts/${encodeURIComponent(id)}`)
export const createPart = (part: PartInput) => request<Part>('/api/parts', send('POST', part))
export const updatePart = (id: string, part: PartInput) =>
  request<Part>(`/api/parts/${encodeURIComponent(id)}`, send('PUT', part))
export const deletePart = (id: string) =>
  request<void>(`/api/parts/${encodeURIComponent(id)}`, { method: 'DELETE' })
export const lookUpParts = (numbers: string[]) =>
  request<PartLookup[]>('/api/parts/lookup', send('POST', { numbers }))
export const importParts = (parts: PartInput[]) =>
  request<Part[]>('/api/parts/import', send('POST', { parts }))
export const listVendors = () => request<Vendor[]>('/api/vendors')
export const getTmeKey = () => request<TmeKey>('/api/settings/tme-key')
export const saveTmeKey = (token: string, secret: string) =>
  request<TmeKey>('/api/settings/tme-key', send('PUT', { token, secret }))
export const deleteTmeKey = () => request<void>('/api/settings/tme-key', { method: 'DELETE' })

export const messagesOf = (error: unknown) =>
  error instanceof ApiError ? error.messages : ['Something went wrong. Try again.']

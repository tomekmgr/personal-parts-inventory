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
  if (response.status === 404) return ['This part no longer exists.']
  if (response.status < 500) {
    const problem = await response.json().catch(() => null)
    const errors = Object.values((problem?.errors ?? {}) as Record<string, string[]>).flat()
    if (errors.length) return [...new Set(errors)]
    if (response.status === 409 && problem?.title) return [problem.title]
  }
  return [`Something went wrong on the server (error ${response.status}). Try again.`]
}

function send(method: 'POST' | 'PUT', part: PartInput): RequestInit {
  return { method, headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(part) }
}

export const listParts = (search: string, signal?: AbortSignal) =>
  request<Part[]>(`/api/parts?${new URLSearchParams({ search })}`, { signal })
export const getPart = (id: string) => request<Part>(`/api/parts/${encodeURIComponent(id)}`)
export const createPart = (part: PartInput) => request<Part>('/api/parts', send('POST', part))
export const updatePart = (id: string, part: PartInput) =>
  request<Part>(`/api/parts/${encodeURIComponent(id)}`, send('PUT', part))
export const deletePart = (id: string) =>
  request<void>(`/api/parts/${encodeURIComponent(id)}`, { method: 'DELETE' })
export const listVendors = () => request<Vendor[]>('/api/vendors')

export const messagesOf = (error: unknown) =>
  error instanceof ApiError ? error.messages : ['Something went wrong. Try again.']

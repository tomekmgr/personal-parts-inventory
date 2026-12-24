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

/** What a project shows of a part in the inventory. */
export type ProjectPart = Pick<
  Part,
  'id' | 'name' | 'manufacturerPartNumber' | 'manufacturer' | 'package' | 'quantityInStock'
>

/** One line of a project's bill of materials. */
export interface ProjectLine {
  id: string
  /** Where the part goes on the board, such as "C1,C2". */
  references: string | null
  value: string | null
  footprint: string | null
  /** The number that the bill of materials asks for. */
  partNumber: string | null
  /** How many pieces one board needs. */
  quantity: number
  /** Null while no part is chosen. */
  part: ProjectPart | null
}

export interface Project {
  id: string
  name: string
  notes: string | null
  createdAt: string
  updatedAt: string
  lines: ProjectLine[]
}

export interface ProjectSummary {
  id: string
  name: string
  notes: string | null
  lines: number
  linesWithoutPart: number
  updatedAt: string
}

/** How far the stock goes for one project, as if no other project used it. */
export interface DashboardProject {
  id: string
  name: string
  /** How many boards the user wants to build. 0 means no plan. */
  plannedQuantity: number
  lines: number
  /** Lines without a part aren't counted in the numbers below. */
  linesWithoutPart: number
  /** How many boards the stock is enough for. Null if no line has a part. */
  buildable: number | null
  /** Names of the parts that run out first. */
  limitedBy: string[]
  /** What the plan still needs. Without a plan, what one board still needs. */
  missing: { partId: string; name: string; needed: number; inStock: number; missing: number }[]
  /** Names of parts that are enough for this plan, but not for all plans together. */
  sharedShortage: string[]
}

export interface PartToOrder {
  part: Part
  needed: number
  missing: number
  /** Names of the planned projects that need the part. */
  projects: string[]
}

export interface Dashboard {
  projects: DashboardProject[]
  /** What is missing to build all plans, which share the stock. */
  toOrder: PartToOrder[]
}

export type NewPart = Omit<PartInput, 'quantityInStock'> & { quantityInStock: number | null }

export interface ProjectInput {
  name: string
  notes: string | null
  lines: (Omit<ProjectLine, 'id' | 'part'> & {
    partId: string | null
    /** A part to add to the inventory for this line. */
    newPart: NewPart | null
  })[]
}

/** A part from the inventory, or a new one from TME. One of them is null. */
export interface Candidate {
  existing: ProjectPart | null
  newPart: NewPart | null
}

export interface BomMatches {
  /** One result for each line that was sent, in the same order. */
  lines: {
    partNumber: string | null
    linkNumber: string | null
    candidates: Candidate[]
    /** The line's number and link are for different products. */
    conflict: boolean
  }[]
  /** Why TME couldn't be searched. */
  problems: string[]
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
export const listProjects = () => request<ProjectSummary[]>('/api/projects')
export const getProject = (id: string) => request<Project>(`/api/projects/${encodeURIComponent(id)}`)
export const createProject = (project: ProjectInput) =>
  request<Project>('/api/projects', send('POST', project))
export const updateProject = (id: string, project: ProjectInput) =>
  request<Project>(`/api/projects/${encodeURIComponent(id)}`, send('PUT', project))
export const deleteProject = (id: string) =>
  request<void>(`/api/projects/${encodeURIComponent(id)}`, { method: 'DELETE' })
export const planProject = (id: string, quantity: number) =>
  request<void>(`/api/projects/${encodeURIComponent(id)}/plan`, send('PUT', { quantity }))
export const getDashboard = () => request<Dashboard>('/api/dashboard')
export const matchBom = (lines: { partNumber: string | null; links: string[] }[]) =>
  request<BomMatches>('/api/projects/match', send('POST', { lines }))
export const listVendors = () => request<Vendor[]>('/api/vendors')
export const getTmeKey = () => request<TmeKey>('/api/settings/tme-key')
export const saveTmeKey = (token: string, secret: string) =>
  request<TmeKey>('/api/settings/tme-key', send('PUT', { token, secret }))
export const deleteTmeKey = () => request<void>('/api/settings/tme-key', { method: 'DELETE' })

export const messagesOf = (error: unknown) =>
  error instanceof ApiError ? error.messages : ['Something went wrong. Try again.']

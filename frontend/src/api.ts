import type { Drawing } from './assembly/drawing'

export interface PartVendor {
  vendorId: string
  vendorName: string
  sku: string | null
  url: string | null
  unitPrice: number | null
  currency: string | null
}

/** A part that can be used instead of another one. */
export type Substitute = Pick<Part, 'id' | 'name' | 'manufacturerPartNumber' | 'location' | 'quantityInStock'>

export interface Part {
  id: string
  name: string
  manufacturerPartNumber: string | null
  manufacturer: string | null
  category: string | null
  package: string | null
  location: string | null
  notes: string | null
  /** In pieces, or in units if the part is itemized. */
  quantityInStock: number
  /** How many units one bought piece gives, such as 40 pins. 1 if the part isn't itemized. */
  packSize: number
  /** What the units are called, such as "pins". Null if the part isn't itemized. */
  unit: string | null
  /** More pieces were used than the stock said. Saving the part clears it. */
  needsCount: boolean
  /** What one piece or unit in stock cost. Null if the user never entered a price, so it is estimated from the vendors. */
  averageCost: number | null
  costCurrency: string | null
  /** The average also counts pieces whose price the user didn't enter. */
  costIsEstimated: boolean
  createdAt: string
  updatedAt: string
  vendors: PartVendor[]
  /** What the user says can replace this part, with the largest stock first. */
  substitutes: Substitute[]
}

export type PartInput = Omit<
  Part,
  'id' | 'packSize' | 'unit' | 'needsCount' | 'costIsEstimated' | 'createdAt' | 'updatedAt' | 'vendors' | 'substitutes'
> & {
  vendors: Omit<PartVendor, 'vendorId'>[]
}

/** Where a project uses a part. */
export interface PartUse {
  lineId: string
  projectName: string
  references: string | null
  /** How many pieces one board needs. */
  quantity: number
  /** How many units of an itemized part each piece takes. Otherwise 1. */
  unitsEach: number
}

export interface ItemizeInput {
  packSize: number
  unit: string
  uses: { lineId: string; unitsEach: number }[]
}

/** What was bought and added to the stock, and the price of each. */
export interface Purchase {
  id: string
  quantity: number
  unitPrice: number
  currency: string
  /** Such as "2026-06-29". */
  boughtOn: string
}

/** Money that was spent on something other than parts, such as delivery or a tool. */
export interface Expense {
  /** Such as "2026-06-29". */
  date: string
  name: string
  amount: number
  currency: string
}

export interface SpendingEntry extends Expense {
  id: string
  /** Which pieces were bought. Null if it isn't a part. */
  purchase: {
    /** Null if the part was deleted. */
    partId: string | null
    quantity: number
    unitPrice: number
  } | null
}

/** What was spent in one year. */
export interface Spending {
  /** The years that have spending, newest first. */
  years: number[]
  year: number
  /** One total for each currency. */
  totals: Cost['totals']
  /** Newest first. */
  entries: SpendingEntry[]
}

/** What the user can correct about a sale. */
export interface SaleDetails {
  /** Such as "2026-06-29". */
  soldOn: string
  /** What the buyer paid for one board. */
  unitPrice: number
  /** The currency of the price and the fee. */
  currency: string
  /** What the whole sale cost the seller, such as the fee of a marketplace. */
  fee: number | null
  note: string | null
}

export interface SaleInput {
  /** Null for boards of a project that was deleted. Those are found by their name. */
  projectId: string | null
  projectName: string
  quantity: number
  details: SaleDetails
}

export interface Sale extends SaleDetails {
  id: string
  /** Null if the project was deleted. */
  projectId: string | null
  projectName: string
  quantity: number
  fee: number
  /** What the boards cost to build. */
  cost: Cost
  /** What the buyer paid without the fee and the cost, for each currency. */
  profit: Cost['totals']
}

/** What was sold in one year. */
export interface Sales {
  /** The years that have sales, newest first. */
  years: number[]
  year: number
  boards: number
  income: Cost['totals']
  fees: Cost['totals']
  cost: Cost
  profit: Cost['totals']
  /** Newest first. */
  entries: Sale[]
}

/** What sales earned, whatever was spent on parts that are still there. */
export interface SalesResult {
  /** How many boards were sold. */
  boards: number
  income: Cost['totals']
  fees: Cost['totals']
  cost: Cost
  /** How many boards were set aside, given away or broken. */
  lost: number
  losses: Cost
  /** What the boards cost that the user keeps. The profit doesn't count them. */
  ownUse: Cost
  profit: Cost['totals']
}

export interface BalancePeriod {
  /** What was paid for parts and everything else. */
  spent: Cost['totals']
  /** What the buyers paid without the fees and everything that was spent. */
  money: Cost['totals']
  sales: SalesResult
  /** The id is null if the project was deleted. */
  projects: { id: string | null; name: string; sales: SalesResult }[]
}

export interface Balance {
  allTime: BalancePeriod
  /** Only those in which something happened, newest first. A month counts from 1. */
  years: { year: number; total: BalancePeriod; months: { month: number; total: BalancePeriod }[] }[]
  /** What everything that the user has today cost. */
  shelf: { total: Cost; parts: Cost; building: Cost; finished: Cost }
}

export interface PartCost {
  partId: string
  amount: number
  currency: string | null
}

export type PurchaseInput = Pick<Purchase, 'quantity' | 'unitPrice' | 'currency' | 'boughtOn'>

/** What TME has for one requested number. No matches means that TME doesn't know it. */
export interface PartLookup {
  number: string
  matches: { part: PartInput; existingPartId: string | null }[]
}

/** What the QR code on a bag says, and the part it belongs to. */
export interface ScannedBag {
  label: {
    sku: string
    manufacturerPartNumber: string
    manufacturer: string | null
    orderNumber: string | null
    quantity: number | null
    url: string | null
  }
  existing: Part | null
  /** What to add to the inventory if there is no such part. Otherwise null. */
  newPart: NewPart | null
  /** What is already in stock of the same order line, from scanned bags or an imported invoice. Newest first. */
  receivedBefore: { quantity: number; receivedAt: string; fromInvoice: boolean }[]
  /** What TME asks for one piece today if you buy as many as the bag holds. */
  price: { amount: number; currency: string } | null
  /** Why TME couldn't be asked about a new part. */
  problem: string | null
}

export interface BagToReceive {
  /** The text of the QR code. */
  text: string
  /** Null to add the new part. */
  partId: string | null
  newPart: NewPart | null
  quantity: number
  location: string | null
  /** The price of one piece. Null to estimate it. */
  unitPrice: number | null
  currency: string | null
  /** Add it even if a bag of the same order line is already in stock. */
  again: boolean
}

/** One item of a TME invoice, as the server needs it to find the part. */
export interface InvoiceItem {
  invoiceNumber: string
  itemNumber: string
  orderNumber: string
  sku: string
  manufacturerPartNumber: string
  manufacturer: string
  description: string
}

/** What the inventory knows about each requested item, in the same order. */
export interface ReadInvoices {
  items: {
    existing: Part | null
    /** What to add to the inventory if there is no such part. Otherwise null. */
    newPart: NewPart | null
    /** This item was imported before. */
    addedBefore: boolean
    /** When the money for it was spent, if it was imported before with a price. */
    boughtOn: string | null
    /** How many pieces of the same order were added by scanning their bags. */
    scanned: number
  }[]
  /** For each requested cost, in the same order, whether it was imported before. */
  costsAddedBefore: boolean[]
  /** Why TME couldn't be asked about new parts. */
  problem: string | null
}

export interface InvoiceItemToAdd {
  item: InvoiceItem
  /** Null to add the new part. */
  partId: string | null
  newPart: NewPart | null
  quantity: number
  /** Null to leave the part where it is. */
  location: string | null
  /** The price of one piece. Null to estimate it. */
  unitPrice: number | null
  currency: string | null
  /** The date of the invoice. Null for today. */
  issuedOn: string | null
  /** How many pieces were paid for. More than the quantity if some were used already. */
  paidQuantity: number
}

/** Something on an invoice that isn't a part, such as delivery. */
export interface InvoiceCost {
  invoiceNumber: string
  itemNumber: string
  name: string
  amount: number
  currency: string
  /** The date of the invoice. Null for today. */
  issuedOn: string | null
}

/** Says whether a key for a vendor's catalog is saved. The server never sends the key itself. */
export interface VendorKey {
  isSet: boolean
  tokenEnd: string | null
  updatedAt: string | null
}

/** Whether all prices are with VAT (gross) or without it (net). */
export interface PriceSettings {
  includeVat: boolean
  /** The user's VAT rate in percent. Always set if prices are without VAT. */
  vatRate: number | null
}

/** What the first run of a project starts with, if the project has no phases of its own. */
export interface PhaseSettings {
  phases: PhaseInput[]
}

export interface Vendor {
  id: string
  name: string
}

/** A place where parts are kept, such as a drawer. */
export interface Location {
  name: string
  /** How many different parts are kept there. */
  parts: number
}

export interface LocationContents {
  name: string
  parts: Part[]
}

export interface PartsPage {
  items: Part[]
  /** The page that the items are from. It is the last one if a later page was asked for. */
  page: number
  /** How many parts there are on all pages together. */
  total: number
}

/** What a project shows of a part in the inventory. */
export type ProjectPart = Pick<
  Part,
  'id' | 'name' | 'manufacturerPartNumber' | 'manufacturer' | 'package' | 'quantityInStock' | 'packSize' | 'unit' | 'substitutes'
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
  /** How many units of an itemized part each piece takes, such as 6 pins. Otherwise 1. */
  unitsEach: number
  /** Null while no part is chosen. */
  part: ProjectPart | null
}

export interface Project {
  id: string
  name: string
  notes: string | null
  /** How many boards the user wants to build. 0 means no plan. */
  plannedQuantity: number
  createdAt: string
  updatedAt: string
  lines: ProjectLine[]
  fixedCosts: FixedCost[]
  /** What new runs start with. Empty if the project has no phases of its own. */
  phases: PhaseInput[]
  /** What the user saved from a run, or null. */
  flow: ProjectFlow | null
  /** What one board is sold for, or null. */
  sellPrice: number | null
  sellCurrency: string | null
}

/** Which steps are in which phase, and their mount order. */
export interface ProjectFlow {
  savedAt: string
  /** The phases that the steps were in when the user saved them. */
  phases: PhaseInput[]
  /** In mount order. Each has the index of its phase, and the part that the run used. */
  steps: { phase: number; partId: string | null; references: string | null; value: string | null }[]
}

/** Something that each board costs besides its parts, such as cables or tubing. */
export interface FixedCost {
  name: string
  amount: number
  currency: string
}

export interface ProjectSummary {
  id: string
  name: string
  notes: string | null
  /** How many different parts one board has. Each line without a part counts as one. */
  parts: number
  linesWithoutPart: number
  /** How many pieces go on one board, of all parts together. */
  piecesPerBoard: number
  updatedAt: string
  /** What one board is sold for. Null if the user didn't say. */
  sellPrice: Money | null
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
  /** How many finished boards are in stock. */
  finished: number
  /** How many boards the stock is enough for. Null if no line has a part. */
  buildable: number | null
  /** Names of the parts that run out first. */
  limitedBy: string[]
  /**
   * What the plan still needs. Without a plan, what one board still needs.
   * Available is the stock without the pieces that assembly runs still need.
   * Itemized parts are needed and available in units, but missing is how many to buy.
   */
  missing: { partId: string; name: string; needed: number; available: number; missing: number; packSize: number; unit: string | null }[]
  /** Names of parts that are enough for this plan, but not for all plans together. */
  sharedShortage: string[]
  /** Parts that have too few pieces themselves, and the substitutes that the numbers above count too. */
  substituted: { part: Substitute; substitutes: Substitute[] }[]
  /** What the parts of one board cost today. */
  partsCost: Cost
  /** What one board costs besides its parts. */
  fixedCost: Cost
  /** Both together. */
  boardCost: Cost
  /** The same for all boards of the plan. Empty without a plan. */
  planCost: Cost
  sellPrice: Money | null
  /** Per board, less than 0 for a loss. Null without a sell price, or if some of the cost is in another currency. */
  profit: Money | null
  /** The same for all boards of the plan. Null without a plan. */
  planProfit: Money | null
}

export interface PartToOrder {
  part: Part
  /** In pieces, or in units if the part is itemized. */
  needed: number
  /** How many to buy. */
  missing: number
  /** What the missing pieces will probably cost. */
  cost: Cost
  /** Names of the projects that need the part for a run or a plan. */
  projects: string[]
}

export interface Dashboard {
  projects: DashboardProject[]
  /** What is missing to finish all runs and build all plans, which share the stock. */
  toOrder: PartToOrder[]
  /** What everything to order will probably cost. */
  orderCost: Cost
  /** Parts in stock that could replace a missing one, if the user agrees. */
  similar: { missing: Substitute; similar: Substitute }[]
}

/** The sides mount parts and show the board. A test has no steps. Other work can have them, such as packaging. */
export type PhaseKind = 'Top' | 'Bottom' | 'Test' | 'Other'

/** One part of the work on every board of a run. */
export interface Phase {
  id: string
  name: string
  kind: PhaseKind
  /** The boards that were tested, or on which the work is marked as done. */
  checks: { board: number; passed: boolean }[]
}

export type PhaseInput = Pick<Phase, 'name' | 'kind'>

/** All pieces of one part that go on a board in the same phase. */
export interface AssemblyStep {
  id: string
  phaseId: string
  name: string
  references: string | null
  value: string | null
  /** How many pieces go on each board. */
  quantity: number
  /** How many units of an itemized part each piece takes, such as 6 pins. Otherwise 1. */
  unitsEach: number
  /** Null if there is no part in the inventory to count. */
  part:
    | Pick<Part, 'id' | 'manufacturerPartNumber' | 'package' | 'location' | 'quantityInStock' | 'packSize' | 'unit' | 'needsCount' | 'substitutes'>
    | null
  /** The numbers of the boards on which the step is done. */
  placedOn: number[]
}

/** What placed parts cost together. */
export interface Money {
  amount: number
  currency: string
}

export interface Cost {
  /** One total for each currency. */
  totals: Money[]
  isEstimated: boolean
  /** Steps whose parts have no known price. The totals leave them out. */
  withoutPrice: number
}

export interface AssemblyRun {
  id: string
  projectId: string
  projectName: string
  createdAt: string
  boards: { number: number; /** It failed a test, and gets no more parts. */ isSetAside: boolean; /** Every phase is done. */ isFinished: boolean; cost: Cost }[]
  /** In their order. */
  phases: Phase[]
  /** In mount order. */
  steps: AssemblyStep[]
  /** What was placed so far, also on boards that were set aside. */
  cost: Cost
  /** The same, plus today's cost of the parts that are still to place. */
  expectedCost: Cost
}

export interface AssemblyRunSummary {
  id: string
  projectId: string
  projectName: string
  createdAt: string
  boards: number
  /** How many boards have every phase done. */
  finished: number
  /** How many of those were never put in the stock of finished boards. */
  notInStock: number
  setAside: number
  cost: Cost
  /** The same, plus today's cost of the parts that are still to place. */
  expectedCost: Cost
}

export type LeaveReason = 'GivenAway' | 'OwnUse' | 'Broken'

/** One finished board that is or was in stock. */
export interface FinishedBoard {
  id: string
  /** Null if the project was deleted. */
  projectId: string | null
  projectName: string
  /** Null if the user added it by hand, or if the run was deleted. */
  runId: string | null
  /** Its number in the run. Null if the user added it by hand. */
  boardNumber: number | null
  /** Such as "2026-06-29". */
  finishedOn: string
  /** What its parts and fixed costs were when it was finished. */
  cost: Cost
  /** How it left the stock without a sale. Null while it is there. */
  left: { date: string; reason: LeaveReason; note: string | null } | null
}

export interface FinishedBoardsInput {
  projectId: string
  quantity: number
  finishedOn: string
  /** What one board cost. Null if the user doesn't know. */
  cost: number | null
  currency: string | null
}

export type AssemblyStepInput = Pick<AssemblyStep, 'references' | 'value' | 'quantity' | 'unitsEach'> & {
  /** The index of its phase. */
  phase: number
  partId: string | null
}

/** A phase that a run should have from now on. */
export type PhaseChange = PhaseInput & {
  /** Null for a new phase. */
  id: string | null
  /** The ids of removed phases whose steps go to the end of this one. */
  takesStepsOf: string[]
}

export type Placement = { stepId: string; board: number }

export type NewPart = Omit<PartInput, 'quantityInStock'> & { quantityInStock: number | null }

export interface ProjectInput {
  name: string
  notes: string | null
  lines: (Omit<ProjectLine, 'id' | 'part' | 'unitsEach'> & {
    /** Null if the part isn't itemized. */
    unitsEach: number | null
    partId: string | null
    /** A part to add to the inventory for this line. */
    newPart: NewPart | null
  })[]
  fixedCosts: FixedCost[]
  /** What new runs start with. Empty if the project has no phases of its own. */
  phases: PhaseInput[]
  sellPrice: number | null
  sellCurrency: string | null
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

/** Lists where projects use a part. */
export const listPartUses = (id: string) => request<PartUse[]>(`/api/parts/${encodeURIComponent(id)}/uses`)

/** Counts a part in units that are cut from what is bought, such as the pins of a strip. */
export const itemizePart = (id: string, input: ItemizeInput) =>
  request<Part>(`/api/parts/${encodeURIComponent(id)}/itemize`, send('PUT', input))

export const stopItemizing = (id: string) =>
  request<Part>(`/api/parts/${encodeURIComponent(id)}/itemize`, { method: 'DELETE' })

/** Finds every part whose text contains the search. An empty search finds all parts. */
export const listParts = async (search: string, signal?: AbortSignal) =>
  (await request<PartsPage>(`/api/parts?${new URLSearchParams({ search })}`, { signal })).items
/** Like listParts, one page at a time. The first page is 1. */
export const listPartsPage = (search: string, page: number, pageSize: number, signal?: AbortSignal) =>
  request<PartsPage>(
    `/api/parts?${new URLSearchParams({ search, page: String(page), pageSize: String(pageSize) })}`,
    { signal },
  )
export const getPart = (id: string) => request<Part>(`/api/parts/${encodeURIComponent(id)}`)
/** Finds parts whose name lists the same parameters. The part itself is one of them, if it is in the inventory. */
export const findSimilar = (part: { name: string; package: string | null }) =>
  request<Part[]>(`/api/parts/similar?${new URLSearchParams({ name: part.name, package: part.package ?? '' })}`)
export const addSubstitute = (id: string, substituteId: string) =>
  request<void>(`/api/parts/${encodeURIComponent(id)}/substitutes/${encodeURIComponent(substituteId)}`, {
    method: 'PUT',
  })
export const removeSubstitute = (id: string) =>
  request<void>(`/api/parts/${encodeURIComponent(id)}/substitutes`, { method: 'DELETE' })
export const createPart = (part: PartInput) => request<Part>('/api/parts', send('POST', part))
export const updatePart = (id: string, part: PartInput) =>
  request<Part>(`/api/parts/${encodeURIComponent(id)}`, send('PUT', part))
export const deletePart = (id: string) =>
  request<void>(`/api/parts/${encodeURIComponent(id)}`, { method: 'DELETE' })
export const adjustStock = (id: string, change: number) =>
  request<void>(`/api/parts/${encodeURIComponent(id)}/stock`, send('POST', { change }))
export const listPurchases = (id: string) =>
  request<Purchase[]>(`/api/parts/${encodeURIComponent(id)}/purchases`)
const vendorPrices = (vendor: string) => `/api/vendors/${encodeURIComponent(vendor)}/prices`
/** Today's price of one piece for the number in stock, for parts that have the vendor's SKU. Saves nothing. */
export const listVendorPrices = (vendor: string) => request<PartCost[]>(vendorPrices(vendor))
/** Replaces a vendor's prices of all parts with today's. What the user paid stays as it is. */
export const updateVendorPrices = (vendor: string) =>
  request<{ updated: number; notFound: number }>(vendorPrices(vendor), { method: 'POST' })
/** Corrects the average cost of several parts. Saves all or none. */
export const correctCosts = (costs: (Omit<PartCost, 'amount'> & { amount: number | null })[]) =>
  request<void>('/api/parts/costs', send('PUT', { costs }))
/** Sets the stock of several parts to what the user counted. Saves all or none. */
export const countParts = (counts: { partId: string; quantity: number }[]) =>
  request<void>('/api/parts/counts', send('PUT', { counts }))
/** Adds pieces to the stock, and their price to the average cost. */
export const buyPart = (id: string, purchase: PurchaseInput) =>
  request<Part>(`/api/parts/${encodeURIComponent(id)}/purchases`, send('POST', purchase))
export const lookUpParts = (vendor: string, numbers: string[]) =>
  request<PartLookup[]>('/api/parts/lookup', send('POST', { vendor, numbers }))
export const importParts = (parts: PartInput[]) =>
  request<Part[]>('/api/parts/import', send('POST', { parts }))
export const readBag = (text: string, signal?: AbortSignal) =>
  request<ScannedBag>('/api/bags/read', { ...send('POST', { text }), signal })
export const receiveBag = (bag: BagToReceive) => request<Part>('/api/bags', send('POST', bag))
export const readInvoices = (
  vendor: string,
  items: InvoiceItem[],
  costs: Pick<InvoiceCost, 'invoiceNumber' | 'itemNumber'>[],
) => request<ReadInvoices>('/api/invoices/read', send('POST', { vendor, items, costs }))
export const importInvoices = (vendor: string, items: InvoiceItemToAdd[], costs: InvoiceCost[]) =>
  request<Part[]>('/api/invoices', send('POST', { vendor, items, costs }))
/** Gives items that were imported before the date of their invoice. */
export const dateInvoiceItems = (items: { invoiceNumber: string; itemNumber: string; issuedOn: string }[]) =>
  request<void>('/api/invoices/dates', send('PUT', { items }))
/** What was spent in a year, or in the last year that has spending. */
export const getSpending = (year?: number) => request<Spending>(`/api/spending${year ? `?year=${year}` : ''}`)
const spendingPath = (kind: 'expenses' | 'purchases', id: string) => `/api/spending/${kind}/${encodeURIComponent(id)}`
export const addExpense = (expense: Expense) => request<void>('/api/spending/expenses', send('POST', expense))
export const updateExpense = (id: string, expense: Expense) =>
  request<void>(spendingPath('expenses', id), send('PUT', expense))
export const changePurchaseDate = (id: string, date: string) =>
  request<void>(spendingPath('purchases', id), send('PUT', { date }))
/** Deletes only what was paid. The pieces of a part stay in stock. */
export const deleteSpending = ({ id, purchase }: SpendingEntry) =>
  request<void>(spendingPath(purchase ? 'purchases' : 'expenses', id), { method: 'DELETE' })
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
const runPath = (id: string) => `/api/assembly-runs/${encodeURIComponent(id)}`
export const listRuns = () => request<AssemblyRunSummary[]>('/api/assembly-runs')
export const getRun = (id: string) => request<AssemblyRun>(runPath(id))
export const startRun = (projectId: string, boards: number, phases: PhaseInput[], steps: AssemblyStepInput[]) =>
  request<AssemblyRun>('/api/assembly-runs', send('POST', { projectId, boards, phases, steps }))
/** Puts the finished boards of a run in stock that aren't there yet. */
export const stockFinishedBoards = (runId: string) =>
  request<void>(`${runPath(runId)}/finished-boards`, { method: 'POST' })
const finishedPath = (id: string) => `/api/finished-boards/${encodeURIComponent(id)}`
/** Lists the oldest boards of each project first. */
export const listFinishedBoards = () => request<FinishedBoard[]>('/api/finished-boards')
export const addFinishedBoards = (boards: FinishedBoardsInput) =>
  request<void>('/api/finished-boards', send('POST', boards))
export const takeOutBoard = (id: string, leave: { reason: LeaveReason; date: string; note: string | null }) =>
  request<void>(`${finishedPath(id)}/leave`, send('PUT', leave))
export const putBackBoard = (id: string) => request<void>(`${finishedPath(id)}/leave`, { method: 'DELETE' })
export const deleteFinishedBoard = (id: string) => request<void>(finishedPath(id), { method: 'DELETE' })
export const getBalance = () => request<Balance>('/api/balance')
/** What was sold in a year, or in the last year that has sales. */
export const getSales = (year?: number) => request<Sales>(`/api/sales${year ? `?year=${year}` : ''}`)
const salePath = (id: string) => `/api/sales/${encodeURIComponent(id)}`
export const addSale = (sale: SaleInput) => request<void>('/api/sales', send('POST', sale))
export const updateSale = (id: string, details: SaleDetails) => request<void>(salePath(id), send('PUT', details))
/** Also puts its boards back in stock. */
export const deleteSale = (id: string) => request<void>(salePath(id), { method: 'DELETE' })
export const placeParts = (id: string, placements: Placement[]) =>
  request<AssemblyRun>(`${runPath(id)}/place`, send('POST', { placements }))
export const unplaceParts = (id: string, placements: Placement[]) =>
  request<AssemblyRun>(`${runPath(id)}/unplace`, send('POST', { placements }))
export const arrangeSteps = (id: string, steps: Pick<AssemblyStep, 'id' | 'phaseId'>[]) =>
  request<AssemblyRun>(`${runPath(id)}/order`, send('PUT', { steps }))
/** Replaces the phases of a run, in their new order. Those that aren't in the list are removed. */
export const changePhases = (id: string, phases: PhaseChange[]) =>
  request<AssemblyRun>(`${runPath(id)}/phases`, send('PUT', { phases }))
/** Uses a substitute for the boards on which the step is still open. */
export const usePart = (id: string, stepId: string, partId: string) =>
  request<AssemblyRun>(`${runPath(id)}/steps/${encodeURIComponent(stepId)}/part`, send('PUT', { partId }))
/** Saves how a test went, or that other work is done. A failed test sets the board aside. Null removes the result. */
export const checkBoard = (id: string, phaseId: string, board: number, passed: boolean | null) =>
  request<AssemblyRun>(`${runPath(id)}/phases/${encodeURIComponent(phaseId)}/boards/${board}`, send('PUT', { passed }))
/** Null if there is no picture of the board. The format is up to the app, so the server doesn't check it. */
const readDrawing = async (path: string) => {
  const { data } = await request<{ data: string | null }>(`${path}/drawing`)
  return data === null ? null : (JSON.parse(data) as Drawing)
}
export const getDrawing = (runId: string) => readDrawing(runPath(runId))
/** Gets the picture that was saved to the project from a run. */
export const getProjectDrawing = (projectId: string) => readDrawing(`/api/projects/${encodeURIComponent(projectId)}`)
/** Makes new runs of the project start with the phases, the mount order and the picture of this run. */
export const saveToProject = (runId: string) => request<void>(`${runPath(runId)}/save-to-project`, { method: 'POST' })
export const saveDrawing = (id: string, drawing: Drawing) =>
  request<void>(`${runPath(id)}/drawing`, send('PUT', { data: JSON.stringify(drawing) }))
export const deleteRun = (id: string) => request<void>(runPath(id), { method: 'DELETE' })
export const matchBom = (vendor: string, lines: { partNumber: string | null; links: string[] }[]) =>
  request<BomMatches>('/api/projects/match', send('POST', { vendor, lines }))
export const listLocations = () => request<Location[]>('/api/locations')
export const getLocation = (name: string) =>
  request<LocationContents>(`/api/locations/contents?${new URLSearchParams({ name })}`)
export const listVendors = () => request<Vendor[]>('/api/vendors')
const vendorKey = (vendor: string) => `/api/settings/vendor-keys/${encodeURIComponent(vendor)}`
export const getVendorKey = (vendor: string) => request<VendorKey>(vendorKey(vendor))
export const saveVendorKey = (vendor: string, token: string, secret: string) =>
  request<VendorKey>(vendorKey(vendor), send('PUT', { token, secret }))
export const deleteVendorKey = (vendor: string) => request<void>(vendorKey(vendor), { method: 'DELETE' })
export const getPriceSettings = () => request<PriceSettings>('/api/settings/prices')
export const savePriceSettings = (settings: PriceSettings) =>
  request<PriceSettings>('/api/settings/prices', send('PUT', settings))
export const getPhaseSettings = () => request<PhaseSettings>('/api/settings/phases')
export const savePhaseSettings = (settings: PhaseSettings) =>
  request<PhaseSettings>('/api/settings/phases', send('PUT', settings))

export const messagesOf = (error: unknown) =>
  error instanceof ApiError ? error.messages : ['Something went wrong. Try again.']

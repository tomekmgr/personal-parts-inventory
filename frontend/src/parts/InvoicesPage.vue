<script setup lang="ts">
import { CalendarCheckIcon, SaveIcon, XIcon } from '@lucide/vue'
import { computed, nextTick, ref, useTemplateRef } from 'vue'
import { useRouter } from 'vue-router'
import {
  dateInvoiceItems,
  getPriceSettings,
  importInvoices,
  messagesOf,
  readInvoices,
  type InvoiceItem,
  type PriceSettings,
  type ReadInvoices,
} from '../api'
import { priceText } from '../cost'
import { tme } from '../vendors'
import { amountText } from './units'
import { readInvoiceFile, withoutVat, type InvoiceLine } from './invoices'

interface Row {
  line: InvoiceLine
  found: ReadInvoices['items'][number]
  selected: boolean
  quantity: number | ''
  location: string
}

/** Something on the invoice that isn't a part, such as delivery. */
interface CostRow {
  line: InvoiceLine
  selected: boolean
  amount: number
}

interface Invoice {
  number: string
  issued: string
  orders: string
  rows: Row[]
  costs: CostRow[]
}

const router = useRouter()
const invoices = ref<Invoice[] | null>(null)
const alreadyAdded = ref(0)
/** Items that were imported before, and whose date isn't that of their invoice. */
const misdated = ref<InvoiceLine[]>([])
const datesFixed = ref(false)
const problem = ref<string | null>(null)
const settings = ref<PriceSettings | null>(null)
const busy = ref<'read' | 'import' | 'dates' | null>(null)
const errors = ref<string[]>([])
const errorBox = useTemplateRef('errorBox')

const selected = computed(() => invoices.value?.flatMap((i) => i.rows.filter((r) => r.selected)) ?? [])
const selectedCosts = computed(() => invoices.value?.flatMap((i) => i.costs.filter((c) => c.selected)) ?? [])

const count = (amount: number, one: string) => `${amount} ${amount === 1 ? one : `${one}s`}`
const nameOf = ({ found }: Row) => (found.existing ?? found.newPart)!

/** The part's cost is in another currency, so this price can't be averaged with it. */
function otherCurrency({ line, found: { existing } }: Row) {
  const differs = existing?.quantityInStock && existing.averageCost !== null && existing.costCurrency !== line.currency
  return differs ? existing.costCurrency : null
}

const convert = (grossPrice: number) =>
  settings.value!.includeVat ? grossPrice : withoutVat(grossPrice, settings.value!.vatRate!)

const priceOf = (row: Row) =>
  row.line.grossPrice === null || !row.line.currency || otherCurrency(row) ? null : convert(row.line.grossPrice)

/** Null if the file has something else, so that the server takes today. */
const dateOf = ({ issued }: InvoiceLine) => (/^\d{4}-\d{2}-\d{2}$/.test(issued) ? issued : null)

/** The part was counted after this invoice, so its stock can include these pieces. */
const maybeCounted = ({ line, found: { existing } }: Row) =>
  !!existing?.quantityInStock && line.issued <= existing.createdAt.slice(0, 10)

/** Null if nothing speaks against adding the pieces. */
function doubtAbout(row: Row) {
  if (row.found.scanned) return `${row.found.scanned.toLocaleString()} of this order added by scanning`
  if (maybeCounted(row)) return 'Older than the part in your inventory. Its stock may include these pieces.'
  if (row.line.quantity === null) return 'Not a whole number of pieces.'
  return null
}

async function run(action: 'read' | 'import' | 'dates', work: () => Promise<void>) {
  busy.value = action
  errors.value = []
  try {
    await work()
  } catch (error) {
    await fail(messagesOf(error))
  } finally {
    busy.value = null
  }
}

async function fail(messages: string[]) {
  errors.value = messages
  await nextTick()
  errorBox.value?.focus()
}

const itemOf = (line: InvoiceLine): InvoiceItem => ({
  invoiceNumber: line.invoiceNumber,
  itemNumber: line.itemNumber,
  orderNumber: line.orderNumber,
  sku: line.sku,
  manufacturerPartNumber: line.manufacturerPartNumber,
  manufacturer: line.manufacturer,
  description: line.description,
})

async function readFile(event: Event) {
  const file = (event.target as HTMLInputElement).files?.[0]
  if (!file) return
  await run('read', async () => {
    invoices.value = null
    misdated.value = []
    datesFixed.value = false
    const lines = readInvoiceFile(await file.text())
    if (!lines) {
      return fail(["This isn't a CSV file with TME invoices. Set TME's website to English before you download it."])
    }
    if (!lines.length) return fail(['This file lists no parts.'])
    const parts = lines.filter((line) => !line.isDelivery)
    const deliveries = lines.filter((line) => line.isDelivery && line.quantity && line.grossPrice && line.currency)
    const [read, prices] = await Promise.all([
      readInvoices(
        tme,
        parts.map(itemOf),
        deliveries.map(({ invoiceNumber, itemNumber }) => ({ invoiceNumber, itemNumber })),
      ),
      getPriceSettings(),
    ])
    settings.value = prices
    problem.value = read.problem
    show(
      parts.map((line, index) => toRow(line, read.items[index]!)),
      deliveries.filter((_, index) => !read.costsAddedBefore[index]),
    )
  })
}

function toRow(line: InvoiceLine, found: Row['found']): Row {
  const left = (line.quantity ?? 0) - found.scanned
  const row = {
    line,
    found,
    selected: false,
    quantity: left > 0 ? left : (line.quantity ?? ('' as const)),
    location: found.existing?.location ?? '',
  }
  return { ...row, selected: doubtAbout(row) === null }
}

/** Groups what isn't added yet by invoice, newest first. */
function show(rows: Row[], deliveries: InvoiceLine[]) {
  const fresh = rows.filter((row) => !row.found.addedBefore)
  alreadyAdded.value = rows.length - fresh.length
  misdated.value = rows
    .filter(({ line, found }) => found.boughtOn && dateOf(line) && found.boughtOn !== line.issued)
    .map((row) => row.line)
  const freshLines = [...fresh.map((row) => row.line), ...deliveries]
  invoices.value = [...new Set(freshLines.map((line) => line.invoiceNumber))]
    .map((number) => {
      const lines = freshLines.filter((line) => line.invoiceNumber === number)
      const orders = [...new Set(lines.map((line) => line.orderNumber))].join(', ')
      // Delivery of parts that don't count as spending would say little on its own.
      const counts = rows.some(
        ({ line, found, selected }) =>
          line.invoiceNumber === number && (selected || found.addedBefore || found.scanned > 0),
      )
      const costs = deliveries
        .filter((line) => line.invoiceNumber === number)
        .map((line) => ({ line, selected: counts, amount: convert(line.grossPrice!) * line.quantity! }))
      return {
        number,
        issued: lines[0]!.issued,
        orders,
        rows: fresh.filter((row) => row.line.invoiceNumber === number),
        costs,
      }
    })
    .sort((a, b) => b.issued.localeCompare(a.issued) || b.number.localeCompare(a.number))
}

function selectAll(invoice: Invoice, on: boolean) {
  for (const row of rowsOf(invoice)) row.selected = on
}

const rowsOf = (invoice: Invoice) => [...invoice.rows, ...invoice.costs]

const fixDates = () =>
  run('dates', async () => {
    await dateInvoiceItems(
      misdated.value.map(({ invoiceNumber, itemNumber, issued }) => ({ invoiceNumber, itemNumber, issuedOn: issued })),
    )
    misdated.value = []
    datesFixed.value = true
  })

const saveLabel = computed(() => {
  const costs = selectedCosts.value.length ? count(selectedCosts.value.length, 'delivery cost') : ''
  if (!selected.value.length && costs) return `Add ${costs}`
  return `Add ${count(selected.value.length, 'item')} to stock${costs ? ` and ${costs}` : ''}`
})

const save = () =>
  run('import', async () => {
    await importInvoices(
      tme,
      selected.value.map((row) => {
        const price = priceOf(row)
        return {
          item: itemOf(row.line),
          partId: row.found.existing?.id ?? null,
          newPart: row.found.newPart,
          quantity: Number(row.quantity),
          location: row.location.trim() || null,
          unitPrice: price,
          currency: price === null ? null : row.line.currency,
          issuedOn: dateOf(row.line),
          paidQuantity: Math.max(Number(row.quantity), (row.line.quantity ?? 0) - row.found.scanned),
        }
      }),
      selectedCosts.value.map(({ line, amount }) => ({
        invoiceNumber: line.invoiceNumber,
        itemNumber: line.itemNumber,
        name: `Delivery, ${tme} invoice ${line.invoiceNumber}`,
        amount,
        currency: line.currency,
        issuedOn: dateOf(line),
      })),
    )
    await router.push('/parts')
  })
</script>

<template>
  <h1>Import TME invoices</h1>

  <div v-if="errors.length" ref="errorBox" class="errors" role="alert" tabindex="-1">
    <p v-for="message in errors" :key="message">{{ message }}</p>
  </div>

  <label>
    CSV file with invoices
    <input type="file" accept=".csv,text/csv" aria-describedby="file-help" :disabled="busy !== null" @change="readFile" />
  </label>
  <p id="file-help" class="muted">
    Download it from the list of invoices in your account on TME's website, in English. It can hold several invoices.
    You choose what to add.
  </p>
  <p v-if="busy === 'read'" class="muted" role="status">Finding the parts…</p>

  <form v-if="invoices" @submit.prevent="save">
    <p v-if="alreadyAdded" class="notice" role="status">
      {{ count(alreadyAdded, 'item') }} of this file {{ alreadyAdded === 1 ? 'is' : 'are' }} left out, because you
      imported {{ alreadyAdded === 1 ? 'it' : 'them' }} before.
    </p>
    <div v-if="misdated.length" class="notice">
      <p>
        {{ count(misdated.length, 'item') }} that you imported before {{ misdated.length === 1 ? 'counts' : 'count' }} as
        bought on another day than the date of the invoice.
      </p>
      <button type="button" :disabled="busy !== null" @click="fixDates"><CalendarCheckIcon /> Use the dates of the invoices</button>
    </div>
    <p v-if="datesFixed" class="notice" role="status">The imported items have the dates of their invoices now.</p>
    <p v-if="problem" class="notice">
      {{ problem }} New parts will only have the details from the file. You can add more later.
    </p>

    <template v-if="invoices.length">
      <p class="muted">
        <template v-if="settings!.includeVat">Prices are with VAT, like in the file.</template>
        <template v-else>
          Prices are without VAT. The app took {{ settings!.vatRate }}% off the prices in the file.
        </template>
        You can change this in <RouterLink to="/settings">Settings</RouterLink>.
      </p>

      <table class="parts import">
        <thead>
          <tr>
            <th scope="col"><span class="visually-hidden">Add</span></th>
            <th scope="col">Part</th>
            <th scope="col" class="number">In stock</th>
            <th scope="col" class="number">Paid each</th>
            <th scope="col">Location</th>
            <th scope="col">Pieces to add</th>
          </tr>
        </thead>
        <tbody v-for="invoice in invoices" :key="invoice.number">
          <tr class="group">
            <td>
              <input
                type="checkbox"
                :checked="rowsOf(invoice).every((r) => r.selected)"
                :indeterminate="rowsOf(invoice).some((r) => r.selected) && !rowsOf(invoice).every((r) => r.selected)"
                :aria-label="`Add everything on invoice ${invoice.number}`"
                @change="selectAll(invoice, ($event.target as HTMLInputElement).checked)"
              />
            </td>
            <th scope="rowgroup" colspan="5">
              Invoice {{ invoice.number }}
              <span class="muted">{{ invoice.issued }} · order {{ invoice.orders }}</span>
            </th>
          </tr>
          <tr v-for="row in invoice.rows" :key="row.line.itemNumber">
            <td><input v-model="row.selected" type="checkbox" :aria-label="`Add ${row.line.sku}`" /></td>
            <td class="part">
              <RouterLink v-if="row.found.existing" :to="`/parts/${row.found.existing.id}`">{{ nameOf(row).name }}</RouterLink>
              <strong v-else>{{ nameOf(row).name }}</strong>
              <span class="muted">
                <span class="code">{{ nameOf(row).manufacturerPartNumber }}</span>
                {{ nameOf(row).manufacturer }}
              </span>
              <span v-if="row.found.existing?.unit" class="muted">
                Each piece adds {{ amountText(row.found.existing.packSize, row.found.existing) }}
              </span>
              <span v-if="doubtAbout(row)" class="doubt">{{ doubtAbout(row) }}</span>
            </td>
            <td data-label="In stock" class="number">
              {{ row.found.existing ? amountText(row.found.existing.quantityInStock, row.found.existing) : 'New' }}
            </td>
            <td data-label="Paid each" class="number">
              <template v-if="priceOf(row) !== null">{{ priceText(priceOf(row)!, row.line.currency) }}</template>
              <span v-else class="muted">{{ otherCurrency(row) ? `Estimate, cost is in ${otherCurrency(row)}` : 'Estimate' }}</span>
            </td>
            <td data-label="Location">
              <input
                v-model="row.location"
                maxlength="100"
                placeholder="Drawer 3"
                :disabled="!row.selected"
                :aria-label="`Location of ${row.line.sku}`"
              />
            </td>
            <td data-label="Pieces to add">
              <input
                v-model="row.quantity"
                type="number"
                required
                min="1"
                max="2147483647"
                step="1"
                :disabled="!row.selected"
                :aria-label="`Pieces of ${row.line.sku} to add`"
              />
            </td>
          </tr>
          <tr v-for="cost in invoice.costs" :key="cost.line.itemNumber">
            <td>
              <input
                v-model="cost.selected"
                type="checkbox"
                :aria-label="`Add the delivery of invoice ${invoice.number}`"
              />
            </td>
            <td class="part">
              <strong>Delivery</strong>
              <span class="muted">Counts as spending, not as stock.</span>
            </td>
            <td></td>
            <td data-label="Paid" class="number">{{ priceText(cost.amount, cost.line.currency) }}</td>
            <td colspan="2"></td>
          </tr>
        </tbody>
      </table>
      <p class="muted">Used some already? Enter how many are left. All that you paid for still count as spending.</p>
      <div class="buttons end">
        <button type="submit" class="primary" :disabled="busy !== null || !(selected.length + selectedCosts.length)">
          <SaveIcon />
          {{ busy === 'import' ? 'Adding…' : saveLabel }}
        </button>
        <RouterLink to="/parts" class="button"><XIcon /> Cancel</RouterLink>
      </div>
    </template>
  </form>
</template>

<script setup lang="ts">
import { computed, nextTick, ref, useTemplateRef } from 'vue'
import { useRouter } from 'vue-router'
import {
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
import { readInvoiceFile, withoutVat, type InvoiceLine } from './invoices'

interface Row {
  line: InvoiceLine
  found: ReadInvoices['items'][number]
  selected: boolean
  quantity: number | ''
  location: string
}

interface Invoice {
  number: string
  issued: string
  orders: string
  rows: Row[]
}

const router = useRouter()
const invoices = ref<Invoice[] | null>(null)
const alreadyAdded = ref(0)
const problem = ref<string | null>(null)
const settings = ref<PriceSettings | null>(null)
const busy = ref<'read' | 'import' | null>(null)
const errors = ref<string[]>([])
const errorBox = useTemplateRef('errorBox')

const selected = computed(() => invoices.value?.flatMap((i) => i.rows.filter((r) => r.selected)) ?? [])

const count = (amount: number, one: string) => `${amount} ${amount === 1 ? one : `${one}s`}`
const nameOf = ({ found }: Row) => (found.existing ?? found.newPart)!

/** The part's cost is in another currency, so this price can't be averaged with it. */
function otherCurrency({ line, found: { existing } }: Row) {
  const differs = existing?.quantityInStock && existing.averageCost !== null && existing.costCurrency !== line.currency
  return differs ? existing.costCurrency : null
}

const priceOf = (row: Row) =>
  row.line.grossPrice === null || !row.line.currency || otherCurrency(row)
    ? null
    : settings.value!.includeVat
      ? row.line.grossPrice
      : withoutVat(row.line.grossPrice, settings.value!.vatRate!)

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

async function run(action: 'read' | 'import', work: () => Promise<void>) {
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
    const lines = readInvoiceFile(await file.text())
    if (!lines) {
      return fail(["This isn't a CSV file with TME invoices. Set TME's website to English before you download it."])
    }
    if (!lines.length) return fail(['This file lists no parts.'])
    const [read, prices] = await Promise.all([readInvoices(tme, lines.map(itemOf)), getPriceSettings()])
    settings.value = prices
    problem.value = read.problem
    show(lines.map((line, index) => toRow(line, read.items[index]!)))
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
function show(rows: Row[]) {
  const fresh = rows.filter((row) => !row.found.addedBefore)
  alreadyAdded.value = rows.length - fresh.length
  invoices.value = [...new Set(fresh.map((row) => row.line.invoiceNumber))]
    .map((number) => {
      const rows = fresh.filter((row) => row.line.invoiceNumber === number)
      const orders = [...new Set(rows.map((row) => row.line.orderNumber))].join(', ')
      return { number, issued: rows[0]!.line.issued, orders, rows }
    })
    .sort((a, b) => b.issued.localeCompare(a.issued) || b.number.localeCompare(a.number))
}

function selectAll(invoice: Invoice, on: boolean) {
  for (const row of invoice.rows) row.selected = on
}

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
        }
      }),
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
                :checked="invoice.rows.every((r) => r.selected)"
                :indeterminate="invoice.rows.some((r) => r.selected) && !invoice.rows.every((r) => r.selected)"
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
              <span v-if="doubtAbout(row)" class="doubt">{{ doubtAbout(row) }}</span>
            </td>
            <td data-label="In stock" class="number">
              {{ row.found.existing ? row.found.existing.quantityInStock.toLocaleString() : 'New' }}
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
        </tbody>
      </table>
      <p class="muted">Used some already? Enter how many are left.</p>
      <div class="buttons end">
        <button type="submit" class="primary" :disabled="busy !== null || !selected.length">
          {{ busy === 'import' ? 'Adding…' : `Add ${count(selected.length, 'item')} to stock` }}
        </button>
        <RouterLink to="/parts" class="button">Cancel</RouterLink>
      </div>
    </template>
  </form>
</template>

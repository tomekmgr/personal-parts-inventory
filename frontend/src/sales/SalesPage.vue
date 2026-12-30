<script setup lang="ts">
import { PencilIcon, PlusIcon, RotateCwIcon, SaveIcon, Trash2Icon, XIcon } from '@lucide/vue'
import { computed, onMounted, reactive, ref, useTemplateRef } from 'vue'
import { useRoute } from 'vue-router'
import {
  addSale,
  deleteSale,
  getSales,
  listFinishedBoards,
  listProjects,
  messagesOf,
  updateSale,
  type FinishedBoard,
  type ProjectSummary,
  type Sale,
  type SaleDetails,
  type Sales,
} from '../api'
import { costText, dateText, priceText, today, usualCurrency } from '../cost'
import { stockByProject } from '../finished/stock'
import VatNote from '../settings/VatNote.vue'

const route = useRoute()

const sales = ref<Sales | null>(null)
/** Null until they are loaded. */
const boards = ref<FinishedBoard[] | null>(null)
const projects = ref<ProjectSummary[]>([])
const errors = ref<string[]>([])
const busy = ref(false)

const emptyDetails = () => ({
  soldOn: today(),
  unitPrice: '' as number | '',
  currency: usualCurrency,
  fee: '' as number | '',
  note: '',
})
const added = reactive({ project: '', quantity: 1 as number | '', ...emptyDetails() })
const edited = reactive(emptyDetails())
const editing = ref<Sale | null>(null)
const editErrors = ref<string[]>([])
const editDialog = useTemplateRef('editDialog')
const removing = ref<Sale | null>(null)
const removeDialog = useTemplateRef('removeDialog')

const stocks = computed(() => stockByProject(boards.value ?? []))
const withoutPrice = computed(() => projects.value.find((project) => project.id === added.project && !project.sellPrice))
const chosen = computed(() => stocks.value.find((stock) => stock.key === added.project))

const textOf = (totals: Sales['income']) => costText({ totals, isEstimated: false })
const count = (amount: number) => `${amount.toLocaleString()} ${amount === 1 ? 'board' : 'boards'}`
const isLoss = (profit: Sales['profit']) => profit.some((total) => total.amount < 0)
/** A board without a known price can only make the profit smaller. */
const profitText = ({ profit, cost }: Pick<Sale, 'profit' | 'cost'>) =>
  `${cost.withoutPrice ? 'at most ' : cost.isEstimated ? 'about ' : ''}${textOf(profit)}`
const incomeOf = ({ quantity, unitPrice, currency }: Sale) => ({ amount: quantity * unitPrice, currency })

const months = computed(() => {
  const byMonth = new Map<string, Sale[]>()
  for (const sale of sales.value?.entries ?? []) {
    const month = sale.soldOn.slice(0, 7)
    byMonth.set(month, [...(byMonth.get(month) ?? []), sale])
  }
  return [...byMonth].map(([month, entries]) => {
    const income = new Map<string, number>()
    for (const { amount, currency } of entries.map(incomeOf)) income.set(currency, (income.get(currency) ?? 0) + amount)
    return {
      month,
      name: new Date(`${month}-01T00:00:00`).toLocaleDateString('en', { month: 'long', year: 'numeric' }),
      entries,
      boards: entries.reduce((sum, sale) => sum + sale.quantity, 0),
      income: textOf([...income].sort().map(([currency, amount]) => ({ currency, amount }))),
    }
  })
})

async function load(year?: number) {
  try {
    ;[sales.value, projects.value, boards.value] = await Promise.all([getSales(year), listProjects(), listFinishedBoards()])
    errors.value = []
  } catch (error) {
    errors.value = messagesOf(error)
  }
}

/** Returns what went wrong. Empty if nothing did. */
async function run(work: () => Promise<void>) {
  busy.value = true
  try {
    await work()
    return []
  } catch (error) {
    return messagesOf(error)
  } finally {
    busy.value = false
  }
}

const yearOf = (date: string) => Number(date.slice(0, 4))

const detailsOf = ({ soldOn, unitPrice, currency, fee, note }: ReturnType<typeof emptyDetails>): SaleDetails => ({
  soldOn,
  unitPrice: Number(unitPrice),
  currency,
  fee: fee === '' ? null : fee,
  note: note.trim() || null,
})

/** Suggests the sell price of the project. */
function suggestPrice() {
  const price = projects.value.find((project) => project.id === added.project)?.sellPrice
  added.unitPrice = price?.amount ?? ''
  added.currency = price?.currency ?? usualCurrency
}

async function add() {
  const { projectId, projectName } = chosen.value!
  const failed = await run(() =>
    addSale({ projectId, projectName, quantity: Number(added.quantity), details: detailsOf(added) }),
  )
  if (failed.length) {
    errors.value = failed
    return
  }
  // The date stays, because several sales are often entered in a row.
  Object.assign(added, { ...emptyDetails(), project: '', quantity: 1, soldOn: added.soldOn })
  await load(yearOf(added.soldOn))
}

function edit(sale: Sale) {
  const { soldOn, unitPrice, currency, fee, note } = sale
  Object.assign(edited, { soldOn, unitPrice, currency, fee: fee || '', note: note ?? '' })
  editing.value = sale
  editErrors.value = []
  editDialog.value?.showModal()
}

async function saveEdited() {
  const { id } = editing.value!
  editErrors.value = await run(() => updateSale(id, detailsOf(edited)))
  if (editErrors.value.length) return
  editDialog.value?.close()
  await load(yearOf(edited.soldOn))
}

function askToRemove(sale: Sale) {
  removing.value = sale
  removeDialog.value?.showModal()
}

async function remove() {
  const { id } = removing.value!
  const failed = await run(() => deleteSale(id))
  removeDialog.value?.close()
  await load(sales.value?.year)
  if (failed.length) errors.value = failed
}

onMounted(async () => {
  await load()
  const asked = stocks.value.find((stock) => stock.key === route.query.project)
  if (asked && !added.project) {
    added.project = asked.key
    suggestPrice()
  }
})
</script>

<template>
  <h1>Sales</h1>
  <p class="muted">
    A sale takes the oldest <RouterLink to="/finished">finished boards</RouterLink> of a project out of stock.
    <VatNote />
  </p>

  <div v-if="errors.length" class="errors" role="alert">
    <p v-for="message in errors" :key="message">{{ message }}</p>
    <button v-if="!sales" type="button" @click="load()"><RotateCwIcon /> Try again</button>
  </div>

  <form v-if="stocks.length" class="purchase sale" aria-label="Add a sale" @submit.prevent="add">
    <label>
      Project
      <select v-model="added.project" required @change="suggestPrice">
        <option value="" disabled>Choose what you sold</option>
        <option v-for="stock in stocks" :key="stock.key" :value="stock.key">
          {{ stock.projectName }} ({{ stock.boards.length }} in stock)
        </option>
      </select>
    </label>
    <label>Sold on <input v-model="added.soldOn" type="date" required min="2000-01-01" :max="today()" /></label>
    <label>
      Boards
      <input v-model="added.quantity" type="number" required min="1" :max="chosen?.boards.length" step="1" />
    </label>
    <label>
      Price per board
      <input v-model="added.unitPrice" type="number" required min="0" max="999999999" step="any" />
    </label>
    <label>
      Currency
      <input
        v-model="added.currency"
        required
        class="currency"
        maxlength="3"
        pattern="[A-Za-z]{3}"
        title="A three-letter code, such as EUR"
        placeholder="EUR"
      />
    </label>
    <label>
      Commission, shipping
      <input v-model="added.fee" type="number" min="0" max="999999999" step="any" placeholder="For the whole sale" />
    </label>
    <label class="note">
      Note <input v-model="added.note" maxlength="500" placeholder="Such as who bought it" />
    </label>
    <button type="submit" class="primary" :disabled="busy"><PlusIcon /> Add sale</button>
    <p v-if="withoutPrice" class="muted hint">
      {{ withoutPrice.name }} has no sell price yet.
      <RouterLink :to="`/projects/${withoutPrice.id}?tab=costs`">Set it in the project</RouterLink>, and the price is filled in here next
      time.
    </p>
  </form>
  <p v-else-if="boards">
    There is nothing to sell now. Finish a board in an assembly run, or add those that you have to the
    <RouterLink to="/finished">finished boards</RouterLink>.
  </p>

  <template v-if="sales?.years.length">
    <div class="year">
      <label>
        Year
        <select :value="sales.year" @change="load(Number(($event.target as HTMLSelectElement).value))">
          <option v-if="!sales.years.includes(sales.year)" :value="sales.year">{{ sales.year }}</option>
          <option v-for="year in sales.years" :key="year" :value="year">{{ year }}</option>
        </select>
      </label>
      <span v-if="!sales.entries.length" class="muted">Nothing sold in {{ sales.year }}.</span>
    </div>
    <dl v-if="sales.entries.length" class="sums">
      <div>
        <dt>Sold</dt>
        <dd>{{ count(sales.boards) }}</dd>
      </div>
      <div>
        <dt>Buyers paid</dt>
        <dd>{{ textOf(sales.income) }}</dd>
      </div>
      <div v-if="sales.fees.length">
        <dt>Commission, shipping</dt>
        <dd>{{ textOf(sales.fees) }}</dd>
      </div>
      <div>
        <dt>Cost of the boards</dt>
        <dd>{{ costText(sales.cost) || 'Unknown' }}</dd>
      </div>
      <div>
        <dt>Profit</dt>
        <dd :class="{ out: isLoss(sales.profit) }">{{ profitText(sales) }}</dd>
      </div>
    </dl>

    <details v-for="(month, index) in months" :key="month.month" class="month" :open="index === 0">
      <summary>
        {{ month.name }} <span class="muted">{{ count(month.boards) }}, {{ month.income }}</span>
      </summary>
      <table class="parts">
        <thead>
          <tr>
            <th scope="col">Date</th>
            <th scope="col">Sold</th>
            <th scope="col" class="number">Buyer paid</th>
            <th scope="col" class="number">Profit</th>
            <th scope="col"><span class="visually-hidden">Actions</span></th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="sale in month.entries" :key="sale.id">
            <td data-label="Date">{{ dateText(sale.soldOn) }}</td>
            <td class="part">
              <RouterLink v-if="sale.projectId" :to="`/projects/${sale.projectId}`">{{ sale.projectName }}</RouterLink>
              <strong v-else>{{ sale.projectName }}</strong>
              <span class="muted">
                {{ sale.quantity.toLocaleString() }} × {{ priceText(sale.unitPrice, sale.currency)
                }}<template v-if="sale.note">. {{ sale.note }}</template>
              </span>
            </td>
            <td data-label="Buyer paid" class="number">{{ textOf([incomeOf(sale)]) }}</td>
            <td data-label="Profit" class="number">
              <span :class="{ out: isLoss(sale.profit) }">{{ profitText(sale) }}</span>
              <span class="more">
                Cost {{ costText(sale.cost) || 'unknown'
                }}<template v-if="sale.fee">, commission and shipping {{ textOf([{ amount: sale.fee, currency: sale.currency }]) }}</template>
              </span>
            </td>
            <td class="actions">
              <button
                type="button"
                class="quiet"
                :aria-label="`Edit the sale of ${sale.projectName} on ${dateText(sale.soldOn)}`"
                @click="edit(sale)"
              >
                <PencilIcon />
                Edit
              </button>
              <button
                type="button"
                class="quiet"
                :aria-label="`Remove the sale of ${sale.projectName} on ${dateText(sale.soldOn)}`"
                @click="askToRemove(sale)"
              >
                <Trash2Icon />
                Remove
              </button>
            </td>
          </tr>
        </tbody>
      </table>
    </details>
  </template>
  <div v-else-if="sales" class="empty"><p>Nothing sold yet.</p></div>
  <p v-else-if="!errors.length" class="muted">Loading sales…</p>

  <dialog ref="editDialog" aria-labelledby="edit-title" @close="editing = null">
    <h2 id="edit-title">Edit the sale of {{ editing && count(editing.quantity) }}, {{ editing?.projectName }}</h2>
    <p class="muted">To change how many boards you sold, remove the sale and add it again.</p>
    <div v-if="editErrors.length" class="errors" role="alert">
      <p v-for="message in editErrors" :key="message">{{ message }}</p>
    </div>
    <form class="stack" @submit.prevent="saveEdited">
      <label>Sold on <input v-model="edited.soldOn" type="date" required min="2000-01-01" :max="today()" /></label>
      <label>
        Price per board
        <input v-model="edited.unitPrice" type="number" required min="0" max="999999999" step="any" />
      </label>
      <label>
        Currency
        <input
          v-model="edited.currency"
          required
          class="currency"
          maxlength="3"
          pattern="[A-Za-z]{3}"
          title="A three-letter code, such as EUR"
        />
      </label>
      <label>
        Commission, shipping
        <input v-model="edited.fee" type="number" min="0" max="999999999" step="any" placeholder="For the whole sale" />
      </label>
      <label>Note <input v-model="edited.note" maxlength="500" /></label>
      <div class="buttons">
        <button type="submit" class="primary" :disabled="busy"><SaveIcon /> Save</button>
        <button type="button" @click="editDialog?.close()"><XIcon /> Cancel</button>
      </div>
    </form>
  </dialog>

  <dialog ref="removeDialog" aria-labelledby="remove-title" @close="removing = null">
    <h2 id="remove-title">Remove this sale?</h2>
    <p>
      {{ removing && count(removing.quantity) }} of {{ removing?.projectName }} will be in stock again. You can't undo this,
      but you can add the sale again.
    </p>
    <div class="buttons">
      <button type="button" class="danger" :disabled="busy" @click="remove"><Trash2Icon /> Remove sale</button>
      <button type="button" autofocus @click="removeDialog?.close()"><XIcon /> Cancel</button>
    </div>
  </dialog>
</template>

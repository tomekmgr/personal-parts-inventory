<script setup lang="ts">
import { PencilIcon, PlusIcon, RotateCwIcon, SaveIcon, Trash2Icon, XIcon } from '@lucide/vue'
import { computed, nextTick, onMounted, reactive, ref, useTemplateRef } from 'vue'
import {
  addExpense,
  changePurchaseDate,
  deleteSpending,
  getSpending,
  messagesOf,
  updateExpense,
  type Spending,
  type SpendingEntry,
} from '../api'
import { costText, dateText, priceText, today, usualCurrency } from '../cost'
import VatNote from '../settings/VatNote.vue'

const spending = ref<Spending | null>(null)
const errors = ref<string[]>([])
const busy = ref(false)

const empty = () => ({ date: today(), name: '', amount: '' as number | '', currency: usualCurrency })
const added = reactive(empty())
const nameField = useTemplateRef('nameField')

const edited = reactive(empty())
const editing = ref<SpendingEntry | null>(null)
const editErrors = ref<string[]>([])
const editDialog = useTemplateRef('editDialog')
const removing = ref<SpendingEntry | null>(null)
const removeDialog = useTemplateRef('removeDialog')

const textOf = (totals: Spending['totals']) => costText({ totals, isEstimated: false })

const months = computed(() => {
  const byMonth = new Map<string, SpendingEntry[]>()
  for (const entry of spending.value?.entries ?? []) {
    const month = entry.date.slice(0, 7)
    byMonth.set(month, [...(byMonth.get(month) ?? []), entry])
  }
  return [...byMonth].map(([month, entries]) => ({
    month,
    name: new Date(`${month}-01T00:00:00`).toLocaleDateString('en', { month: 'long', year: 'numeric' }),
    entries,
    total: textOf(addUp(entries)),
  }))
})

/** One total for each currency. */
function addUp(entries: SpendingEntry[]) {
  const totals = new Map<string, number>()
  for (const { amount, currency } of entries) totals.set(currency, (totals.get(currency) ?? 0) + amount)
  return [...totals].sort().map(([currency, amount]) => ({ currency, amount }))
}

async function load(year?: number) {
  try {
    spending.value = await getSpending(year)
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

async function add() {
  errors.value = await run(() => addExpense({ ...added, amount: Number(added.amount) }))
  if (errors.value.length) return
  // The date and currency stay, because several things are often entered in a row.
  added.name = added.amount = ''
  await load(yearOf(added.date))
  await nextTick()
  nameField.value?.focus()
}

function edit(entry: SpendingEntry) {
  const { date, name, amount, currency } = entry
  Object.assign(edited, { date, name, amount, currency })
  editing.value = entry
  editErrors.value = []
  editDialog.value?.showModal()
}

async function saveEdited() {
  const { id, purchase } = editing.value!
  editErrors.value = await run(() =>
    purchase ? changePurchaseDate(id, edited.date) : updateExpense(id, { ...edited, amount: Number(edited.amount) }),
  )
  if (editErrors.value.length) return
  editDialog.value?.close()
  await load(yearOf(edited.date))
}

function askToRemove(entry: SpendingEntry) {
  removing.value = entry
  removeDialog.value?.showModal()
}

async function remove() {
  const entry = removing.value!
  const failed = await run(() => deleteSpending(entry))
  removeDialog.value?.close()
  await load(spending.value?.year)
  if (failed.length) errors.value = failed
}

onMounted(() => load())
</script>

<template>
  <h1>Spending</h1>
  <p class="muted">
    What you paid for parts is here by itself, if you entered a price or imported an invoice. Add everything else, such as
    a tool or a roll of tubing. <VatNote />
  </p>

  <div v-if="errors.length" class="errors" role="alert">
    <p v-for="message in errors" :key="message">{{ message }}</p>
    <button v-if="!spending" type="button" @click="load()"><RotateCwIcon /> Try again</button>
  </div>

  <form class="purchase expense" aria-label="Add spending" @submit.prevent="add">
    <label>Date <input v-model="added.date" type="date" required min="2000-01-01" :max="today()" /></label>
    <label>
      Spent on
      <input ref="nameField" v-model="added.name" required maxlength="200" placeholder="Heat-shrink tubing, 10 m" />
    </label>
    <label>Amount <input v-model="added.amount" type="number" required min="0" max="999999999" step="any" /></label>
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
    <button type="submit" :disabled="busy"><PlusIcon /> Add</button>
  </form>

  <template v-if="spending?.entries.length || spending?.years.length">
    <div class="year">
      <label>
        Year
        <select :value="spending.year" @change="load(Number(($event.target as HTMLSelectElement).value))">
          <option v-if="!spending.years.includes(spending.year)" :value="spending.year">{{ spending.year }}</option>
          <option v-for="year in spending.years" :key="year" :value="year">{{ year }}</option>
        </select>
      </label>
      <span v-if="spending.totals.length">
        Spent in {{ spending.year }}: <strong>{{ textOf(spending.totals) }}</strong>
      </span>
      <span v-else class="muted">Nothing spent in {{ spending.year }}.</span>
    </div>

    <details v-for="(month, index) in months" :key="month.month" class="month" :open="index === 0">
      <summary>{{ month.name }} <span class="muted">{{ month.total }}</span></summary>
      <table class="parts">
        <thead>
          <tr>
            <th scope="col">Date</th>
            <th scope="col">Spent on</th>
            <th scope="col" class="number">Amount</th>
            <th scope="col"><span class="visually-hidden">Actions</span></th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="entry in month.entries" :key="entry.id">
            <td data-label="Date">{{ dateText(entry.date) }}</td>
            <td class="part">
              <RouterLink v-if="entry.purchase?.partId" :to="`/parts/${entry.purchase.partId}`">{{ entry.name }}</RouterLink>
              <strong v-else>{{ entry.name }}</strong>
              <span v-if="entry.purchase" class="muted">
                {{ entry.purchase.quantity.toLocaleString() }} ×
                {{ priceText(entry.purchase.unitPrice, entry.currency)
                }}<template v-if="!entry.purchase.partId">. The part is no longer in your inventory.</template>
              </span>
            </td>
            <td data-label="Amount" class="number">{{ textOf([entry]) }}</td>
            <td class="actions">
              <button type="button" class="quiet" :aria-label="`Edit ${entry.name}`" @click="edit(entry)"><PencilIcon /> Edit</button>
              <button type="button" class="quiet" :aria-label="`Remove ${entry.name}`" @click="askToRemove(entry)">
                <Trash2Icon />
                Remove
              </button>
            </td>
          </tr>
        </tbody>
      </table>
    </details>
  </template>
  <div v-else-if="spending" class="empty">
    <p>Nothing spent yet. Import an invoice, enter a price when you add parts, or add something above.</p>
  </div>
  <p v-else-if="!errors.length" class="muted">Loading spending…</p>

  <dialog ref="editDialog" aria-labelledby="edit-title" @close="editing = null">
    <h2 id="edit-title">Edit {{ editing?.name }}</h2>
    <div v-if="editErrors.length" class="errors" role="alert">
      <p v-for="message in editErrors" :key="message">{{ message }}</p>
    </div>
    <form class="stack" @submit.prevent="saveEdited">
      <label>Date <input v-model="edited.date" type="date" required min="2000-01-01" :max="today()" /></label>
      <template v-if="editing && !editing.purchase">
        <label>Spent on <input v-model="edited.name" required maxlength="200" /></label>
        <label>Amount <input v-model="edited.amount" type="number" required min="0" max="999999999" step="any" /></label>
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
      </template>
      <div class="buttons">
        <button type="submit" class="primary" :disabled="busy"><SaveIcon /> Save</button>
        <button type="button" @click="editDialog?.close()"><XIcon /> Cancel</button>
      </div>
    </form>
  </dialog>

  <dialog ref="removeDialog" aria-labelledby="remove-title" @close="removing = null">
    <h2 id="remove-title">Remove {{ removing?.name }}?</h2>
    <p>
      It no longer counts as spending.
      <template v-if="removing?.purchase">The pieces stay in stock, and the average cost of the part doesn't change.</template>
      You can't undo it.
    </p>
    <div class="buttons">
      <button type="button" class="danger" :disabled="busy" @click="remove"><Trash2Icon /> Remove spending</button>
      <button type="button" autofocus @click="removeDialog?.close()"><XIcon /> Cancel</button>
    </div>
  </dialog>
</template>

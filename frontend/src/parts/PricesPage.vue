<script setup lang="ts">
import { ArrowLeftIcon, RefreshCwIcon, RotateCwIcon, SaveIcon } from '@lucide/vue'
import { computed, nextTick, onMounted, ref, useTemplateRef } from 'vue'
import { correctCosts, listParts, listVendorPrices, messagesOf, type Part } from '../api'
import { listedPrice, priceText } from '../cost'
import { amountText } from './units'
import VatNote from '../settings/VatNote.vue'
import { tme } from '../vendors'

interface Row {
  part: Part
  amount: number | ''
  currency: string
}

const rows = ref<Row[] | null>(null)
const errors = ref<string[]>([])
const message = ref('')
const busy = ref<'tme' | 'save' | null>(null)
const errorBox = useTemplateRef('errorBox')

const amountOf = (row: Row) => (row.amount === '' ? null : row.amount)
const changed = computed(
  () =>
    rows.value?.filter(
      (row) =>
        amountOf(row) !== row.part.averageCost ||
        (row.amount !== '' && row.currency.toUpperCase() !== row.part.costCurrency),
    ) ?? [],
)

/** What the app calculates with now. */
function costNow(part: Part) {
  if (part.averageCost !== null) {
    return `${part.costIsEstimated ? 'about ' : ''}${priceText(part.averageCost, part.costCurrency!)}`
  }
  const vendor = listedPrice(part.vendors)
  return vendor ? `about ${priceText(vendor.unitPrice! / part.packSize, vendor.currency!)}` : 'No price'
}

const count = (amount: number) => `${amount} ${amount === 1 ? 'price' : 'prices'}`

async function load() {
  const parts = await listParts('')
  // Those that still need a price come first.
  parts.sort((a, b) => Number(a.averageCost !== null) - Number(b.averageCost !== null))
  rows.value = parts.map((part) => ({
    part,
    amount: part.averageCost ?? '',
    currency: part.costCurrency ?? listedPrice(part.vendors)?.currency ?? '',
  }))
}

async function run(action: 'tme' | 'save' | null, work: () => Promise<void>) {
  busy.value = action
  errors.value = []
  message.value = ''
  try {
    await work()
  } catch (error) {
    errors.value = messagesOf(error)
    await nextTick()
    errorBox.value?.focus()
  } finally {
    busy.value = null
  }
}

const fill = () =>
  run('tme', async () => {
    const prices = new Map((await listVendorPrices(tme)).map((price) => [price.partId, price]))
    let filled = 0
    for (const row of rows.value!) {
      const price = prices.get(row.part.id)
      if (!price || row.amount !== '') continue
      row.amount = price.amount
      row.currency = price.currency!
      filled++
    }
    const left = rows.value!.filter((row) => row.amount === '').length
    message.value = `Filled ${count(filled)}. ${left ? `${left} still empty. ` : ''}${filled ? 'Check them, then save.' : ''}`
  })

const save = () =>
  run('save', async () => {
    const costs = changed.value.map((row) => ({
      partId: row.part.id,
      amount: amountOf(row),
      currency: row.amount === '' ? null : row.currency,
    }))
    await correctCosts(costs)
    await load()
    message.value = `Saved ${count(costs.length)}.`
  })

onMounted(() => run(null, load))
</script>

<template>
  <h1>Prices</h1>

  <div v-if="errors.length" ref="errorBox" class="errors" role="alert" tabindex="-1">
    <p v-for="text in errors" :key="text">{{ text }}</p>
    <button v-if="!rows" type="button" @click="run(null, load)"><RotateCwIcon /> Try again</button>
  </div>

  <form v-if="rows?.length" @submit.prevent="save">
    <p>
      Enter what one piece of each part cost you. Parts that you leave empty are estimated from the vendor's price. New
      prices count for the boards you build from now on. <VatNote />
    </p>
    <div class="buttons">
      <button type="button" :disabled="busy !== null" @click="fill">
        <RefreshCwIcon />
        {{ busy === 'tme' ? 'Asking TME…' : 'Fill empty prices from TME' }}
      </button>
      <span role="status" class="muted">{{ message }}</span>
    </div>
    <p class="muted">TME's prices are today's, for as many pieces as you have in stock. You may have paid something else.</p>
    <table class="parts prices">
      <thead>
        <tr>
          <th scope="col">Part</th>
          <th scope="col" class="number">In stock</th>
          <th scope="col">Used now</th>
          <th scope="col">Cost per piece</th>
        </tr>
      </thead>
      <tbody>
        <tr v-for="row in rows" :key="row.part.id">
          <td class="part">
            <RouterLink :to="`/parts/${row.part.id}`">{{ row.part.name }}</RouterLink>
            <span class="muted code">{{ row.part.manufacturerPartNumber }}</span>
          </td>
          <td data-label="In stock" class="number">{{ amountText(row.part.quantityInStock, row.part) }}</td>
          <td data-label="Used now">{{ costNow(row.part) }}</td>
          <td data-label="Cost per piece">
            <span class="price">
              <input
                v-model="row.amount"
                type="number"
                min="0"
                max="999999999"
                step="any"
                :aria-label="`Cost of one ${row.part.name}`"
              />
              <input
                v-model="row.currency"
                :required="row.amount !== ''"
                class="currency"
                maxlength="3"
                pattern="[A-Za-z]{3}"
                title="A three-letter code, such as EUR"
                placeholder="EUR"
                :aria-label="`Currency for ${row.part.name}`"
              />
            </span>
            <span v-if="row.part.unit" class="muted">Per unit ({{ row.part.unit }})</span>
          </td>
        </tr>
      </tbody>
    </table>
    <div class="buttons end">
      <button type="submit" class="primary" :disabled="busy !== null || !changed.length">
        <SaveIcon />
        {{ busy === 'save' ? 'Saving…' : `Save ${changed.length ? count(changed.length) : 'prices'}` }}
      </button>
      <RouterLink to="/parts" class="button"><ArrowLeftIcon /> Back to parts</RouterLink>
    </div>
  </form>
  <p v-else-if="rows" class="empty">No parts yet.</p>
  <p v-else-if="!errors.length" class="muted">Loading parts…</p>
</template>

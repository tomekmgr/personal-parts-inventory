<script setup lang="ts">
import { ImportIcon, SearchIcon, XIcon } from '@lucide/vue'
import { computed, nextTick, onMounted, ref, useTemplateRef } from 'vue'
import { useRouter } from 'vue-router'
import { getVendorKey, importParts, lookUpParts, messagesOf, type PartInput } from '../api'
import { priceText } from '../cost'
import VatNote from '../settings/VatNote.vue'
import { tme } from '../vendors'
import { readPartList } from './partList'

interface Row {
  number: string
  matches: { part: PartInput; existingPartId: string | null }[]
  /** Index of the match to import, when the number fits several products. */
  chosen: number
  selected: boolean
  quantity: number | ''
  location: string
  /** What one piece cost. Empty to estimate it from TME's price. */
  paid: number | ''
}

const router = useRouter()
const list = ref('')
const rows = ref<Row[] | null>(null)
const busy = ref<'lookup' | 'import' | null>(null)
const errors = ref<string[]>([])
const needsKey = ref(false)
const errorBox = useTemplateRef('errorBox')

const listed = computed(() => readPartList(list.value))
const found = computed(() => rows.value?.filter((r) => r.matches.length) ?? [])
const missing = computed(() => rows.value?.filter((r) => !r.matches.length) ?? [])
const chosenMatch = (row: Row) => row.matches[row.chosen]!
const toImport = computed(() => found.value.filter((r) => r.selected && !chosenMatch(r).existingPartId))

function count(amount: number) {
  return `${amount} ${amount === 1 ? 'part' : 'parts'}`
}

function priceOf(part: PartInput) {
  const vendor = part.vendors[0]
  return vendor?.unitPrice == null ? '' : priceText(vendor.unitPrice, vendor.currency!)
}

async function run(action: 'lookup' | 'import', work: () => Promise<void>) {
  busy.value = action
  errors.value = []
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

const lookUp = () =>
  run('lookup', async () => {
    const wanted = listed.value
    rows.value = null
    const results = await lookUpParts(tme, wanted.map((p) => p.number))
    const quantities = new Map(wanted.map((p) => [p.number, p.quantity]))
    rows.value = results.map((result) => ({
      ...result,
      chosen: 0,
      selected: true,
      quantity: quantities.get(result.number) ?? 0,
      location: '',
      paid: '',
    }))
  })

const save = () =>
  run('import', async () => {
    await importParts(
      toImport.value.map((row) => ({
        ...chosenMatch(row).part,
        quantityInStock: row.quantity === '' ? 0 : row.quantity,
        location: row.location.trim() || null,
        averageCost: row.paid === '' ? null : row.paid,
        costCurrency: row.paid === '' ? null : chosenMatch(row).part.vendors[0]!.currency,
      })),
    )
    await router.push('/parts')
  })

// Only a hint: a lookup without a key explains the same.
onMounted(async () => {
  needsKey.value = await getVendorKey(tme).then((key) => !key.isSet, () => false)
})
</script>

<template>
  <h1>Import parts from TME</h1>

  <div v-if="errors.length" ref="errorBox" class="errors" role="alert" tabindex="-1">
    <p v-for="message in errors" :key="message">{{ message }}</p>
  </div>

  <div v-if="needsKey" class="notice">
    You need your own free TME key to import parts. <RouterLink to="/settings">Add it in Settings</RouterLink>
  </div>

  <form @submit.prevent="lookUp">
    <label>
      Part numbers
      <textarea
        v-model="list"
        required
        rows="6"
        class="code"
        spellcheck="false"
        placeholder="CL10A105KA8NNNC 100"
        aria-describedby="list-help"
      ></textarea>
    </label>
    <p id="list-help" class="muted">
      One per line, up to 100. Add a space and a quantity if you know how many you have. TME symbols work too.
    </p>
    <button type="submit" :class="{ primary: !rows }" :disabled="busy !== null || !listed.length">
      <SearchIcon />
      {{ busy === 'lookup' ? 'Looking up…' : 'Look up' }}
    </button>
  </form>

  <form v-if="rows" @submit.prevent="save">
    <div v-if="missing.length" class="notice" role="status">
      <strong>TME doesn't know {{ count(missing.length) }}:</strong>{{ ' ' }}<span class="code">{{ missing.map((r) => r.number).join(', ') }}</span>
    </div>

    <template v-if="found.length">
      <h2>Found {{ count(found.length) }}</h2>
      <table class="parts import">
        <thead>
          <tr>
            <th scope="col"><span class="visually-hidden">Import</span></th>
            <th scope="col">Part</th>
            <th scope="col">Category</th>
            <th scope="col">Package</th>
            <th scope="col" class="number">TME price</th>
            <th scope="col">You paid each</th>
            <th scope="col">Location</th>
            <th scope="col">In stock</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="row in found" :key="row.number">
            <td>
              <input
                v-model="row.selected"
                type="checkbox"
                :disabled="!!chosenMatch(row).existingPartId"
                :aria-label="`Import ${row.number}`"
              />
            </td>
            <td class="part">
              <strong>{{ chosenMatch(row).part.name }}</strong>
              <span class="muted">
                <span class="code">{{ chosenMatch(row).part.manufacturerPartNumber }}</span>
                {{ chosenMatch(row).part.manufacturer }}
              </span>
              <select v-if="row.matches.length > 1" v-model="row.chosen" :aria-label="`Product for ${row.number}`">
                <option v-for="(match, index) in row.matches" :key="index" :value="index">
                  {{ match.part.vendors[0]?.sku }} {{ match.part.manufacturer }}
                </option>
              </select>
            </td>
            <td data-label="Category">{{ chosenMatch(row).part.category }}</td>
            <td data-label="Package">{{ chosenMatch(row).part.package }}</td>
            <td data-label="TME price" class="number">{{ priceOf(chosenMatch(row).part) }}</td>
            <td v-if="chosenMatch(row).existingPartId" colspan="3">
              <RouterLink :to="`/parts/${chosenMatch(row).existingPartId}`">Already in your inventory</RouterLink>
            </td>
            <template v-else>
              <td>
                <input
                  v-if="priceOf(chosenMatch(row).part)"
                  v-model="row.paid"
                  type="number"
                  min="0"
                  max="999999999"
                  step="any"
                  placeholder="Estimate"
                  :disabled="!row.selected"
                  :aria-label="`Price paid for one ${row.number}, in ${chosenMatch(row).part.vendors[0]?.currency}`"
                />
              </td>
              <td>
                <input
                  v-model="row.location"
                  maxlength="100"
                  placeholder="Drawer 3"
                  :disabled="!row.selected"
                  :aria-label="`Location of ${row.number}`"
                />
              </td>
              <td>
                <input
                  v-model="row.quantity"
                  type="number"
                  required
                  min="0"
                  max="2147483647"
                  step="1"
                  :disabled="!row.selected"
                  :aria-label="`Quantity of ${row.number}`"
                />
              </td>
            </template>
          </tr>
        </tbody>
      </table>
      <p class="muted">
        Leave the price that you paid empty if you don't know it. The cost of your builds then uses TME's price for the
        smallest amount, which is usually higher. <VatNote />
      </p>
      <div class="buttons end">
        <button type="submit" class="primary" :disabled="busy !== null || !toImport.length">
          <ImportIcon />
          {{ busy === 'import' ? 'Importing…' : `Import ${count(toImport.length)}` }}
        </button>
        <RouterLink to="/parts" class="button"><XIcon /> Cancel</RouterLink>
      </div>
    </template>
  </form>
</template>

<script setup lang="ts">
import { ArrowLeftIcon, PlusIcon, SaveIcon, Trash2Icon, XIcon } from '@lucide/vue'
import { computed, nextTick, onMounted, reactive, ref, useTemplateRef } from 'vue'
import { useRouter } from 'vue-router'
import { createPart, getPart, listVendors, messagesOf, updatePart, type Part, type PartInput } from '../api'
import { listedPrice, priceText } from '../cost'
import PartItemize from './PartItemize.vue'
import PartPurchases from './PartPurchases.vue'
import PartSubstitutes from './PartSubstitutes.vue'

const props = defineProps<{ id?: string }>()
const router = useRouter()

// Go back to the same page and search of the list, if the user came from there.
const cameFrom = String(router.options.history.state.back ?? '')
const list = cameFrom.startsWith('/parts?') ? cameFrom : '/parts'

/** A cleared number input gives an empty string, so numbers are read when saving. */
type NumberField = number | '' | null

interface VendorRow {
  key: number
  vendorName: string
  sku: string
  url: string
  unitPrice: NumberField
  currency: string
}

const form = reactive({
  name: '',
  manufacturerPartNumber: '',
  manufacturer: '',
  category: '',
  package: '',
  location: '',
  notes: '',
  quantityInStock: 0 as NumberField,
  averageCost: null as NumberField,
  costCurrency: '',
  vendors: [] as VendorRow[],
})

const ready = ref(!props.id)
const saved = ref<Part | null>(null)
const saving = ref(false)
const errors = ref<string[]>([])
const knownVendors = ref<string[]>([])
const errorBox = useTemplateRef('errorBox')
const vendorInputs = useTemplateRef<HTMLInputElement[]>('vendorInputs')
let nextKey = 0

/** What the app calculates with while the cost is empty. */
const estimate = computed(() =>
  listedPrice(form.vendors.map((v) => ({ unitPrice: number(v.unitPrice), currency: v.currency.toUpperCase() }))),
)
const costHelp = computed(() => {
  if (number(form.averageCost) === null) {
    return estimate.value
      ? `Empty, so estimated from the vendor's price: ${priceText(estimate.value.unitPrice! / (saved.value?.packSize ?? 1), estimate.value.currency!)}.`
      : 'Used for the cost of your builds.'
  }
  return saved.value?.costIsEstimated && saved.value.averageCost === form.averageCost
    ? 'Partly estimated, because some pieces were added without a price. Change it if you know better.'
    : ''
})

/** Such as " (pins)", for a part that is counted in them. */
const inUnits = computed(() => (saved.value?.unit ? ` (${saved.value.unit})` : ''))

/** Shows what buying or itemizing changed. The other fields keep what the user typed. */
function showStock(part: Part) {
  saved.value = part
  form.quantityInStock = part.quantityInStock
  form.averageCost = part.averageCost
  form.costCurrency = part.costCurrency ?? ''
}

async function addVendor() {
  // Most people buy in one currency, so carry over the last one used.
  const currency = form.vendors.at(-1)?.currency ?? ''
  form.vendors.push({ key: nextKey++, vendorName: '', sku: '', url: '', unitPrice: null, currency })
  await nextTick()
  vendorInputs.value?.at(-1)?.focus()
}

const text = (value: string) => value.trim() || null
const number = (value: NumberField) => (value === '' ? null : value)

function toInput(): PartInput {
  return {
    name: form.name,
    manufacturerPartNumber: text(form.manufacturerPartNumber),
    manufacturer: text(form.manufacturer),
    category: text(form.category),
    package: text(form.package),
    location: text(form.location),
    notes: text(form.notes),
    quantityInStock: number(form.quantityInStock) ?? 0,
    averageCost: number(form.averageCost),
    costCurrency: number(form.averageCost) === null ? null : text(form.costCurrency),
    vendors: form.vendors.map((v) => ({
      vendorName: v.vendorName,
      sku: text(v.sku),
      url: text(v.url),
      unitPrice: number(v.unitPrice),
      currency: text(v.currency),
    })),
  }
}

async function save() {
  saving.value = true
  errors.value = []
  try {
    await (props.id ? updatePart(props.id, toInput()) : createPart(toInput()))
    await router.push(list)
  } catch (error) {
    errors.value = messagesOf(error)
    await nextTick()
    errorBox.value?.focus()
  } finally {
    saving.value = false
  }
}

onMounted(async () => {
  // Suggestions only: the form works without them.
  listVendors()
    .then((vendors) => (knownVendors.value = vendors.map((v) => v.name)))
    .catch(() => {})

  if (!props.id) return
  try {
    const part = await getPart(props.id)
    Object.assign(form, {
      name: part.name,
      manufacturerPartNumber: part.manufacturerPartNumber ?? '',
      manufacturer: part.manufacturer ?? '',
      category: part.category ?? '',
      package: part.package ?? '',
      location: part.location ?? '',
      notes: part.notes ?? '',
      vendors: part.vendors.map((v) => ({
        key: nextKey++,
        vendorName: v.vendorName,
        sku: v.sku ?? '',
        url: v.url ?? '',
        unitPrice: v.unitPrice,
        currency: v.currency ?? '',
      })),
    })
    showStock(part)
    ready.value = true
  } catch (error) {
    errors.value = messagesOf(error)
  }
})
</script>

<template>
  <h1>{{ id ? 'Edit part' : 'Add part' }}</h1>

  <div v-if="errors.length" ref="errorBox" class="errors" role="alert" tabindex="-1">
    <p v-for="message in errors" :key="message">{{ message }}</p>
  </div>
  <p v-if="!ready && !errors.length" class="muted">Loading part…</p>
  <RouterLink v-if="!ready && errors.length" :to="list" class="button"><ArrowLeftIcon /> Back to parts</RouterLink>

  <form v-if="ready" @submit.prevent="save">
    <div class="fields">
      <label class="wide">
        Name
        <input v-model="form.name" required maxlength="200" placeholder="10 kΩ resistor" />
      </label>
      <label>
        Quantity in stock{{ inUnits }}
        <input v-model="form.quantityInStock" type="number" required min="0" max="2147483647" step="1" />
      </label>
      <label>
        Manufacturer part number
        <input v-model="form.manufacturerPartNumber" maxlength="100" class="code" />
      </label>
      <label>Manufacturer <input v-model="form.manufacturer" maxlength="100" /></label>
      <label>Category <input v-model="form.category" maxlength="100" placeholder="Resistor" /></label>
      <label>Package <input v-model="form.package" maxlength="100" placeholder="0805" /></label>
      <label>Location <input v-model="form.location" maxlength="100" placeholder="Drawer 3" /></label>
      <label class="new-row">
        Average cost per {{ inUnits ? `unit${inUnits}` : 'piece' }}
        <input
          v-model="form.averageCost"
          type="number"
          min="0"
          max="999999999"
          step="any"
          :aria-describedby="costHelp ? 'cost-help' : undefined"
        />
      </label>
      <label>
        Cost currency
        <input
          v-model="form.costCurrency"
          :required="number(form.averageCost) !== null"
          class="currency"
          maxlength="3"
          pattern="[A-Za-z]{3}"
          title="A three-letter code, such as EUR"
          placeholder="EUR"
        />
      </label>
      <p v-if="costHelp" id="cost-help" class="muted">{{ costHelp }}</p>
      <label class="full">Notes <textarea v-model="form.notes" maxlength="4000" rows="3"></textarea></label>
    </div>

    <h2>Vendors</h2>
    <p v-if="!form.vendors.length" class="muted">Record where you can buy this part. You can add several vendors.</p>
    <fieldset v-for="(vendor, index) in form.vendors" :key="vendor.key" class="vendor">
      <legend class="visually-hidden">Vendor {{ index + 1 }}</legend>
      <label>
        Vendor
        <input ref="vendorInputs" v-model="vendor.vendorName" required maxlength="100" list="known-vendors" />
      </label>
      <label>SKU <input v-model="vendor.sku" maxlength="100" class="code" /></label>
      <label>
        {{ inUnits ? 'Price per bought piece' : 'Unit price' }}
        <input v-model="vendor.unitPrice" type="number" min="0" max="999999999" step="any" />
      </label>
      <label>
        Currency
        <input
          v-model="vendor.currency"
          :required="number(vendor.unitPrice) !== null"
          class="currency"
          maxlength="3"
          pattern="[A-Za-z]{3}"
          title="A three-letter code, such as EUR"
          placeholder="EUR"
        />
      </label>
      <label class="link">Link <input v-model="vendor.url" type="url" maxlength="2000" placeholder="https://" /></label>
      <button
        type="button"
        class="quiet"
        :aria-label="`Remove vendor ${vendor.vendorName || index + 1}`"
        @click="form.vendors.splice(index, 1)"
      >
        <Trash2Icon />
        Remove
      </button>
    </fieldset>
    <datalist id="known-vendors">
      <option v-for="name in knownVendors" :key="name" :value="name"></option>
    </datalist>
    <button type="button" @click="addVendor"><PlusIcon /> Add vendor</button>

    <div class="buttons end">
      <button type="submit" class="primary" :disabled="saving"><SaveIcon /> {{ saving ? 'Saving…' : 'Save part' }}</button>
      <RouterLink :to="list" class="button"><XIcon /> Cancel</RouterLink>
    </div>
  </form>

  <template v-if="saved">
    <PartPurchases :part="saved" @bought="showStock" />
    <PartItemize :part="saved" @changed="showStock" />
    <PartSubstitutes :key="`${saved.packSize} ${saved.unit}`" :part="saved" />
  </template>
</template>

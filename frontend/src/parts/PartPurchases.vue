<script setup lang="ts">
import { PackagePlusIcon } from '@lucide/vue'
import { onMounted, ref } from 'vue'
import { buyPart, listPurchases, messagesOf, type Part, type Purchase } from '../api'
import { dateText, listedPrice, priceText, today } from '../cost'
import VatNote from '../settings/VatNote.vue'
import { amountText } from './units'

/** Adds bought pieces to the stock of a part, and shows what was paid before. */
const props = defineProps<{ part: Part }>()
const emit = defineEmits<{ bought: [part: Part] }>()

const purchases = ref<Purchase[]>([])
const quantity = ref<number | ''>('')
const unitPrice = ref<number | ''>('')
const currency = ref(props.part.costCurrency ?? listedPrice(props.part.vendors)?.currency ?? '')
const boughtOn = ref(today())
const errors = ref<string[]>([])
const busy = ref(false)

async function load() {
  try {
    purchases.value = await listPurchases(props.part.id)
  } catch (error) {
    errors.value = messagesOf(error)
  }
}

async function buy() {
  if (quantity.value === '' || unitPrice.value === '') return
  busy.value = true
  errors.value = []
  try {
    const part = await buyPart(props.part.id, {
      quantity: quantity.value,
      unitPrice: unitPrice.value,
      currency: currency.value,
      boughtOn: boughtOn.value,
    })
    quantity.value = unitPrice.value = ''
    emit('bought', part)
    await load()
  } catch (error) {
    errors.value = messagesOf(error)
  } finally {
    busy.value = false
  }
}

onMounted(load)
</script>

<template>
  <section aria-labelledby="purchases-title">
    <h2 id="purchases-title">Add bought pieces</h2>
    <p class="muted">Adds them to the stock right away, and their price to the average cost. <VatNote /></p>
    <p v-if="part.unit">
      Enter what you bought, not the {{ part.unit }}. Each piece adds {{ amountText(part.packSize, part) }}.
    </p>
    <div v-if="errors.length" class="errors" role="alert">
      <p v-for="message in errors" :key="message">{{ message }}</p>
    </div>
    <form class="purchase" @submit.prevent="buy">
      <label>Pieces <input v-model="quantity" type="number" required min="1" max="2147483647" step="1" /></label>
      <label>
        Price per piece
        <input v-model="unitPrice" type="number" required min="0" max="999999999" step="any" />
      </label>
      <label>
        Currency
        <input
          v-model="currency"
          required
          class="currency"
          maxlength="3"
          pattern="[A-Za-z]{3}"
          title="A three-letter code, such as EUR"
          placeholder="EUR"
        />
      </label>
      <label>Bought on <input v-model="boughtOn" type="date" required min="2000-01-01" :max="today()" /></label>
      <button type="submit" :disabled="busy"><PackagePlusIcon /> {{ busy ? 'Adding…' : 'Add to stock' }}</button>
    </form>
    <ul v-if="purchases.length" class="tests" aria-label="Bought before">
      <li v-for="purchase in purchases" :key="purchase.id">
        <span>
          {{ purchase.quantity.toLocaleString() }} × {{ priceText(purchase.unitPrice, purchase.currency) }}
        </span>
        <span class="muted">{{ dateText(purchase.boughtOn) }}</span>
      </li>
    </ul>
  </section>
</template>

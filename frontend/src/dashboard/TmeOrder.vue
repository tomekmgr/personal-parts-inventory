<script setup lang="ts">
import { CopyIcon, DownloadIcon } from '@lucide/vue'
import { computed, ref, useTemplateRef, watch } from 'vue'
import type { PartToOrder } from '../api'
import { numberOf } from '../parts/partLabel'
import { tmeOrder } from './tmeOrder'

const props = defineProps<{ toOrder: PartToOrder[] }>()

const order = computed(() => tmeOrder(props.toOrder))
const original = computed(() => order.value.lines.join('\n'))
/** The user can change the list before taking it to TME. A new plan starts it over. */
const list = ref('')
const status = ref('')
const field = useTemplateRef('field')

watch(original, (text) => (list.value = text), { immediate: true })
watch(list, () => (status.value = ''))

async function copy() {
  try {
    await navigator.clipboard.writeText(list.value)
    status.value = 'Copied.'
  } catch {
    // Browsers only let a page copy over HTTPS or on localhost, and only if the user allows it.
    field.value?.select()
    status.value = "The browser didn't let the app copy. The list is selected, so copy it yourself."
  }
}

function download() {
  const link = document.createElement('a')
  link.href = URL.createObjectURL(new Blob([`${list.value}\n`], { type: 'text/csv' }))
  link.download = 'tme-order.csv'
  link.click()
  URL.revokeObjectURL(link.href)
}
</script>

<template>
  <details class="notice tme-order">
    <summary>Order at TME ({{ order.lines.length }} of {{ toOrder.length }} parts)</summary>
    <template v-if="order.lines.length">
      <p id="tme-order-help">
        Paste this list into
        <a href="https://www.tme.eu/en/Profile/QuickBuy/load.html" target="_blank" rel="noopener noreferrer">
          TME's Quick Buy</a
        >, or upload it there as a file. You need to be signed in to TME. Each line has a symbol and how many pieces
        you're missing. Change the numbers if you want spares.
      </p>
      <textarea
        ref="field"
        v-model="list"
        class="code"
        :rows="Math.min(order.lines.length + 1, 12)"
        spellcheck="false"
        aria-label="Order list for TME"
        aria-describedby="tme-order-help"
      ></textarea>
      <div class="buttons">
        <button type="button" class="primary" :disabled="!list.trim()" @click="copy"><CopyIcon /> Copy list</button>
        <button type="button" :disabled="!list.trim()" @click="download"><DownloadIcon /> Download CSV</button>
        <span role="status">{{ status }}</span>
      </div>
    </template>
    <template v-if="order.withoutSymbol.length">
      <p>Not in the list, because they have no TME symbol. Add TME as a vendor with its SKU on the page of the part:</p>
      <ul>
        <li v-for="{ part, missing } in order.withoutSymbol" :key="part.id">
          <RouterLink :to="`/parts/${part.id}`">{{ numberOf(part) }}</RouterLink
          >, {{ missing.toLocaleString() }} to order
        </li>
      </ul>
    </template>
  </details>
</template>

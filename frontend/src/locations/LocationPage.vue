<script setup lang="ts">
import { ArrowLeftIcon, RotateCwIcon, SaveIcon, ScanLineIcon } from '@lucide/vue'
import { computed, nextTick, ref, useTemplateRef, watch } from 'vue'
import { countParts, getLocation, messagesOf, type LocationContents } from '../api'
import { amountText } from '../parts/units'

const props = defineProps<{ name: string }>()

const shown = ref<LocationContents | null>(null)
/** What the user counted, by part. Empty for parts that weren't counted. */
const counts = ref<Record<string, number | ''>>({})
const errors = ref<string[]>([])
const saved = ref('')
const busy = ref(false)
const errorBox = useTemplateRef<HTMLElement>('errorBox')

const counted = computed(() =>
  Object.entries(counts.value).flatMap(([partId, quantity]) => (quantity === '' ? [] : [{ partId, quantity }])),
)

async function load() {
  const name = props.name
  try {
    const found = await getLocation(name)
    if (name === props.name) shown.value = found
  } catch (error) {
    if (name === props.name) await fail(messagesOf(error))
  }
}

async function save() {
  const total = counted.value.length
  busy.value = true
  errors.value = []
  saved.value = ''
  try {
    await countParts(counted.value)
    counts.value = {}
    saved.value = `Saved the count of ${total.toLocaleString()} ${total === 1 ? 'part' : 'parts'}.`
    await load()
  } catch (error) {
    await fail(messagesOf(error))
  } finally {
    busy.value = false
  }
}

async function fail(messages: string[]) {
  errors.value = messages
  await nextTick()
  errorBox.value?.focus()
}

watch(
  () => props.name,
  () => {
    shown.value = null
    counts.value = {}
    errors.value = []
    saved.value = ''
    void load()
  },
  { immediate: true },
)
</script>

<template>
  <div class="page-head">
    <h1>{{ shown?.name ?? name }}</h1>
    <div class="buttons">
      <RouterLink to="/locations" class="button"><ArrowLeftIcon /> All locations</RouterLink>
      <RouterLink to="/scan" class="button"><ScanLineIcon /> Scan another</RouterLink>
    </div>
  </div>

  <div v-if="errors.length" ref="errorBox" class="errors" role="alert" tabindex="-1">
    <p v-for="message in errors" :key="message">{{ message }}</p>
    <button v-if="!shown" type="button" @click="load"><RotateCwIcon /> Try again</button>
  </div>

  <form v-if="shown?.parts.length" @submit.prevent="save">
    <p class="muted">To recount, enter how many pieces there are now. Parts that you leave empty keep their stock.</p>
    <ul class="tests contents">
      <li v-for="part in shown.parts" :key="part.id">
        <span>
          <RouterLink :to="`/parts/${part.id}`">{{ part.name }}</RouterLink>
          <span class="muted">
            <span v-if="part.manufacturerPartNumber" class="code">{{ part.manufacturerPartNumber }}</span>
            {{ part.package }}
          </span>
          <span>{{ amountText(part.quantityInStock, part) }} in stock</span>
          <span v-if="part.needsCount" class="recount">Count again</span>
        </span>
        <label>
          Counted{{ part.unit ? ` (${part.unit})` : '' }}
          <input
            v-model="counts[part.id]"
            type="number"
            inputmode="numeric"
            min="0"
            max="2147483647"
            step="1"
            :aria-label="`Counted ${part.unit ?? 'pieces'} of ${part.name}`"
          />
        </label>
      </li>
    </ul>
    <div class="buttons">
      <button type="submit" class="primary" :disabled="busy || !counted.length">
        <SaveIcon />
        {{ busy ? 'Saving…' : 'Save count' }}
      </button>
      <span role="status">{{ saved }}</span>
    </div>
  </form>
  <div v-else-if="shown" class="empty">
    <p>Nothing is kept here now. Parts show up here when their location is “{{ shown.name }}”.</p>
  </div>
  <p v-else-if="!errors.length" class="muted">Loading parts…</p>
</template>

<script setup lang="ts">
import { PrinterIcon, RotateCwIcon, SquareIcon, SquareCheckIcon } from '@lucide/vue'
import { computed, onMounted, ref } from 'vue'
import { listLocations, messagesOf, type Location } from '../api'
import { locationPath } from './address'

type Label = Location & { code: string; print: boolean }

const sizes = [
  { id: 'small', name: 'Small, 50 × 18 mm' },
  { id: 'medium', name: 'Medium, 70 × 28 mm' },
  { id: 'large', name: 'Large, 95 × 45 mm' },
]
const size = ref('medium')
const labels = ref<Label[] | null>(null)
const errors = ref<string[]>([])
const chosen = computed(() => labels.value?.filter((label) => label.print) ?? [])
/** The phone's own camera app would look for the app on the phone. */
const onlyHere = ['localhost', '127.0.0.1', '[::1]'].includes(window.location.hostname)

async function load() {
  errors.value = []
  try {
    const locations = await listLocations()
    const { drawCode } = await import('./qrWriter')
    labels.value = await Promise.all(
      locations.map(async (location) => ({
        ...location,
        code: await drawCode(window.location.origin + locationPath(location.name)),
        print: true,
      })),
    )
  } catch (error) {
    errors.value = messagesOf(error)
  }
}

function chooseAll(print: boolean) {
  labels.value?.forEach((label) => (label.print = print))
}

const print = () => window.print()

onMounted(load)
</script>

<template>
  <div class="no-print">
    <h1>Locations</h1>

    <div v-if="errors.length" class="errors" role="alert">
      <p v-for="message in errors" :key="message">{{ message }}</p>
      <button type="button" @click="load"><RotateCwIcon /> Try again</button>
    </div>

    <template v-if="labels?.length">
      <p>
        Print a label for each drawer or box, and stick it on. Scan it with your phone to see what's inside and to count
        it.
      </p>
      <p v-if="onlyHere" class="notice">
        You opened the app at an address that only works on this computer. Labels that you print here open from the app's
        <strong>Scan</strong> page, but not from your phone's own camera. For that, open this page at the address that
        you use on your phone, and print them there.
      </p>
      <ul class="tests locations">
        <li v-for="label in labels" :key="label.name">
          <input v-model="label.print" type="checkbox" :aria-label="`Print a label for ${label.name}`" />
          <RouterLink :to="locationPath(label.name)">{{ label.name }}</RouterLink>
          <span class="muted">{{ label.parts.toLocaleString() }} {{ label.parts === 1 ? 'part' : 'parts' }}</span>
        </li>
      </ul>
      <div class="buttons">
        <button type="button" @click="chooseAll(true)"><SquareCheckIcon /> Select all</button>
        <button type="button" @click="chooseAll(false)"><SquareIcon /> Select none</button>
      </div>

      <h2>Labels</h2>
      <div class="print-options">
        <label>
          Size
          <select v-model="size">
            <option v-for="option in sizes" :key="option.id" :value="option.id">{{ option.name }}</option>
          </select>
        </label>
        <button type="button" class="primary" :disabled="!chosen.length" @click="print">
          <PrinterIcon />
          Print {{ chosen.length.toLocaleString() }} {{ chosen.length === 1 ? 'label' : 'labels' }}
        </button>
      </div>
    </template>
    <div v-else-if="labels" class="empty">
      <p>No locations yet. Enter a location for a part, such as “Drawer 3”, and it shows up here.</p>
    </div>
    <p v-else-if="!errors.length" class="muted">Loading locations…</p>
  </div>

  <div v-if="chosen.length" class="labels" :class="size">
    <div v-for="label in chosen" :key="label.name" class="label">
      <img :src="label.code" alt="" />
      <span>{{ label.name }}</span>
    </div>
  </div>
</template>

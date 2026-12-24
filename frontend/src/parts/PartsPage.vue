<script setup lang="ts">
import { onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { deletePart, listParts, messagesOf, type Part } from '../api'

const parts = ref<Part[] | null>(null)
const search = ref('')
const shownSearch = ref('')
const errors = ref<string[]>([])
const removing = ref<Part | null>(null)
const busy = ref(false)
const dialog = ref<HTMLDialogElement>()

let latest: AbortController | undefined
let timer: ReturnType<typeof setTimeout> | undefined

async function load() {
  latest?.abort()
  const current = (latest = new AbortController())
  const term = search.value.trim()
  try {
    const found = await listParts(term, current.signal)
    if (current.signal.aborted) return
    parts.value = found
    shownSearch.value = term
    errors.value = []
  } catch (error) {
    if (!current.signal.aborted) errors.value = messagesOf(error)
  }
}

function askToRemove(part: Part) {
  removing.value = part
  dialog.value?.showModal()
}

async function remove() {
  if (!removing.value) return
  busy.value = true
  try {
    await deletePart(removing.value.id)
    await load()
  } catch (error) {
    const messages = messagesOf(error)
    await load()
    errors.value = messages
  } finally {
    busy.value = false
    dialog.value?.close()
  }
}

/** One entry per vendor, with its first link, even when the part has several SKUs from it. */
function vendorsOf(part: Part) {
  const links = new Map<string, string | null>()
  for (const v of part.vendors) links.set(v.vendorName, links.get(v.vendorName) ?? v.url)
  return [...links].map(([name, url]) => ({ name, url }))
}

watch(search, () => {
  clearTimeout(timer)
  timer = setTimeout(load, 200)
})
onMounted(load)
onBeforeUnmount(() => {
  clearTimeout(timer)
  latest?.abort()
})
</script>

<template>
  <div class="page-head">
    <h1>Parts</h1>
    <div class="buttons">
      <RouterLink to="/parts/import" class="button">Import from TME</RouterLink>
      <RouterLink to="/parts/new" class="button primary">Add part</RouterLink>
    </div>
  </div>

  <div v-if="errors.length" class="errors" role="alert">
    <p v-for="message in errors" :key="message">{{ message }}</p>
    <button v-if="!parts" type="button" @click="load">Try again</button>
  </div>

  <template v-if="parts">
    <div v-if="parts.length || shownSearch || search" class="search">
      <label for="search">Search parts</label>
      <input id="search" v-model="search" type="search" placeholder="Name, part number, vendor, location" />
      <span class="muted" role="status">{{ parts.length }} {{ parts.length === 1 ? 'part' : 'parts' }}</span>
    </div>

    <table v-if="parts.length" class="parts">
      <thead>
        <tr>
          <th scope="col">Part</th>
          <th scope="col">Category</th>
          <th scope="col">Package</th>
          <th scope="col">Location</th>
          <th scope="col">Vendors</th>
          <th scope="col" class="number">In stock</th>
          <th scope="col"><span class="visually-hidden">Actions</span></th>
        </tr>
      </thead>
      <tbody>
        <tr v-for="part in parts" :key="part.id">
          <td class="part">
            <RouterLink :to="`/parts/${part.id}`">{{ part.name }}</RouterLink>
            <span v-if="part.manufacturerPartNumber || part.manufacturer" class="muted">
              <span v-if="part.manufacturerPartNumber" class="code">{{ part.manufacturerPartNumber }}</span>
              {{ part.manufacturer }}
            </span>
          </td>
          <td data-label="Category">{{ part.category }}</td>
          <td data-label="Package">{{ part.package }}</td>
          <td data-label="Location">{{ part.location }}</td>
          <td data-label="Vendors">
            <template v-for="(vendor, index) in vendorsOf(part)" :key="vendor.name">
              <template v-if="index">, </template>
              <a v-if="vendor.url" :href="vendor.url" target="_blank" rel="noopener noreferrer">{{ vendor.name }}</a>
              <template v-else>{{ vendor.name }}</template>
            </template>
          </td>
          <td data-label="In stock" class="number" :class="{ out: part.quantityInStock === 0 }">
            {{ part.quantityInStock.toLocaleString() }}
          </td>
          <td class="actions">
            <button type="button" class="quiet" :aria-label="`Remove ${part.name}`" @click="askToRemove(part)">
              Remove
            </button>
          </td>
        </tr>
      </tbody>
    </table>
    <p v-else-if="shownSearch" class="empty">No parts match “{{ shownSearch }}”.</p>
    <div v-else class="empty">
      <p>No parts yet. Add the first one, or import a list of part numbers.</p>
    </div>
  </template>
  <p v-else-if="!errors.length" class="muted">Loading parts…</p>

  <dialog ref="dialog" aria-labelledby="remove-title" @close="removing = null">
    <h2 id="remove-title">Remove {{ removing?.name }}?</h2>
    <p>This deletes the part, its stock count and its vendor details. You can't undo it.</p>
    <div class="buttons">
      <button type="button" class="danger" :disabled="busy" @click="remove">Remove part</button>
      <button type="button" autofocus @click="dialog?.close()">Cancel</button>
    </div>
  </dialog>
</template>

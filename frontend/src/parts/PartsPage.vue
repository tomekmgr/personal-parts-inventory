<script setup lang="ts">
import {
  ChevronLeftIcon,
  ChevronRightIcon,
  ImportIcon,
  MapPinIcon,
  PlusIcon,
  ReceiptTextIcon,
  RotateCwIcon,
  ScanLineIcon,
  TagIcon,
  Trash2Icon,
  XIcon,
} from '@lucide/vue'
import { computed, nextTick, onBeforeUnmount, onMounted, ref, useTemplateRef, watch } from 'vue'
import { useRouter } from 'vue-router'
import { deletePart, listPartsPage, messagesOf, type Part, type PartsPage } from '../api'
import { locationPath } from '../locations/address'
import StockCount from './StockCount.vue'
import VendorLinks from './VendorLinks.vue'

/** Both come from the address, so that going back to the list shows the same parts again. */
const props = defineProps<{ search: string; page: number }>()
const router = useRouter()

const pageSizes = [20, 50, 100]
const pageSizeKey = 'parts-page-size'
const savedPageSize = Number(localStorage.getItem(pageSizeKey))
const pageSize = ref(pageSizes.includes(savedPageSize) ? savedPageSize : pageSizes[0]!)

const shown = ref<PartsPage | null>(null)
const pages = computed(() => Math.ceil((shown.value?.total ?? 0) / pageSize.value))
const typed = ref(props.search)
const shownSearch = ref('')
const errors = ref<string[]>([])
const removing = ref<Part | null>(null)
const busy = ref(false)
const dialog = ref<HTMLDialogElement>()
const searchBox = useTemplateRef('searchBox')

let latest: AbortController | undefined
let timer: ReturnType<typeof setTimeout> | undefined

async function load() {
  latest?.abort()
  const current = (latest = new AbortController())
  const term = props.search
  try {
    const found = await listPartsPage(term, props.page, pageSize.value, current.signal)
    if (current.signal.aborted) return
    const turned = shown.value !== null && shown.value.page !== found.page
    shown.value = found
    shownSearch.value = term
    errors.value = []
    if (!turned) return
    // The buttons are below the list, and the next page starts at the top.
    await nextTick()
    searchBox.value?.scrollIntoView({ block: 'nearest' })
  } catch (error) {
    if (!current.signal.aborted) errors.value = messagesOf(error)
  }
}

const addressOf = (search: string, page: number) => ({
  path: '/parts',
  query: { ...(search && { search }), ...(page > 1 && { page }) },
})

const turnTo = (page: number) => router.push(addressOf(props.search, page))

async function resize(size: number) {
  const first = ((shown.value?.page ?? 1) - 1) * pageSize.value
  localStorage.setItem(pageSizeKey, String(size))
  pageSize.value = size
  // Stay at the part that is first now.
  await router.replace(addressOf(props.search, Math.floor(first / size) + 1))
}

function applySearch() {
  const term = typed.value.trim()
  if (term !== props.search) void router.replace(addressOf(term, 1))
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

watch(typed, () => {
  clearTimeout(timer)
  timer = setTimeout(applySearch, 200)
})
watch(
  () => props.search,
  (search) => {
    if (typed.value.trim() !== search) typed.value = search
  },
)
watch([() => props.search, () => props.page, pageSize], load)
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
      <RouterLink to="/parts/prices" class="button"><TagIcon /> Prices</RouterLink>
      <RouterLink to="/locations" class="button"><MapPinIcon /> Locations</RouterLink>
      <RouterLink to="/scan" class="button"><ScanLineIcon /> Scan</RouterLink>
      <RouterLink to="/parts/invoices" class="button"><ReceiptTextIcon /> Import invoices</RouterLink>
      <RouterLink to="/parts/import" class="button"><ImportIcon /> Import from TME</RouterLink>
      <RouterLink to="/parts/new" class="button primary"><PlusIcon /> Add part</RouterLink>
    </div>
  </div>

  <div v-if="errors.length" class="errors" role="alert">
    <p v-for="message in errors" :key="message">{{ message }}</p>
    <button v-if="!shown" type="button" @click="load"><RotateCwIcon /> Try again</button>
  </div>

  <template v-if="shown">
    <div v-if="shown.total || shownSearch || typed" ref="searchBox" class="search">
      <label for="search">Search parts</label>
      <input id="search" v-model="typed" type="search" placeholder="Name, part number, vendor, location" />
      <span class="muted" role="status">{{ shown.total.toLocaleString() }} {{ shown.total === 1 ? 'part' : 'parts' }}</span>
    </div>

    <table v-if="shown.items.length" class="parts">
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
        <tr v-for="part in shown.items" :key="part.id">
          <td class="part">
            <RouterLink :to="`/parts/${part.id}`">{{ part.name }}</RouterLink>
            <span v-if="part.manufacturerPartNumber || part.manufacturer" class="muted">
              <span v-if="part.manufacturerPartNumber" class="code">{{ part.manufacturerPartNumber }}</span>
              {{ part.manufacturer }}
            </span>
          </td>
          <td data-label="Category">{{ part.category }}</td>
          <td data-label="Package">{{ part.package }}</td>
          <td data-label="Location">
            <RouterLink v-if="part.location" :to="locationPath(part.location)">{{ part.location }}</RouterLink>
          </td>
          <td data-label="Vendors"><VendorLinks :part="part" /></td>
          <td data-label="In stock" class="number" :class="{ out: part.quantityInStock === 0 }">
            <StockCount :part="part" />
            <span v-if="part.needsCount" class="recount">Count again</span>
          </td>
          <td class="actions">
            <button type="button" class="quiet" :aria-label="`Remove ${part.name}`" @click="askToRemove(part)">
              <Trash2Icon />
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

    <nav v-if="shown.total > pageSizes[0]!" class="pager" aria-label="Pages">
      <label>
        Parts per page
        <select :value="pageSize" @change="resize(Number(($event.target as HTMLSelectElement).value))">
          <option v-for="size in pageSizes" :key="size" :value="size">{{ size }}</option>
        </select>
      </label>
      <div v-if="pages > 1" class="buttons">
        <button type="button" :disabled="shown.page === 1" @click="turnTo(shown.page - 1)"><ChevronLeftIcon /> Previous</button>
        <span>Page {{ shown.page }} of {{ pages }}</span>
        <button type="button" :disabled="shown.page >= pages" @click="turnTo(shown.page + 1)">Next <ChevronRightIcon /></button>
      </div>
    </nav>
  </template>
  <p v-else-if="!errors.length" class="muted">Loading parts…</p>

  <dialog ref="dialog" aria-labelledby="remove-title" @close="removing = null">
    <h2 id="remove-title">Remove {{ removing?.name }}?</h2>
    <p>This deletes the part, its stock count and its vendor details. You can't undo it.</p>
    <div class="buttons">
      <button type="button" class="danger" :disabled="busy" @click="remove"><Trash2Icon /> Remove part</button>
      <button type="button" autofocus @click="dialog?.close()"><XIcon /> Cancel</button>
    </div>
  </dialog>
</template>

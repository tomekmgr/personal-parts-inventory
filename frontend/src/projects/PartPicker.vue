<script setup lang="ts">
import { SearchIcon, XIcon } from '@lucide/vue'
import { computed, onBeforeUnmount, ref, useTemplateRef } from 'vue'
import { findSimilar, getPart, listParts, lookUpParts, messagesOf, type Candidate, type Part } from '../api'
import { amountText } from '../parts/units'
import { tme } from '../vendors'
import { keyOf, labelOf, partOf } from './candidates'

/** Lets the user find a part, in the inventory or at TME. */
const props = defineProps<{
  inventoryOnly?: boolean
  /** Ids of parts that make no sense to choose here. */
  exclude?: string[]
}>()
const emit = defineEmits<{ choose: [candidate: Candidate] }>()

const maxShown = 30

const title = ref('')
const search = ref('')
const found = ref<Candidate[]>([])
/** What the user could take instead of the part that is chosen now. */
const similar = ref<Candidate[]>([])
const instead = ref('')
const groups = computed(() => {
  const others = found.value.filter((c) => !similar.value.some((s) => keyOf(s) === keyOf(c)))
  return [
    { title: `Could replace ${instead.value}`, candidates: similar.value },
    { title: similar.value.length ? 'Search results' : '', candidates: others },
  ].filter((group) => group.candidates.length)
})
const message = ref('')
const errors = ref<string[]>([])
const lookingUp = ref(false)
const dialog = useTemplateRef<HTMLDialogElement>('dialog')

let latest: AbortController | undefined
let asked = {}
let timer: ReturnType<typeof setTimeout> | undefined

/** @param chosen The part that is chosen now, if any. Similar parts are shown first. */
function open(heading: string, start: string, chosen?: Candidate) {
  title.value = heading
  search.value = start
  found.value = []
  message.value = ''
  errors.value = []
  dialog.value?.showModal()
  void searchInventory()
  void showSimilar(chosen)
}
defineExpose({ open })

async function showSimilar(chosen?: Candidate) {
  similar.value = []
  // Another call can start while this one waits.
  const current = (asked = {})
  if (!chosen) return
  const part = partOf(chosen)
  const parts = await findSimilar(part).catch((): Part[] => [])
  if (asked !== current) return
  const known = chosen.existing?.substitutes ?? []
  const missing = known.filter((item) => !parts.some((p) => p.id === item.id))
  parts.push(...(await Promise.all(missing.map((item) => getPart(item.id))).catch(() => [])))
  if (asked !== current) return
  instead.value = part.manufacturerPartNumber ?? part.name
  similar.value = parts
    .filter((item) => item.id !== chosen.existing?.id)
    .sort((a, b) => b.quantityInStock - a.quantityInStock)
    .map((item) => ({ existing: item, newPart: null }))
}

/** Starts a search and drops the answer of the one before it. */
async function run(work: (signal: AbortSignal) => Promise<Candidate[]>, none: string) {
  clearTimeout(timer)
  latest?.abort()
  const current = (latest = new AbortController())
  errors.value = []
  try {
    const candidates = await work(current.signal)
    if (current.signal.aborted) return
    found.value = candidates.slice(0, maxShown)
    message.value = !candidates.length
      ? none
      : candidates.length > maxShown
        ? `Showing ${maxShown} of ${candidates.length} parts. Type more to narrow them down.`
        : ''
  } catch (error) {
    if (!current.signal.aborted) errors.value = messagesOf(error)
  }
}

const searchInventory = () =>
  run(
    async (signal) =>
      (await listParts(search.value.trim(), signal))
        .filter((part) => !props.exclude?.includes(part.id))
        // What the user has comes first, so that it isn't cut off.
        .sort((a, b) => Number(b.quantityInStock > 0) - Number(a.quantityInStock > 0))
        .map((part) => ({ existing: part, newPart: null })),
    'Nothing in your inventory matches.',
  )

function searchSoon() {
  clearTimeout(timer)
  timer = setTimeout(searchInventory, 200)
}

async function lookUp() {
  lookingUp.value = true
  await run(async () => {
    const [result] = await lookUpParts(tme, [search.value.trim()])
    return Promise.all(
      (result?.matches ?? []).map(async ({ part, existingPartId }) =>
        existingPartId
          ? { existing: await getPart(existingPartId), newPart: null }
          : { existing: null, newPart: part },
      ),
    )
  }, "TME doesn't know this number.")
  lookingUp.value = false
}

function choose(candidate: Candidate) {
  emit('choose', candidate)
  dialog.value?.close()
}

function stop() {
  asked = {}
  clearTimeout(timer)
  latest?.abort()
}
onBeforeUnmount(stop)
</script>

<template>
  <dialog ref="dialog" class="picker" aria-labelledby="picker-title" @close="stop">
    <h2 id="picker-title">{{ title }}</h2>
    <form @submit.prevent="inventoryOnly ? searchInventory() : lookUp()">
      <label>
        Name or part number
        <input v-model="search" type="search" autofocus @input="searchSoon" />
      </label>
      <div v-if="!inventoryOnly" class="buttons">
        <button type="submit" :disabled="lookingUp || !search.trim()">
          <SearchIcon />
          {{ lookingUp ? 'Looking up…' : 'Look up this number at TME' }}
        </button>
      </div>
    </form>
    <div v-if="errors.length" class="errors" role="alert">
      <p v-for="text in errors" :key="text">{{ text }}</p>
    </div>
    <div class="results">
      <template v-for="group in groups" :key="group.title">
        <h3 v-if="group.title">{{ group.title }}</h3>
        <ul>
          <li v-for="candidate in group.candidates" :key="keyOf(candidate)">
            <button type="button" @click="choose(candidate)">
              <span>{{ labelOf(candidate) }}</span>
              <span v-if="candidate.existing" class="stock" :class="{ out: !candidate.existing.quantityInStock }">
                {{ amountText(candidate.existing.quantityInStock, candidate.existing) }} in stock
              </span>
            </button>
          </li>
        </ul>
      </template>
      <p class="muted" role="status">{{ message }}</p>
    </div>
    <button type="button" @click="dialog?.close()"><XIcon /> Cancel</button>
  </dialog>
</template>

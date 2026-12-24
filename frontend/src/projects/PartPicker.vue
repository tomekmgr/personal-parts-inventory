<script setup lang="ts">
import { onBeforeUnmount, ref, useTemplateRef } from 'vue'
import { getPart, listParts, lookUpParts, messagesOf, type Candidate } from '../api'
import { keyOf, labelOf } from './candidates'

/** Lets the user find a part for one line, in the inventory or at TME. */
const emit = defineEmits<{ choose: [candidate: Candidate] }>()

const maxShown = 30

const title = ref('')
const search = ref('')
const found = ref<Candidate[]>([])
const message = ref('')
const errors = ref<string[]>([])
const lookingUp = ref(false)
const dialog = useTemplateRef<HTMLDialogElement>('dialog')

let latest: AbortController | undefined
let timer: ReturnType<typeof setTimeout> | undefined

function open(line: string, start: string) {
  title.value = line
  search.value = start
  found.value = []
  message.value = ''
  errors.value = []
  dialog.value?.showModal()
  void searchInventory()
}
defineExpose({ open })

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
      (await listParts(search.value.trim(), signal)).map((part) => ({ existing: part, newPart: null })),
    'Nothing in your inventory matches.',
  )

function searchSoon() {
  clearTimeout(timer)
  timer = setTimeout(searchInventory, 200)
}

async function lookUp() {
  lookingUp.value = true
  await run(async () => {
    const [result] = await lookUpParts([search.value.trim()])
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
  clearTimeout(timer)
  latest?.abort()
}
onBeforeUnmount(stop)
</script>

<template>
  <dialog ref="dialog" class="picker" aria-labelledby="picker-title" @close="stop">
    <h2 id="picker-title">Choose a part for {{ title }}</h2>
    <form @submit.prevent="lookUp">
      <label>
        Name or part number
        <input v-model="search" type="search" autofocus @input="searchSoon" />
      </label>
      <div class="buttons">
        <button type="submit" :disabled="lookingUp || !search.trim()">
          {{ lookingUp ? 'Looking up…' : 'Look up this number at TME' }}
        </button>
      </div>
    </form>
    <div v-if="errors.length" class="errors" role="alert">
      <p v-for="text in errors" :key="text">{{ text }}</p>
    </div>
    <p class="muted" role="status">{{ message }}</p>
    <ul v-if="found.length">
      <li v-for="candidate in found" :key="keyOf(candidate)">
        <button type="button" @click="choose(candidate)">{{ labelOf(candidate) }}</button>
      </li>
    </ul>
    <button type="button" @click="dialog?.close()">Cancel</button>
  </dialog>
</template>

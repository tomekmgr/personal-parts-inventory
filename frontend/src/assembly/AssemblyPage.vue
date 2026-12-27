<script setup lang="ts">
import { PackagePlusIcon, PlayIcon, PlusIcon, RepeatIcon, RotateCwIcon, Trash2Icon, XIcon } from '@lucide/vue'
import { computed, onMounted, ref } from 'vue'
import { useRouter } from 'vue-router'
import { deleteRun, listRuns, messagesOf, stockFinishedBoards, type AssemblyRunSummary } from '../api'
import { boardCostText, costText } from '../cost'

const router = useRouter()
const runs = ref<AssemblyRunSummary[] | null>(null)
const errors = ref<string[]>([])
const removing = ref<AssemblyRunSummary | null>(null)
const busy = ref(false)
const dialog = ref<HTMLDialogElement>()

async function load() {
  try {
    runs.value = await listRuns()
    errors.value = []
  } catch (error) {
    errors.value = messagesOf(error)
  }
}

function askToRemove(run: AssemblyRunSummary) {
  removing.value = run
  dialog.value?.showModal()
}

async function remove() {
  if (!removing.value) return
  busy.value = true
  try {
    await deleteRun(removing.value.id)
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

async function stock(run: AssemblyRunSummary) {
  busy.value = true
  try {
    await stockFinishedBoards(run.id)
    await load()
  } catch (error) {
    errors.value = messagesOf(error)
  } finally {
    busy.value = false
  }
}

function progress({ boards, finished, setAside }: AssemblyRunSummary) {
  const done = `${finished} of ${boards} finished`
  return setAside ? `${done}, ${setAside} set aside` : done
}

/** The run that the user has just closed. */
const closed = computed(() => runs.value?.find((run) => run.id === router.options.history.state.closedRun))

const isOpen = (run: AssemblyRunSummary) => run.finished + run.setAside < run.boards
const dateOf = (run: AssemblyRunSummary) => new Date(run.createdAt).toLocaleDateString()

onMounted(load)
</script>

<template>
  <div class="page-head">
    <h1>Assembly</h1>
    <RouterLink to="/assembly/new" class="button primary"><PlusIcon /> New run</RouterLink>
  </div>

  <div v-if="errors.length" class="errors" role="alert">
    <p v-for="message in errors" :key="message">{{ message }}</p>
    <button v-if="!runs" type="button" @click="load"><RotateCwIcon /> Try again</button>
  </div>

  <p v-if="closed" class="notice" role="status">
    <strong>{{ closed.projectName }} is saved.</strong> {{ progress(closed) }}.
    <template v-if="isOpen(closed)">Choose Continue to go on where you stopped.</template>
    <template v-if="closed.finished > closed.notInStock"> See your <RouterLink to="/finished">finished boards</RouterLink>.</template>
  </p>

  <table v-if="runs?.length" class="parts">
    <thead>
      <tr>
        <th scope="col">Project</th>
        <th scope="col">Boards</th>
        <th scope="col">Cost of parts</th>
        <th scope="col">Started</th>
        <th scope="col"><span class="visually-hidden">Actions</span></th>
      </tr>
    </thead>
    <tbody>
      <tr v-for="run in runs" :key="run.id">
        <td class="part">
          <RouterLink :to="`/assembly/${run.id}`">{{ run.projectName }}</RouterLink>
        </td>
        <td data-label="Boards">
          {{ progress(run) }}
          <span v-if="run.notInStock" class="more">
            {{ run.notInStock }} not in the stock of <RouterLink to="/finished">finished boards</RouterLink>
          </span>
        </td>
        <td data-label="Cost of parts">
          <template v-if="run.expectedCost.totals.length">
            {{ costText(run.expectedCost) }}{{ isOpen(run) ? ' expected' : '' }}
            <span v-if="boardCostText(run)" class="more">{{ boardCostText(run) }} per board</span>
            <span v-if="isOpen(run) && run.cost.totals.length" class="more">{{ costText(run.cost) }} placed so far</span>
          </template>
          <span v-if="run.expectedCost.withoutPrice" class="more">Some parts have no price</span>
        </td>
        <td data-label="Started">{{ dateOf(run) }}</td>
        <td class="actions">
          <button
            v-if="run.notInStock"
            type="button"
            :disabled="busy"
            :aria-label="`Add the finished boards of ${run.projectName} from ${dateOf(run)} to stock`"
            @click="stock(run)"
          >
            <PackagePlusIcon />
            Add to stock
          </button>
          <RouterLink
            v-if="isOpen(run)"
            :to="`/assembly/${run.id}`"
            class="button"
            :aria-label="`Continue the run of ${run.projectName} from ${dateOf(run)}`"
            ><PlayIcon /> Continue</RouterLink
          >
          <RouterLink
            :to="`/assembly/new?from=${run.id}`"
            class="button"
            :aria-label="`Build ${run.projectName} again, like the run from ${dateOf(run)}`"
            ><RepeatIcon /> Build again</RouterLink
          >
          <button
            type="button"
            class="quiet"
            :aria-label="`Remove the run of ${run.projectName} from ${dateOf(run)}`"
            @click="askToRemove(run)"
          >
            <Trash2Icon />
            Remove
          </button>
        </td>
      </tr>
    </tbody>
  </table>
  <div v-else-if="runs" class="empty">
    <p>No runs yet. Start one to build boards step by step, and to take the parts out of stock as you place them.</p>
  </div>
  <p v-else-if="!errors.length" class="muted">Loading runs…</p>

  <dialog ref="dialog" aria-labelledby="remove-title" @close="removing = null">
    <h2 id="remove-title">Remove this run of {{ removing?.projectName }}?</h2>
    <p>
      Parts that you placed stay out of stock. Parts that you didn't place are no longer kept for it. Finished
      boards stay in stock. You can't undo this.
    </p>
    <div class="buttons">
      <button type="button" class="danger" :disabled="busy" @click="remove"><Trash2Icon /> Remove run</button>
      <button type="button" autofocus @click="dialog?.close()"><XIcon /> Cancel</button>
    </div>
  </dialog>
</template>

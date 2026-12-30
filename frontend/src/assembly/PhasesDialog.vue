<script setup lang="ts">
import { SaveIcon, XIcon } from '@lucide/vue'
import { computed, ref } from 'vue'
import type { AssemblyRun, PhaseChange } from '../api'
import PhaseEditor from './PhaseEditor.vue'
import { phaseProblem, phasesOf, type PlannedPhase } from './steps'

const props = defineProps<{ run: AssemblyRun; busy: boolean; errors: string[] }>()
const emit = defineEmits<{
  /** `removes` says whether phases go away, which can't be undone. */
  save: [changes: PhaseChange[], removes: boolean]
}>()

const dialog = ref<HTMLDialogElement>()
const phases = ref<PlannedPhase[]>([])
/** The phases that the user chose for the steps of removed ones, by the id of the removed one. */
const chosen = ref<Record<string, string>>({})

/** The editor is only there while the dialog is open. */
const isOpen = ref(false)

function open() {
  isOpen.value = true
  phases.value = phasesOf(props.run)
  chosen.value = {}
  dialog.value?.showModal()
}
defineExpose({ open, close: () => dialog.value?.close() })

const stepsOf = (id: string) => props.run.steps.filter((step) => step.phaseId === id).length
const building = computed(() => phases.value.filter((phase) => phase.kind !== 'Test'))
const isKept = (id: string) => phases.value.some((phase) => phase.key === id)

const removed = computed(() =>
  props.run.phases
    .filter((phase) => !isKept(phase.id))
    .map((phase) => {
      // Another phase on the same side of the board fits best, and then the one that came before.
      const before = props.run.phases.slice(0, props.run.phases.indexOf(phase)).map((item) => item.id).reverse()
      const near = before.map((id) => building.value.find((item) => item.key === id)).find((item) => !!item)
      const target =
        building.value.find((item) => item.key === chosen.value[phase.id]) ??
        building.value.find((item) => item.kind === phase.kind) ??
        near ??
        building.value[0]
      return { ...phase, steps: stepsOf(phase.id), target: target?.key ?? '' }
    }),
)
const steps = computed(() =>
  phases.value.map(
    ({ key }) => stepsOf(key) + removed.value.filter((item) => item.target === key).reduce((sum, item) => sum + item.steps, 0),
  ),
)
const lostResults = computed(() => removed.value.filter((phase) => phase.checks.length).map((phase) => phase.name))
/** New work without steps is open on every board, so finished ones aren't finished any more. */
const reopens = computed(
  () =>
    props.run.boards.some((board) => board.isFinished) &&
    phases.value.some((phase, index) => {
      const isNew = !props.run.phases.some((item) => item.id === phase.key)
      return isNew && (phase.kind === 'Test' || (phase.kind === 'Other' && !steps.value[index]))
    }),
)
const problem = computed(() => phaseProblem(phases.value))

const save = () =>
  emit(
    'save',
    phases.value.map(({ key, name, kind }) => ({
      id: props.run.phases.some((phase) => phase.id === key) ? key : null,
      name,
      kind,
      takesStepsOf: removed.value.filter((phase) => phase.steps && phase.target === key).map((phase) => phase.id),
    })),
    removed.value.length > 0,
  )
</script>

<template>
  <dialog ref="dialog" class="phases-dialog" aria-labelledby="phases-title" @close="isOpen = false">
    <h2 id="phases-title">Phases of this run</h2>
    <form v-if="isOpen" @submit.prevent="save">
      <PhaseEditor v-model="phases" :steps="steps" />
      <template v-for="phase in removed" :key="phase.id">
        <p v-if="phase.steps && building.length" class="move">
          <label :for="`target ${phase.id}`">{{ phase.steps }} {{ phase.steps === 1 ? 'step' : 'steps' }} of {{ phase.name }} {{ phase.steps === 1 ? 'goes' : 'go' }} to</label>
          <select
            :id="`target ${phase.id}`"
            :value="phase.target"
            @change="chosen = { ...chosen, [phase.id]: ($event.target as HTMLSelectElement).value }"
          >
            <option v-for="item in building" :key="item.key" :value="item.key">{{ item.name }}</option>
          </select>
        </p>
      </template>
      <p v-if="lostResults.length">
        This also removes what you marked on the boards in {{ lostResults.join(', ') }}. Boards that were set aside there get
        parts again.
      </p>
      <p v-if="reopens">Finished boards open again until the new phase is done, and leave the stock if they are still there.</p>
      <p v-if="removed.length" class="muted">Undo can't bring back a phase that you remove.</p>
      <div v-if="problem || errors.length" class="errors" role="alert">
        <p v-if="problem">{{ problem }}</p>
        <p v-for="message in errors" :key="message">{{ message }}</p>
      </div>
      <p class="muted">This changes only this run, until you choose “Save to project”.</p>
      <div class="buttons">
        <button type="submit" class="primary" :disabled="busy || !!problem"><SaveIcon /> Save phases</button>
        <button type="button" @click="dialog?.close()"><XIcon /> Cancel</button>
      </div>
    </form>
  </dialog>
</template>

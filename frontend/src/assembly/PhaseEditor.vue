<script setup lang="ts">
import { ArrowUpIcon, PlusIcon, XIcon } from '@lucide/vue'
import { nextTick, ref } from 'vue'
import type { PhaseKind } from '../api'
import { useDragOrder } from './dragOrder'
import type { PlannedPhase } from './steps'

defineProps<{
  /** How many steps each phase has, in the same order. Leave it out if there are no steps yet. */
  steps?: number[]
}>()
const phases = defineModel<PlannedPhase[]>({ required: true })

const kinds: Record<PhaseKind, string> = {
  Top: 'Shows the top of the board',
  Bottom: 'Shows the bottom of the board',
  Test: 'Works or set aside',
  Other: 'Other work',
}
const choices: { label: string; name: string; kind: PhaseKind }[] = [
  { label: 'Test', name: 'Test', kind: 'Test' },
  { label: 'Packaging', name: 'Packaging', kind: 'Other' },
  { label: 'Top side', name: 'Top side', kind: 'Top' },
  { label: 'Bottom side', name: 'Bottom side', kind: 'Bottom' },
  { label: 'Other work', name: 'Other work', kind: 'Other' },
]

const { list, ordered, draggedId, press } = useDragOrder(
  () => phases.value.map((phase) => ({ ...phase, id: phase.key })),
  async (keys) => {
    phases.value = keys.map((key) => phases.value.find((phase) => phase.key === key)!)
  },
)

const added = ref(0)

/** Adds a phase at the end, and lets the user type another name. */
async function add({ name, kind }: (typeof choices)[number]) {
  const taken = phases.value.map((phase) => phase.name.trim().toLowerCase())
  let unique = name
  for (let number = 2; taken.includes(unique.toLowerCase()); number++) unique = `${name} ${number}`
  phases.value = [...phases.value, { key: `new ${++added.value}`, name: unique, kind }]
  await nextTick()
  list.value?.querySelector<HTMLInputElement>('li:last-child input')?.select()
}

const rename = (key: string, event: Event) => {
  const name = (event.target as HTMLInputElement).value
  phases.value = phases.value.map((phase) => (phase.key === key ? { ...phase, name } : phase))
}

function moveUp(key: string) {
  const moved = [...phases.value]
  const index = moved.findIndex((phase) => phase.key === key)
  moved.splice(index - 1, 0, ...moved.splice(index, 1))
  phases.value = moved
}

const remove = (key: string) => (phases.value = phases.value.filter((phase) => phase.key !== key))

const stepsOf = (key: string, steps: number[]) => steps[phases.value.findIndex((phase) => phase.key === key)] ?? 0
</script>

<template>
  <fieldset class="phases">
    <legend>Phases, in the order you work</legend>
    <ol ref="list" class="steps">
      <li v-for="(phase, index) in ordered" :key="phase.key" :class="{ dragged: phase.key === draggedId }" @pointerdown="press($event, phase.key)">
        <span class="handle" title="Drag to change the order" aria-hidden="true">⠿</span>
        <input
          :value="phase.name"
          :aria-label="`Name of phase ${index + 1}`"
          required
          maxlength="60"
          @input="rename(phase.key, $event)"
        />
        <span class="muted">
          {{ kinds[phase.kind] }}<template v-if="steps && phase.kind !== 'Test'">, {{ stepsOf(phase.key, steps) || 'no' }} {{ stepsOf(phase.key, steps) === 1 ? 'step' : 'steps' }}</template>
        </span>
        <button type="button" :aria-label="`Move ${phase.name} up`" :disabled="!index" @click="moveUp(phase.key)"><ArrowUpIcon /></button>
        <button type="button" :aria-label="`Remove ${phase.name}`" :disabled="phases.length === 1" @click="remove(phase.key)"><XIcon /></button>
      </li>
    </ol>
    <div class="buttons" role="group" aria-label="Add a phase">
      <span class="muted">Add:</span>
      <button v-for="choice in choices" :key="choice.label" type="button" @click="add(choice)"><PlusIcon /> {{ choice.label }}</button>
    </div>
  </fieldset>
</template>

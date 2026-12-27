<script setup lang="ts">
import { PlusIcon, ReplaceIcon, XIcon } from '@lucide/vue'
import { computed, onMounted, ref, useTemplateRef } from 'vue'
import { addSubstitute, findSimilar, getPart, messagesOf, removeSubstitute, type Candidate, type Part } from '../api'
import PartPicker from '../projects/PartPicker.vue'
import { numberOf } from './partLabel'
import { amountText } from './units'

/** Shows what can be used instead of a part, and lets the user change it. Changes are saved right away. */
const props = defineProps<{ part: Part }>()

const part = ref(props.part)
const similar = ref<Part[]>([])
const errors = ref<string[]>([])
const busy = ref(false)
const picker = useTemplateRef('picker')

const suggestions = computed(() =>
  similar.value
    .filter((item) => item.id !== part.value.id && !part.value.substitutes.some((s) => s.id === item.id))
    // Pins and centimetres can't be counted together.
    .filter((item) => item.packSize === part.value.packSize && item.unit === part.value.unit),
)

/** The part itself and the substitutes that it already has can't be added. */
const excluded = computed(() => [part.value.id, ...part.value.substitutes.map((item) => item.id)])

async function change(work: () => Promise<void>) {
  busy.value = true
  try {
    await work()
    part.value = await getPart(part.value.id)
    errors.value = []
  } catch (error) {
    errors.value = messagesOf(error)
  } finally {
    busy.value = false
  }
}
const add = (id: string) => change(() => addSubstitute(part.value.id, id))
const remove = (id: string) => change(() => removeSubstitute(id))
const choose = ({ existing }: Candidate) => existing && add(existing.id)

onMounted(async () => {
  // Suggestions only: the user can still choose a part without them.
  similar.value = await findSimilar(part.value).catch(() => [])
})
</script>

<template>
  <section aria-labelledby="substitutes-title">
    <h2 id="substitutes-title">Substitutes</h2>
    <p class="muted">
      Parts that you can use instead of this one, and the other way around. Projects count their stock together. Changes
      here are saved right away.
    </p>
    <div v-if="errors.length" class="errors" role="alert">
      <p v-for="message in errors" :key="message">{{ message }}</p>
    </div>
    <ul v-if="part.substitutes.length || suggestions.length" class="substitutes">
      <li v-for="item in part.substitutes" :key="item.id">
        <span>
          <RouterLink :to="`/parts/${item.id}`">{{ numberOf(item) }}</RouterLink>
          <span v-if="item.name !== numberOf(item)" class="muted">{{ item.name }}</span>
        </span>
        <span>{{ amountText(item.quantityInStock, part) }} in stock</span>
        <button
          type="button"
          class="quiet"
          :disabled="busy"
          :aria-label="`${numberOf(item)} is not a substitute`"
          @click="remove(item.id)"
        >
          <XIcon />
          Remove
        </button>
      </li>
      <li v-for="item in suggestions" :key="item.id">
        <span>
          <RouterLink :to="`/parts/${item.id}`">{{ numberOf(item) }}</RouterLink>
          <span class="muted">Similar parameters: {{ item.name }}</span>
        </span>
        <span>{{ amountText(item.quantityInStock, part) }} in stock</span>
        <button type="button" :disabled="busy" :aria-label="`Use ${numberOf(item)} as a substitute`" @click="add(item.id)">
          <ReplaceIcon />
          Use as substitute
        </button>
      </li>
    </ul>
    <button type="button" :disabled="busy" @click="picker?.open(`Choose a substitute for ${numberOf(part)}`, '')">
      <PlusIcon />
      Add another substitute
    </button>
    <PartPicker ref="picker" inventory-only :exclude="excluded" @choose="choose" />
  </section>
</template>

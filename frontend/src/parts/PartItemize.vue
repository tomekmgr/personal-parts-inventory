<script setup lang="ts">
import { PencilIcon, SaveIcon, ScissorsIcon, XIcon } from '@lucide/vue'
import { computed, nextTick, ref, useTemplateRef } from 'vue'
import { itemizePart, listPartUses, messagesOf, stopItemizing, type Part, type PartUse } from '../api'
import { amountText, wholeAndOpen } from './units'

/** Lets the user count what they cut from a part, such as the pins of a strip. Changes are saved right away. */
const props = defineProps<{ part: Part }>()
const emit = defineEmits<{ changed: [part: Part] }>()

const mode = ref<'itemize' | 'stop' | null>(null)
const packSize = ref<number | ''>('')
const unit = ref('')
/** Where projects use the part, and how much each piece takes there. */
const uses = ref<(PartUse & { each: number | '' })[]>([])
const errors = ref<string[]>([])
const busy = ref(false)
const packSizeInput = useTemplateRef('packSizeInput')

const isItemized = computed(() => props.part.packSize > 1)
const stock = computed(() => wholeAndOpen(props.part))

async function run(work: () => Promise<void>) {
  busy.value = true
  errors.value = []
  try {
    await work()
  } catch (error) {
    errors.value = messagesOf(error)
  } finally {
    busy.value = false
  }
}

const open = () =>
  run(async () => {
    uses.value = (await listPartUses(props.part.id)).map((use) => ({ ...use, each: isItemized.value ? use.unitsEach : '' }))
    packSize.value = isItemized.value ? props.part.packSize : ''
    unit.value = props.part.unit ?? ''
    mode.value = 'itemize'
    await nextTick()
    packSizeInput.value?.focus()
  })

const save = () =>
  run(async () => {
    const part = await itemizePart(props.part.id, {
      packSize: Number(packSize.value),
      unit: unit.value,
      uses: uses.value.map(({ lineId, each }) => ({ lineId, unitsEach: Number(each) })),
    })
    mode.value = null
    emit('changed', part)
  })

const stop = () =>
  run(async () => {
    const part = await stopItemizing(props.part.id)
    mode.value = null
    emit('changed', part)
  })
</script>

<template>
  <section aria-labelledby="itemize-title">
    <h2 id="itemize-title">Itemize</h2>
    <p v-if="isItemized">
      One bought piece gives <strong>{{ amountText(part.packSize, part) }}</strong
      >. You have {{ stock.whole.toLocaleString() }} whole<template v-if="stock.open">
        and one with {{ amountText(stock.open, part) }} left</template
      >.
    </p>
    <p class="muted">
      For parts that you buy whole and cut into pieces, such as a strip of 40 pins or a metre of tubing. You still buy
      whole ones, but the stock and your projects count pins or centimetres.
    </p>
    <div v-if="errors.length" class="errors" role="alert">
      <p v-for="message in errors" :key="message">{{ message }}</p>
    </div>

    <form v-if="mode === 'itemize'" @submit.prevent="save">
      <div class="purchase">
        <label>
          One bought piece gives
          <input ref="packSizeInput" v-model="packSize" type="number" required min="2" max="1000000" step="1" placeholder="40" />
        </label>
        <label>Unit <input v-model="unit" required maxlength="20" placeholder="pins" /></label>
      </div>
      <template v-if="uses.length">
        <p>Your projects use this part. Say how much each piece needs there.</p>
        <ul class="tests">
          <li v-for="use in uses" :key="use.lineId">
            <span>
              {{ use.projectName }}
              <span class="muted">
                {{ use.references ? `${use.references}, ` : '' }}{{ use.quantity.toLocaleString() }}
                {{ use.quantity === 1 ? 'piece' : 'pieces' }} per board
              </span>
            </span>
            <label>
              {{ unit.trim() || 'Units' }} for each piece
              <input
                v-model="use.each"
                type="number"
                required
                min="1"
                :max="packSize === '' ? undefined : packSize"
                step="1"
                :aria-label="`${unit.trim() || 'Units'} for each piece in ${use.projectName} ${use.references ?? ''}`.trim()"
              />
            </label>
          </li>
        </ul>
      </template>
      <div class="buttons">
        <button type="submit" class="primary" :disabled="busy">
          <SaveIcon />
          {{ busy ? 'Saving…' : 'Save itemizing' }}
        </button>
        <button type="button" @click="mode = null"><XIcon /> Cancel</button>
      </div>
    </form>
    <div v-else-if="mode === 'stop'" class="notice">
      <p>
        The stock goes back to {{ stock.whole.toLocaleString() }}
        {{ stock.whole === 1 ? 'whole piece' : 'whole pieces' }}<template v-if="stock.open">
          , without the one that has {{ amountText(stock.open, part) }} left</template
        >. In your projects, each piece then takes a whole one.
      </p>
      <div class="buttons">
        <button type="button" class="danger" :disabled="busy" @click="stop"><XIcon /> Stop itemizing</button>
        <button type="button" @click="mode = null"><XIcon /> Cancel</button>
      </div>
    </div>
    <div v-else class="buttons">
      <button type="button" :disabled="busy" @click="open">
        <component :is="isItemized ? PencilIcon : ScissorsIcon" />
        {{ isItemized ? 'Change' : 'Itemize this part' }}
      </button>
      <button v-if="isItemized" type="button" class="quiet" @click="mode = 'stop'"><XIcon /> Stop itemizing</button>
    </div>
  </section>
</template>

<script setup lang="ts">
import { RefreshCwIcon, SaveIcon, Trash2Icon } from '@lucide/vue'
import { computed, nextTick, onMounted, ref, useTemplateRef } from 'vue'
import {
  deleteVendorKey,
  getPhaseSettings,
  getPriceSettings,
  getVendorKey,
  messagesOf,
  savePhaseSettings,
  savePriceSettings,
  saveVendorKey,
  updateVendorPrices,
  type PhaseSettings,
  type PriceSettings,
  type VendorKey,
} from '../api'
import PhaseEditor from '../assembly/PhaseEditor.vue'
import { phaseProblem, startPhases, type PlannedPhase } from '../assembly/steps'
import { tme } from '../vendors'

const key = ref<VendorKey | null>(null)
const token = ref('')
const secret = ref('')
const prices = ref<PriceSettings | null>(null)
const includeVat = ref(true)
const vatRate = ref<number | ''>('')
const busy = ref(false)
const message = ref('')
const priceMessage = ref('')
const savedPhases = ref('')
const phases = ref<PlannedPhase[]>([])
const phaseMessage = ref('')
const errors = ref<string[]>([])
const errorBox = useTemplateRef('errorBox')

const pricesChanged = computed(
  () => includeVat.value !== prices.value?.includeVat || (vatRate.value === '' ? null : vatRate.value) !== prices.value.vatRate,
)

const phaseInput = computed(() => phases.value.map(({ name, kind }) => ({ name, kind })))
const phasesChanged = computed(() => JSON.stringify(phaseInput.value) !== savedPhases.value)

async function run(work: () => Promise<string>, shown = message) {
  busy.value = true
  errors.value = []
  message.value = priceMessage.value = phaseMessage.value = ''
  try {
    shown.value = await work()
  } catch (error) {
    errors.value = messagesOf(error)
    await nextTick()
    errorBox.value?.focus()
  } finally {
    busy.value = false
  }
}

const save = () =>
  run(async () => {
    key.value = await saveVendorKey(tme, token.value, secret.value)
    token.value = ''
    secret.value = ''
    return 'Key saved.'
  })

const remove = () =>
  run(async () => {
    await deleteVendorKey(tme)
    key.value = await getVendorKey(tme)
    return 'Key removed.'
  })

function showPrices(settings: PriceSettings) {
  prices.value = settings
  includeVat.value = settings.includeVat
  vatRate.value = settings.vatRate ?? ''
}

const savePrices = () =>
  run(async () => {
    showPrices(
      await savePriceSettings({ includeVat: includeVat.value, vatRate: vatRate.value === '' ? null : vatRate.value }),
    )
    return 'Saved.'
  }, priceMessage)

function showPhases(settings: PhaseSettings) {
  phases.value = startPhases(settings.phases)
  savedPhases.value = JSON.stringify(phaseInput.value)
}

const savePhases = () =>
  run(async () => {
    showPhases(await savePhaseSettings({ phases: phaseInput.value }))
    return 'Saved.'
  }, phaseMessage)

const updatePrices = () =>
  run(async () => {
    const { updated, notFound } = await updateVendorPrices(tme)
    const left = notFound ? ` ${notFound} stayed the same, because TME has no price for ${notFound === 1 ? 'it' : 'them'}.` : ''
    return `Updated ${updated} ${updated === 1 ? 'price' : 'prices'}.${left}`
  }, priceMessage)

onMounted(() =>
  run(async () => {
    const [savedKey, savedPrices, defaults] = await Promise.all([getVendorKey(tme), getPriceSettings(), getPhaseSettings()])
    key.value = savedKey
    showPrices(savedPrices)
    showPhases(defaults)
    return ''
  }),
)
</script>

<template>
  <h1>Settings</h1>

  <div v-if="errors.length" ref="errorBox" class="errors" role="alert" tabindex="-1">
    <p v-for="text in errors" :key="text">{{ text }}</p>
  </div>

  <form v-if="key" @submit.prevent="save">
    <h2>TME key</h2>
    <p>
      The app uses your own free key to import parts from TME.
      <a href="https://developers.tme.eu/en/how-to-start" target="_blank" rel="noopener noreferrer"
        >How to get a key from TME</a
      >
    </p>
    <p class="muted">
      <template v-if="key.isSet">
        A key is saved<template v-if="key.tokenEnd">, with a token that ends in
          <span class="code">{{ key.tokenEnd }}</span></template
        >. Enter a new one to replace it.
      </template>
      <template v-else>No key saved yet.</template>
      It stays in the app's database on your computer, unencrypted, and is part of your backups.
    </p>
    <div class="fields">
      <label>
        Token
        <input v-model="token" required maxlength="200" class="code" autocomplete="off" spellcheck="false" />
      </label>
      <label>
        Application secret
        <input v-model="secret" type="password" required maxlength="200" class="code" autocomplete="new-password" />
      </label>
    </div>
    <div class="buttons end">
      <button type="submit" class="primary" :disabled="busy"><SaveIcon /> Save key</button>
      <button v-if="key.isSet" type="button" class="danger" :disabled="busy" @click="remove"><Trash2Icon /> Remove key</button>
      <span role="status" class="muted">{{ message }}</span>
    </div>
  </form>

  <form v-if="prices" @submit.prevent="savePrices">
    <h2>Prices</h2>
    <fieldset class="choices">
      <legend>All prices in the app are</legend>
      <label><input v-model="includeVat" type="radio" name="vat" :value="true" /> with VAT (gross)</label>
      <label><input v-model="includeVat" type="radio" name="vat" :value="false" /> without VAT (net)</label>
    </fieldset>
    <label v-if="!includeVat" class="vat">
      Your VAT rate, in %
      <input v-model="vatRate" type="number" required min="0" max="100" step="0.01" />
    </label>
    <p class="muted">
      The app converts the prices that it gets from TME and from invoices. Prices that you already have don't change:
      update those from TME here, and check what you paid under <RouterLink to="/parts/prices">Prices</RouterLink>.
    </p>
    <div class="buttons end">
      <button type="submit" class="primary" :disabled="busy || !pricesChanged"><SaveIcon /> Save</button>
      <button v-if="key?.isSet" type="button" :disabled="busy || pricesChanged" @click="updatePrices">
        <RefreshCwIcon />
        Update TME prices of all parts
      </button>
      <span role="status" class="muted">{{ priceMessage }}</span>
    </div>
  </form>

  <form v-if="phases.length" @submit.prevent="savePhases">
    <h2>Phases of a new assembly run</h2>
    <p class="muted">
      The first run of a project starts with these phases. Later runs start with those of the last run. A project can
      also have its own phases, which you set on its page.
    </p>
    <PhaseEditor v-model="phases" />
    <p v-if="phaseProblem(phases)" class="errors" role="alert">{{ phaseProblem(phases) }}</p>
    <div class="buttons end">
      <button type="submit" class="primary" :disabled="busy || !phasesChanged || !!phaseProblem(phases)"><SaveIcon /> Save</button>
      <span role="status" class="muted">{{ phaseMessage }}</span>
    </div>
  </form>
</template>

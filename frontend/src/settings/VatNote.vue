<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { getPriceSettings } from '../api'

/** Reminds the user which prices to enter, so that all of them are the same kind. */
const includeVat = ref<boolean | null>(null)

onMounted(async () => {
  try {
    includeVat.value = (await getPriceSettings()).includeVat
  } catch {
    // It is only a reminder. The page works without it.
  }
})
</script>

<template>
  <span v-if="includeVat !== null">
    Enter prices {{ includeVat ? 'with' : 'without' }} VAT, as chosen in <RouterLink to="/settings">Settings</RouterLink>.
  </span>
</template>

<script setup lang="ts">
import { computed } from 'vue'
import type { ProjectPart } from '../api'
import { amountText } from './units'

/** The stock of a part, and what its substitutes add to it. */
const props = defineProps<{ part: Pick<ProjectPart, 'quantityInStock' | 'packSize' | 'unit' | 'substitutes'> }>()
const more = computed(() => props.part.substitutes.reduce((sum, item) => sum + item.quantityInStock, 0))
</script>

<template>
  {{ amountText(part.quantityInStock, part) }}
  <span v-if="more" class="more">+{{ more.toLocaleString() }} substitutes</span>
</template>

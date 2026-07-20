<template>
  <div class="chart-box">
    <p v-if="isEmpty" class="empty-state">{{ emptyText }}</p>
    <Doughnut v-else :data="data" :options="options" />
  </div>
</template>

<script setup lang="ts">
import { computed } from 'vue'
import { Doughnut } from 'vue-chartjs'
import { bySalaData, type SalaCount } from './chartData'
import { assignSalaColors, useChartChrome } from './chartTheme'

const props = withDefaults(defineProps<{
  salaTotals: SalaCount[]
  emptyText?: string
}>(), { emptyText: 'Sin datos en este periodo.' })

const chrome = useChartChrome()
const isEmpty = computed(() => !props.salaTotals.length)

const data = computed(() => {
  const colors = assignSalaColors(props.salaTotals.map(s => s.sala), chrome.value.theme)
  const d = bySalaData(props.salaTotals, colors)
  // eslint-disable-next-line @typescript-eslint/no-explicit-any
  ;(d.datasets[0] as any).borderColor = chrome.value.surface
  ;(d.datasets[0] as any).borderWidth = 2
  return d
})

const options = computed(() => ({
  responsive: true,
  maintainAspectRatio: false,
  cutout: '58%',
  plugins: {
    legend: { position: 'right' as const, labels: { color: chrome.value.text, boxWidth: 12 } },
  },
}))
</script>

<style scoped>
.chart-box { height: 260px; padding: var(--space-4) var(--space-5) var(--space-5); }
.empty-state { height: 100%; display: grid; place-items: center; }
</style>

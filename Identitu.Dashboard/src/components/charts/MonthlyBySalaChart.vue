<template>
  <div class="chart-box">
    <p v-if="isEmpty" class="empty-state">{{ emptyText }}</p>
    <Bar v-else :data="data" :options="options" />
  </div>
</template>

<script setup lang="ts">
import { computed } from 'vue'
import { Bar } from 'vue-chartjs'
import { monthlyBySalaData, type SalaSeries } from './chartData'
import { assignSalaColors, useChartChrome } from './chartTheme'

const props = withDefaults(defineProps<{
  months: string[]
  series: SalaSeries[]
  emptyText?: string
}>(), { emptyText: 'Sin datos en este periodo.' })

const chrome = useChartChrome()
const isEmpty = computed(() =>
  !props.series.length || props.series.every(s => s.counts.every(c => c === 0)))

const data = computed(() => {
  const colors = assignSalaColors(props.series.map(s => s.sala), chrome.value.theme)
  const d = monthlyBySalaData(props.months, props.series, colors)
  // eslint-disable-next-line @typescript-eslint/no-explicit-any
  d.datasets.forEach(ds => { (ds as any).borderRadius = 4; (ds as any).maxBarThickness = 26 })
  return d
})

const options = computed(() => ({
  responsive: true,
  maintainAspectRatio: false,
  plugins: {
    legend: { position: 'top' as const, labels: { color: chrome.value.text, boxWidth: 12 } },
  },
  scales: {
    x: { grid: { display: false }, ticks: { color: chrome.value.muted } },
    y: { beginAtZero: true, grid: { color: chrome.value.grid }, ticks: { color: chrome.value.muted, precision: 0 } },
  },
}))
</script>

<style scoped>
.chart-box { height: 300px; padding: var(--space-4) var(--space-5) var(--space-5); }
.empty-state { height: 100%; display: grid; place-items: center; }
</style>

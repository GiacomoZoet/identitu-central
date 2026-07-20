<template>
  <div class="chart-box">
    <p v-if="isEmpty" class="empty-state">{{ emptyText }}</p>
    <Line v-else :data="data" :options="options" />
  </div>
</template>

<script setup lang="ts">
import { computed } from 'vue'
import { Line } from 'vue-chartjs'
import { trendData } from './chartData'
import { useChartChrome } from './chartTheme'

const props = withDefaults(defineProps<{
  months: string[]
  values: number[]
  label?: string
  emptyText?: string
}>(), { label: 'Entradas', emptyText: 'Sin datos en este periodo.' })

const chrome = useChartChrome()
const isEmpty = computed(() => !props.values.length || props.values.every(v => v === 0))

const data = computed(() => {
  const d = trendData(props.months, props.values, props.label, chrome.value.accent)
  d.datasets[0] = {
    ...d.datasets[0],
    borderColor: chrome.value.accent,
    backgroundColor: `${chrome.value.accent}22`,
    // eslint-disable-next-line @typescript-eslint/no-explicit-any
    ...( { fill: true, tension: 0.3, pointRadius: 3, pointHoverRadius: 5, borderWidth: 2 } as any),
  }
  return d
})

const options = computed(() => ({
  responsive: true,
  maintainAspectRatio: false,
  plugins: { legend: { display: false } },
  scales: {
    x: { grid: { display: false }, ticks: { color: chrome.value.muted } },
    y: {
      beginAtZero: true,
      grid: { color: chrome.value.grid },
      ticks: { color: chrome.value.muted, precision: 0 },
    },
  },
}))
</script>

<style scoped>
.chart-box { height: 260px; padding: var(--space-4) var(--space-5) var(--space-5); }
.empty-state { height: 100%; display: grid; place-items: center; }
</style>
